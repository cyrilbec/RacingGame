using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Session.Replay;

/// <summary>Conditions d'une session enregistrées dans l'en-tête : météo, état initial de l'eau et composé de pneus.</summary>
/// <param name="TireCompound">Nom du composé ; null = celui par défaut du véhicule.</param>
public readonly record struct ReplayConditions(WeatherTimeline Weather, InitialTrackWater InitialWater, string? TireCompound, WindSettings? Wind = null,
    long SkyStartUtcTicks = 0, int SkyRate = 1, byte SkyMode = 0, float TireBlanketC = 0f)
{
    /// <summary>Un rejeu sans ces champs : météo sèche, piste sèche, composé par défaut.</summary>
    public static ReplayConditions Dry { get; } = new(WeatherTimeline.Dry, InitialTrackWater.FromWeather, null);

    public bool IsDefault => Weather.IsDry && Weather.Keys.Count == 1 && InitialWater == InitialTrackWater.FromWeather && TireCompound is null
        && Weather.Keys[0] == WeatherTimeline.Dry.Keys[0] && Weather.TimeScale == 1 && Wind is null
        && SkyStartUtcTicks == 0 && SkyRate == 1 && SkyMode == 0 && TireBlanketC == 0f;

    public static ReplayConditions Of(StageSetup stage) => new(stage.Weather, stage.InitialWater, stage.TireCompound, TireBlanketC: stage.TireBlanketC);
}

/// <summary>
/// Lecture et écriture des conditions dans <see cref="ReplayHeader.DriverParameters"/> (clés <c>weather.*</c>, <c>water.initial</c>,
/// <c>tire.compound</c>) : le format du fichier ne change pas. Sans condition particulière, aucun paramètre n'est ajouté ;
/// un rejeu ancien se relit sec.
/// </summary>
public static class ReplayConditionsCodec
{
    public const string ScaleKey = "weather.scale";
    public const string KeyPrefix = "weather.key.";
    public const string WaterKey = "water.initial";
    public const string CompoundKey = "tire.compound";
    public const string BlanketKey = "tireBlanketC";
    public const string WindModeKey = "wind.mode";
    public const string WindAzimuthKey = "wind.azimuth";
    public const string WindSeedKey = "wind.seed";
    public const string WindCarKey = "wind.car";
    public const string SkyStartKey = "sky.start";
    public const string SkyRateKey = "sky.rate";
    public const string SkyModeKey = "sky.mode";
    private const int MaxKeys = 200;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>En-tête enrichi des conditions ; inchangé si elles sont celles par défaut.</summary>
    public static ReplayHeader With(this ReplayHeader header, in ReplayConditions conditions)
    {
        ArgumentNullException.ThrowIfNull(header);
        if (conditions.IsDefault) return header;
        if (conditions.Weather.Keys.Count > MaxKeys)
            throw new ArgumentException($"Plus de {MaxKeys} clés météo ne tiennent pas dans l'en-tête d'un replay.", nameof(conditions));
        SortedDictionary<string, string> parameters = new(StringComparer.Ordinal);
        foreach (var parameter in header.DriverParameters)
            if (!parameter.Key.StartsWith(KeyPrefix, StringComparison.Ordinal) && parameter.Key is not (ScaleKey or WaterKey or CompoundKey or BlanketKey or WindModeKey or WindAzimuthKey or WindSeedKey or WindCarKey or SkyStartKey or SkyRateKey or SkyModeKey))
                parameters.Add(parameter.Key, parameter.Value);
        parameters[ScaleKey] = conditions.Weather.TimeScale.ToString("R", Invariant);
        for (int i = 0; i < conditions.Weather.Keys.Count; i++)
        {
            WeatherKey key = conditions.Weather.Keys[i];
            parameters[KeyPrefix + i.ToString("D3", Invariant)] = string.Join(';',
                key.TimeSeconds.ToString("R", Invariant), key.Intensity.ToString("R", Invariant),
                key.CloudCover01.ToString("R", Invariant), key.AirTemperatureC.ToString("R", Invariant));
        }
        parameters[WaterKey] = conditions.InitialWater.ToString();
        if (conditions.TireCompound is { } compound) parameters[CompoundKey] = compound;
        if (conditions.TireBlanketC != 0f) parameters[BlanketKey] = conditions.TireBlanketC.ToString("R", Invariant);
        if (conditions.Wind is { } wind)
        {
            parameters[WindModeKey] = wind.Mode.ToString();
            parameters[WindAzimuthKey] = wind.AzimuthDegrees.ToString("R", Invariant);
            parameters[WindSeedKey] = wind.Seed.ToString(Invariant);
            parameters[WindCarKey] = wind.ActsOnCar ? "1" : "0";
        }
        if (conditions.SkyStartUtcTicks != 0 || conditions.SkyRate != 1 || conditions.SkyMode != 0)
        {
            parameters[SkyStartKey] = conditions.SkyStartUtcTicks.ToString(Invariant);
            parameters[SkyRateKey] = conditions.SkyRate.ToString(Invariant);
            parameters[SkyModeKey] = conditions.SkyMode.ToString(Invariant);
        }
        return header with { DriverParameters = parameters };
    }

