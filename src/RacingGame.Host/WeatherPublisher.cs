using System.Numerics;
using System.Text;
using RacingGame.Frontend.Weather;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Host;

/// <summary>Aspect sec de la scène capturé par le client au démarrage (soleil, ambiance, ciel, brouillard), couleurs linéaires.</summary>
public readonly record struct WeatherBaseCommand(float SunEnergy, float AmbientEnergy, float BackgroundEnergy, float SkyAffect,
    Vector4 AmbientColor, Vector4 FogColor);

/// <summary>
/// Météo publiée par l'hôte : lissage de la pluie, des nuages et de l'humidité du sol (<see cref="WeatherLookModel"/>), aspect de la
/// scène (<see cref="WeatherLookView"/>), débit de pluie, ligne de HUD (tendance, état de la piste sous la voiture).
/// </summary>
internal sealed class WeatherPublisher
{
    private WeatherLookBase _dry;
    private WeatherInputs _weather;
    private float _rainOverride = -1f;

    /// <summary>Météo lissée (nuages, pluie, humidité du sol), lue par l'audio.</summary>
    public WeatherInputs Smoothed => _weather;

    public void SetBase(in WeatherBaseCommand dry) =>
        _dry = new WeatherLookBase(dry.SunEnergy, dry.AmbientEnergy, dry.BackgroundEnergy, dry.SkyAffect, dry.AmbientColor, dry.FogColor);

    /// <summary>Intensité de pluie imposée de 0 à 1 (particules, pare-brise) ; négatif : suit la météo.</summary>
    public void SetRainOverride(float intensity01) => _rainOverride = intensity01 < 0f ? -1f : intensity01;

    /// <summary>Un pas de lissage sur le temps réel ; sans état d'eau la météo reste sèche.</summary>
    public void Update(bool hasWater, WaterSnapshot? snapshot, double delta)
    {
        if (!hasWater) return;
        WeatherInputs target = WeatherLookModel.Target(snapshot is not null, snapshot?.CloudCover01 ?? 0f, snapshot?.Intensity ?? 0f,
            snapshot?.OffRoadDepthMeters ?? 0f);
        _weather = WeatherLookModel.Smooth(_weather, target, delta);
    }

    /// <summary>Aspect de la scène pour une météo donnée (clients sans hôte : vérifications).</summary>
    public static WeatherLookView Look(in WeatherBaseCommand dry, float clouds, float rain, float ground)
    {
        WeatherLookBase reference = new(dry.SunEnergy, dry.AmbientEnergy, dry.BackgroundEnergy, dry.SkyAffect, dry.AmbientColor, dry.FogColor);
        return ToView(WeatherLookModel.Compute(in reference, new WeatherInputs(clouds, rain, ground)));
    }

    /// <summary>Remplit <paramref name="target"/> ; la position de la voiture (plan de la piste, repère ISO) donne l'état de la piste. Sans allocation.</summary>
    public void Fill(ref WeatherView target, WeatherTimeline? timeline, bool hasWater, WaterSnapshot? snapshot, RoadAlignment? road,
        float wetnessReferenceMeters, Vector2 carPosition, double simulatedSeconds, string? tireCompound)
    {
        float rain = _rainOverride >= 0f ? _rainOverride : _weather.Rain;
        target.Rain01 = rain;
        target.RainRateMmPerHour = RainIntensity.ToMillimetersPerHour(rain * 100f);
        target.Look = ToView(WeatherLookModel.Compute(in _dry, _weather));
        target.HudVisible = timeline is null || (timeline.IsDry && !hasWater) ? (byte)0 : (byte)1;
        WeatherSample sky = timeline?.Evaluate(simulatedSeconds) ?? new WeatherSample(0f, 0f, 0.2f, 20f);
        target.HudIntensityPercent = sky.Intensity;
        target.CloudCover01 = sky.CloudCover01;
        target.AirTemperatureC = sky.AirTemperatureC;
        target.HudTrend = timeline is null ? (int)RainTrend.Steady : (int)RainHudStatus.Trend(timeline, simulatedSeconds);
        target.HudWaterLevel = (int)WaterLevel(snapshot, road, wetnessReferenceMeters, carPosition);
        WriteText(tireCompound, target.TireCompound);
    }

    private static TrackWaterLevel WaterLevel(WaterSnapshot? snapshot, RoadAlignment? road, float wetnessReferenceMeters, Vector2 position)
    {
        if (snapshot is null || road is null) return TrackWaterLevel.Dry;
        RoadProjection projection = road.Project(position);
        if (snapshot.Layout.TryLocate(projection.Station, projection.Offset, out int s, out int l, out _, out _))
            return RainHudStatus.Classify(RainHudStatus.DepthFromR8(snapshot.R8[s * snapshot.Layout.LateralCells + l]), wetnessReferenceMeters);
        return RainHudStatus.Classify(snapshot.OffRoadDepthMeters, wetnessReferenceMeters);
    }

    private static WeatherLookView ToView(in WeatherLookState look) => new()
    {
        SunEnergy = look.SunEnergy, AmbientColor = look.AmbientColor, AmbientEnergy = look.AmbientEnergy,
        BackgroundEnergy = look.BackgroundEnergy, FogColor = look.FogColor, FogSkyAffect = look.FogSkyAffect, FogDensity = look.FogDensity,
        AdjustmentEnabled = look.AdjustmentEnabled ? (byte)1 : (byte)0, AdjustmentSaturation = look.AdjustmentSaturation,
        OffRoadWetness = look.OffRoadWetness
    };

    /// <summary>Texte UTF-8 terminé par 0, tronqué à 31 octets au besoin ; sans allocation.</summary>
    private static void WriteText(string? text, Span<byte> destination)
    {
        destination.Clear();
        if (string.IsNullOrEmpty(text)) return;
        Span<byte> body = destination[..(destination.Length - 1)];
        int length = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            int size = rune.Utf8SequenceLength;
            if (length + size > body.Length) break;
            rune.EncodeToUtf8(body[length..]);
            length += size;
        }
    }
}

/// <summary>Aspect de la scène pour des nuages, une pluie et une humidité du sol imposés (bancs de vérification du client).</summary>
public static class HostWeatherLook
{
    public static WeatherLookView Compute(in WeatherBaseCommand dry, float clouds, float rain, float ground) =>
        WeatherPublisher.Look(in dry, clouds, rain, ground);
}
