using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Session;

/// <summary>The shared course and imported contact geometry for one rally stage.</summary>
public sealed class StageSetup(StageCourse course, ImportedTrack terrain, float? pitLimitKph = null, RubberGrid? rubberBaseline = null, RubberSettings? rubberSettings = null, TrackDrainageMap? drainage = null, WeatherTimeline? weather = null)
{
    /// <summary>Half-width of the drainage grid when the stage declares no water block.</summary>
    public const float DefaultDrainageHalfWidthMeters = 12f;
    private TrackDrainageMap? _drainage = drainage;
    /// <summary>Static drainage in road coordinates; <see cref="TrackDrainageMap.Uniform"/> when the stage ships no map.</summary>
    public TrackDrainageMap Drainage => _drainage ??= TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(Course.Road.Length, DefaultDrainageHalfWidthMeters));
    /// <summary>Weather of the session; <see cref="WeatherTimeline.Dry"/> by default (no water state, solver unchanged).</summary>
    public WeatherTimeline Weather { get; } = weather ?? WeatherTimeline.Dry;
    /// <summary>Water on the track at the start; <see cref="InitialTrackWater.FromWeather"/> follows the weather (dry without rain).</summary>
    public InitialTrackWater InitialWater { get; init; } = InitialTrackWater.FromWeather;
    /// <summary>Water on the track for this stage; null when the weather is dry and the track starts dry (solver unchanged).</summary>
    /// <param name="initial">Overrides <see cref="InitialWater"/>.</param>
    public TrackWaterState? CreateWater(InitialTrackWater? initial = null, TrackWaterSettings? settings = null)
    {
        InitialTrackWater start = initial ?? InitialWater;
        if (Weather.IsDry && start is InitialTrackWater.Dry or InitialTrackWater.FromWeather) return null;
        TrackWaterState water = new(Course.Road, Drainage, settings ?? new TrackWaterSettings(), Weather);
        water.Reset(start);
        return water;
    }
    /// <summary>Same stage with another weather, initial water and tire compound (the course, terrain and rubber are shared).</summary>
    public StageSetup WithConditions(WeatherTimeline weather, InitialTrackWater initialWater, string? tireCompound, float tireBlanketC = 0f) =>
        new(Course, Terrain, PitLimitKph, RubberBaseline, RubberSettings, _drainage, weather) { InitialWater = initialWater, TireCompound = tireCompound, TireBlanketC = tireBlanketC, TireBarriers = TireBarriers, MobileObjects = MobileObjects, TracksideDiagnostics = TracksideDiagnostics };
    /// <summary>Tire compound of the session (name of a <c>physics.tires.compounds</c> entry); null = the car's default.
    /// Passed to <c>VehicleConfiguration.ToVehicleSpecs(tireCompound:)</c> when the simulation is created.</summary>
    public string? TireCompound { get; init; }
    /// <summary>Tire blanket temperature (°C) at the start; 0 = none.</summary>
    public float TireBlanketC { get; init; }
    public RubberGrid? RubberBaseline { get; } = rubberBaseline;
    public RubberSettings RubberSettings { get; } = rubberSettings ?? new();
    public float? PitLimitKph { get; } = pitLimitKph;
    public StageCourse Course { get; } = course;
    public ImportedTrack Terrain { get; } = terrain;
    public TireBarrierDefinition[] TireBarriers { get; init; } = [];
    public MobileObjectDefinition[] MobileObjects { get; init; } = [];
    public string[] TracksideDiagnostics { get; init; } = [];

    public VehicleSpawn GetSpawn(in VehicleSpecs specs, out float staticSagMeters)
    {
        RoadFrame frame = Course.Road.At(Course.SpawnStation);
        Vector3 point = frame.Center;
        if (!Terrain.TryQuery(in point, out TrackSurfaceSample surface))
            throw new InvalidOperationException("Stage spawn has no contact surface.");

        float frontSag = specs.EstimateStaticRideHeight(true).RideHeightLossMeters;
        float rearSag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        staticSagMeters = float.Lerp(rearSag, frontSag, specs.FrontWeightDistribution);
        point.Z = surface.HeightMeters + specs.CenterOfMassHeightMeters - staticSagMeters + .05f;

        float yaw = MathF.Atan2(frame.Forward.Y, frame.Forward.X);
        float pitch = MathF.Atan2(Vector2.Dot(frame.Forward, new(surface.Normal.X, surface.Normal.Y)), surface.Normal.Z)
            + MathF.Atan2(frontSag - rearSag, specs.WheelbaseMeters);
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitY, pitch)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitX, frame.Bank);
        return new VehicleSpawn(point, rotation);
    }
}