    /// <summary>Conditions de l'en-tête ; <see cref="ReplayConditions.Dry"/> s'il n'en contient pas.</summary>
    /// <exception cref="InvalidDataException">Champ météo illisible ou incohérent.</exception>
    public static ReplayConditions Read(ReplayHeader header)
    {
        ReplayConditions weatherConditions = ReadWeather(header);
        IReadOnlyDictionary<string, string> p = header.DriverParameters;
        if (p.TryGetValue(BlanketKey, out string? blanketText))
        {
            if (!float.TryParse(blanketText, NumberStyles.Float, Invariant, out float blanket) || !float.IsFinite(blanket) || (blanket != 0f && blanket is < 40f or > 100f))
                throw new InvalidDataException("Replay incohérent : couverture chauffante illisible.");
            weatherConditions = weatherConditions with { TireBlanketC = blanket };
        }
        if (!p.ContainsKey(SkyModeKey)) return weatherConditions;
        if (!long.TryParse(p.GetValueOrDefault(SkyStartKey), NumberStyles.None, Invariant, out long ticks)
            || !int.TryParse(p.GetValueOrDefault(SkyRateKey), NumberStyles.None, Invariant, out int rate) || rate < 1
            || !byte.TryParse(p[SkyModeKey], NumberStyles.None, Invariant, out byte mode))
            throw new InvalidDataException("Replay incohérent : paramètres d'horloge du ciel illisibles.");
        return weatherConditions with { SkyStartUtcTicks = ticks, SkyRate = rate, SkyMode = mode };
    }

    private static ReplayConditions ReadWeather(ReplayHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        IReadOnlyDictionary<string, string> p = header.DriverParameters;
        List<string> keyNames = [.. p.Keys.Where(k => k.StartsWith(KeyPrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
        InitialTrackWater water = InitialTrackWater.FromWeather;
        if (p.TryGetValue(WaterKey, out string? waterText))
        {
            if (!Enum.TryParse(waterText, false, out water) || !Enum.IsDefined(water))
                throw new InvalidDataException($"Replay incohérent : état initial de la piste « {waterText} » inconnu.");
        }
        string? compound = p.TryGetValue(CompoundKey, out string? name) && name.Length > 0 ? name : null;
        WindSettings? windSettings = ReadWind(p);
        if (keyNames.Count == 0) return new(WeatherTimeline.Dry, water, compound, windSettings);

        double scale = 1;
        if (p.TryGetValue(ScaleKey, out string? scaleText) &&
            !(double.TryParse(scaleText, NumberStyles.Float, Invariant, out scale) && scale > 0 && double.IsFinite(scale)))
            throw new InvalidDataException($"Replay incohérent : accélération de la météo « {scaleText} » invalide.");
        List<WeatherKey> keys = new(keyNames.Count);
        foreach (string keyName in keyNames)
        {
            string[] parts = p[keyName].Split(';');
            if (parts.Length != 4 || !double.TryParse(parts[0], NumberStyles.Float, Invariant, out double t)
                || !float.TryParse(parts[1], NumberStyles.Float, Invariant, out float intensity)
                || !float.TryParse(parts[2], NumberStyles.Float, Invariant, out float clouds)
                || !float.TryParse(parts[3], NumberStyles.Float, Invariant, out float air))
                throw new InvalidDataException($"Replay incohérent : clé météo « {keyName} » illisible.");
            keys.Add(new WeatherKey(t, intensity, clouds, air));
        }
        try { return new(new WeatherTimeline(keys, scale), water, compound, windSettings); }
        catch (ArgumentException ex) { throw new InvalidDataException("Replay incohérent : chronologie météo invalide (" + ex.Message + ").", ex); }
    }

    private static WindSettings? ReadWind(IReadOnlyDictionary<string, string> p)
    {
        if (!p.TryGetValue(WindModeKey, out string? modeText)) return null;
        if (!Enum.TryParse(modeText, false, out WindMode mode) || !Enum.IsDefined(mode)
            || !p.TryGetValue(WindAzimuthKey, out string? azimuthText) || !float.TryParse(azimuthText, NumberStyles.Float, Invariant, out float azimuth) || !float.IsFinite(azimuth)
            || !p.TryGetValue(WindSeedKey, out string? seedText) || !uint.TryParse(seedText, NumberStyles.None, Invariant, out uint seed)
            || !p.TryGetValue(WindCarKey, out string? carText) || carText is not ("0" or "1"))
            throw new InvalidDataException("Replay incohérent : paramètres de vent illisibles.");
        return new WindSettings(mode, azimuth, seed, carText == "1");
    }

    /// <summary>Composé demandé, validé contre le véhicule ; null reste « celui par défaut ».</summary>
    /// <exception cref="InvalidDataException">Composé inconnu du véhicule, message en français avec la liste des composés.</exception>
    public static string? ResolveCompound(VehicleConfiguration vehicle, string? compound)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        if (compound is null) return null;
        string[] names = [.. vehicle.TireCompoundOptions.Select(option => option.Name)];
        if (!names.Contains(compound, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException($"Rejeu impossible : le composé de pneus « {compound} » du replay n'existe pas sur ce véhicule (disponibles : {string.Join(", ", names)}).");
        return compound;
    }
}
