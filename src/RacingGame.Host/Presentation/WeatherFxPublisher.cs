using RacingGame.Host.Features;
using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Météo de présentation (plan 68, prompt 06) : transcription de CloudField.Present, HeatHaze01 et RainParticles.Present du client Godot.
/// Dérive et couverture lissée des nuages, mirage, quantité, durée et traînée de la pluie, vitesse de l'air à la caméra.
/// </summary>
internal sealed class WeatherFxPublisher : IHostFeature, IResettableFeature
{
    public string Name => "weather-fx";

    private const float PeriodMeters = (float)PresentationConstants.CloudPeriodMeters, MinimumWindSpeed = 3f, WindSpeedFactor = 1.5f, WindAzimuthDegrees = 45f, SmoothingSeconds = 10f;
    private const float InitialCoverage = 0.2f, FallSpeedMps = 9f, BoxMeters = 30f, StreakSecondsOfMotion = 1f / 40f;
    private const float MinLifetimeSeconds = 0.12f, MaxLifetimeSeconds = 3.5f, MinStreakMeters = 0.3f, MaxStreakMeters = 2.2f;
    private const float MaxCameraSpeedMps = 150f;

    private static readonly Vector2 DefaultWind = new(MathF.Sin(WindAzimuthDegrees * MathF.PI / 180f), -MathF.Cos(WindAzimuthDegrees * MathF.PI / 180f));

    private Vector2 _wind = DefaultWind;
    private Vector2 _offset;
    private float _coverage = InitialCoverage;
    private bool _coverageKnown;
    private Vector3 _lastCamera;
    private bool _hasCamera;

    /// <summary>Facteur solaire du mirage (SunDisc · clamp(sin e / 0,5)) du ciel daté ; sans source ou en mode Actuel : 1.</summary>
    public Func<float>? SunHazeSource { get; set; }

    public void Reset()
    {
        _wind = DefaultWind;
        _offset = default;
        _coverage = InitialCoverage;
        _coverageKnown = false;
        _lastCamera = default;
        _hasCamera = false;
    }

    /// <summary>Passages couverts de la spéciale ; null : jamais à l'abri.</summary>
    internal IReadOnlyList<UnderpassInfo>? Shelters { get; init; }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        ref WeatherFxView fx = ref view.WeatherFx;
        fx.CameraSheltered01 = FrameViewBuilder.Sheltered(Shelters, context.Camera.PositionIso);
        ref readonly WeatherView weather = ref view.Weather;
        float step = context.DeltaSeconds;

        // Nuages : direction du vent publié (repli : dernière direction), décalage opposé au sens du vent, modulo la période.
        Vector2 horizontal = new(weather.WindVelocity.X, weather.WindVelocity.Z);
        float windSpeed = horizontal.Length();
        if (windSpeed > 1e-4f) _wind = horizontal / windSpeed;
        _offset -= _wind * MathF.Max(MinimumWindSpeed, WindSpeedFactor * weather.WindMeanMps) * step;
        _offset = new Vector2(PosMod(_offset.X, PeriodMeters), PosMod(_offset.Y, PeriodMeters));
        if (!float.IsNaN(weather.CloudCover01))
        {
            float target = Math.Clamp(weather.CloudCover01, 0f, 1f);
            _coverage = !_coverageKnown ? target : _coverage + (target - _coverage) * (1f - MathF.Exp(-step / SmoothingSeconds));
            _coverageKnown = true;
        }
        fx.CloudOffsetMeters = _offset;
        fx.CloudCover01 = _coverage;

        // Mirage.
        fx.HeatHaze01 = Math.Clamp((weather.AirTemperatureC - 18f) / 17f, 0f, 1f)
            * Math.Clamp(weather.Look.SunFactor, 0f, 1f)
            * (1f - Math.Clamp(weather.Look.OffRoadWetness, 0f, 1f))
            * (1f - Math.Clamp(weather.Rain01, 0f, 1f))
            * (SunHazeSource?.Invoke() ?? 1f);

        // Vitesse de la caméra par différence de pose ; nulle à la 1re image, au-delà de 150 m/s (saut) ou sans durée.
        Vector3 position = view.Camera.Pose.Position;
        Vector3 velocity = default;
        if (_hasCamera && context.DeltaSeconds > 1e-4f)
            velocity = (position - _lastCamera) / (context.Coordinates.MetersToEngineUnits * context.DeltaSeconds);
        if (velocity.LengthSquared() > MaxCameraSpeedMps * MaxCameraSpeedMps) velocity = default;
        _lastCamera = position;
        _hasCamera = true;
        fx.CameraAirVelocity = velocity;

        // Pluie : air relatif à la caméra, la chute étant dirigée vers le bas du repère moteur (z ISO négatif).
        float intensity = float.IsFinite(weather.Rain01) ? Math.Clamp(weather.Rain01, 0f, 1f) : 0f;
        fx.RainAmount01 = intensity;
        Vector3 relative = context.Coordinates.Direction(new Vector3(0f, 0f, -FallSpeedMps)) - velocity;
        float speed = MathF.Max(relative.Length(), 1e-3f);
        fx.RainLifetimeSeconds = Math.Clamp(BoxMeters / speed, MinLifetimeSeconds, MaxLifetimeSeconds);
        fx.RainStreakMeters = Math.Clamp(speed * StreakSecondsOfMotion, MinStreakMeters, MaxStreakMeters);
    }

    private static float PosMod(float value, float period)
    {
        float result = value % period;
        return result < 0f ? result + period : result;
    }
}
