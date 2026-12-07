using System.Numerics;
using System.Text;
using RacingGame.Frontend;
using RacingGame.Frontend.Weather;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Host;

/// <summary>Ce que l'hôte fournit à la météo à chaque image : chronologie, état d'eau, route, compose, vent.</summary>
internal readonly record struct WeatherSources(WeatherTimeline? Timeline, bool HasWater, WaterSnapshot? Snapshot, RoadAlignment? Road,
    float WetnessReferenceMeters, string? TireCompound, WindSettings? Wind);

/// <summary>
/// Météo publiée par l'hôte : lissage de la pluie, des nuages et de l'humidité du sol (<see cref="WeatherLookModel"/>), aspect de la
/// scène (<see cref="WeatherLookView"/>), débit de pluie, ligne de HUD (tendance, état de la piste sous la voiture).
/// </summary>
internal sealed class WeatherPublisher : IFramePublisher
{
    /// <summary>Lecteur des sources de l'image, posé par l'hôte une fois ; sans lecteur, <see cref="Publish"/> n'écrit rien.</summary>
    public Func<WeatherSources>? Sources { get; set; }

    /// <summary>Le lissage de la météo survit au changement d'essai : rien à remettre à zéro.</summary>
    public void Reset() { }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        if (Sources is not { } read) return;
        WeatherSources s = read();
        Fill(ref view.Weather, s.Timeline, s.HasWater, s.Snapshot, s.Road, s.WetnessReferenceMeters,
            new Vector2(context.Player.State.PositionMeters.X, context.Player.State.PositionMeters.Y), context.Latest.SimulationTimeSeconds,
            s.TireCompound, s.Wind, context.Coordinates);
    }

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

    /// <summary>Aspect de la scène (base de <see cref="SetBase"/>) pour un ciel, une pluie et un sol donnés, sans lissage (fixture d'eau).</summary>
    public WeatherLookView LookAt(float cloudCover01, float intensity, float offRoadDepthMeters) =>
        ToView(WeatherLookModel.Compute(in _dry, WeatherLookModel.Target(true, cloudCover01, intensity, offRoadDepthMeters)));

    /// <summary>Aspect de la scène pour une météo donnée (scénarios).</summary>
    public static WeatherLookView Look(in WeatherBaseCommand dry, float clouds, float rain, float ground)
    {
        WeatherLookBase reference = new(dry.SunEnergy, dry.AmbientEnergy, dry.BackgroundEnergy, dry.SkyAffect, dry.AmbientColor, dry.FogColor);
        return ToView(WeatherLookModel.Compute(in reference, new WeatherInputs(clouds, rain, ground)));
    }

    /// <summary>Remplit <paramref name="target"/> ; la position de la voiture (plan de la piste, repère ISO) donne l'état de la piste. Sans allocation.</summary>
    public void Fill(ref WeatherView target, WeatherTimeline? timeline, bool hasWater, WaterSnapshot? snapshot, RoadAlignment? road,
        float wetnessReferenceMeters, Vector2 carPosition, double simulatedSeconds, string? tireCompound,
        WindSettings? wind = null, EngineCoordinates coordinates = default)
    {
        FillWind(ref target, timeline, wind, coordinates, simulatedSeconds);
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

    private WindModel? _windModel;
    private WindSettings _windSettings;
    private WeatherTimeline? _windTimeline;
    private Vector3 _scrollIso;
    private double _scrollTime, _lastWindTime;
    private const double ScrollStepSeconds = 0.05;
    private const int ScrollMaxSteps = 2000;

    /// <summary>Vent publié et défilement des rafales (intégrale en temps simulé, figée en pause). Sans allocation hors création du modèle.</summary>
    private void FillWind(ref WeatherView target, WeatherTimeline? timeline, WindSettings? wind, EngineCoordinates coordinates, double t)
    {
        if (timeline is null || wind is not { } settings || settings.Mode == WindMode.Calm)
        {
            target.WindVelocity = default;
            target.WindMeanMps = 0f;
            target.WindScrollMeters = default;
            _windModel = null;
            return;
        }
        if (_windModel is null || !ReferenceEquals(_windTimeline, timeline) || _windSettings != settings)
        {
            _windModel = new WindModel(timeline, settings);
            _windTimeline = timeline;
            _windSettings = settings;
            _scrollIso = default;
            _scrollTime = 0d;
        }
        if (t < _lastWindTime) { _scrollIso = default; _scrollTime = 0d; }
        _lastWindTime = t;
        // Intégrale à pas fixe sur le temps simulé : indépendante de la cadence d'affichage.
        int steps = 0;
        while (_scrollTime + ScrollStepSeconds <= t && steps++ < ScrollMaxSteps)
        {
            _scrollIso += _windModel.Evaluate(_scrollTime + ScrollStepSeconds * 0.5).VelocityMps * (float)ScrollStepSeconds;
            _scrollTime += ScrollStepSeconds;
        }
        if (steps >= ScrollMaxSteps) _scrollTime = t;
        WindSample sample = _windModel.Evaluate(t);
        Vector3 scroll = _scrollIso + sample.VelocityMps * (float)(t - _scrollTime);
        target.WindVelocity = coordinates.Direction(sample.VelocityMps);
        target.WindMeanMps = sample.MeanMps;
        target.WindScrollMeters = coordinates.Direction(scroll);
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

/// <summary>Aspect de la scène pour des nuages, une pluie et une humidité du sol imposés (référence des scénarios).</summary>
public static class HostWeatherLook
{
    public static WeatherLookView Compute(in WeatherBaseCommand dry, float clouds, float rain, float ground) =>
        WeatherPublisher.Look(in dry, clouds, rain, ground);
}
