using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;

namespace RacingGame.Physics.Configuration;

/// <summary>Loads the supplied vehicle data and maps the fields supported by this physics contract.</summary>
public static class VehicleConfigLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter<Drivetrain>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<GearboxKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<AeroElementKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<AeroActivation>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    };

    public static VehicleConfiguration Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        VehicleConfiguration config = JsonSerializer.Deserialize<VehicleConfiguration>(stream, Options)
            ?? throw new InvalidDataException("Vehicle configuration is empty.");
        config.Validate();
        return config;
    }

    /// <summary>Parses and validates a standalone <c>dashboardLights</c> object, as found in vehicle.json.</summary>
    public static DashboardLightsConfiguration ParseDashboardLights(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        DashboardLightsConfiguration configuration = JsonSerializer.Deserialize<DashboardLightsConfiguration>(json, Options)
            ?? throw new InvalidDataException("dashboardLights is empty.");
        configuration.Validate();
        return configuration;
    }

    public static VehiclePackageDefinition LoadPackage(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        return LoadPackage(stream);
    }

    public static VehiclePackageDefinition LoadPackage(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        VehiclePackageDefinition package = JsonSerializer.Deserialize<VehiclePackageDefinition>(stream, Options)
            ?? throw new InvalidDataException("Vehicle package is empty.");
        if (package.SchemaVersion != 1)
            throw new InvalidDataException($"Unsupported vehicle schema version {package.SchemaVersion}. Expected 1.");
        if (string.IsNullOrWhiteSpace(package.Id) || string.IsNullOrWhiteSpace(package.DisplayName) ||
            package.Physics is null || package.Visual is null)
            throw new InvalidDataException("Vehicle package requires an id, display name, physics and visual settings.");

        package.Physics.Validate();
        package.Visual.Validate();
        package.Audio?.Validate();
        package.DashboardLights?.Validate();
        package.DashboardDisplay?.Validate();
        package.LapTimerDisplay?.Validate();
        return package;
    }
}

public sealed class VehicleConfiguration
{
    // Retain model-specific tuning blocks until the corresponding solver stages consume them.
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; init; }
    public float WheelbaseMeters { get; init; }
    public float FrontTrackMeters { get; init; }
    public float RearTrackMeters { get; init; }
    /// <summary>Required mass breakdown (X forward from the axle midpoint, Y left, Z height above the ground).</summary>
    public List<MassComponentConfiguration>? MassComponents { get; init; }
    public List<ChassisCollisionSphereConfiguration>? ChassisCollisionSpheres { get; init; }
    public ChassisGroundProbesConfiguration? ChassisGroundProbes { get; init; }
    public float WheelRadiusMeters { get; init; }
    public float SteeringRatio { get; init; }
    public float MaximumRoadWheelAngleRadians { get; init; } = 0.52f;
    public SteeringSpecs? Steering { get; init; }
    public float SteeringRateRadPerSecond { get; init; } = 2.5f;
    /// <summary>Lateral acceleration assumed by the digital-steering tarmac assist when limiting the road-wheel angle.</summary>
    public float AssistLateralAccelerationMps2 { get; init; } = 8f;
    public float? AerodynamicDragKgPerMeter { get; init; }
    public AerodynamicsSpec? Aerodynamics { get; init; }
    public float? FrontBrakeTorqueNm { get; init; }
    public float? RearBrakeTorqueNm { get; init; }
    /// <summary>Tank capacity from <c>physics.fuel.capacityKg</c>; 0 without a fuel block.</summary>
    public float FuelCapacityKg => Fuel?.CapacityKg ?? 0f;
    public PitLimiterSpecs? PitLimiter { get; init; }
    public FuelSpecs? Fuel { get; init; }
    public EngineThermalSpecs? EngineThermal { get; init; }
    public UpshiftSpecs? Upshift { get; init; }
    /// <summary>Optional electronic aids fitted to the car.</summary>
    public DriverAidsConfiguration? DriverAids { get; init; }
    /// <summary>Settings adjustable from the cockpit; absent means the aids and maps are fixed.</summary>
    public CockpitSpecs? Cockpit { get; init; }
    public Drivetrain Drivetrain { get; init; }

    public EngineConfiguration Engine { get; init; } = new();
    public GearboxConfiguration Gearbox { get; init; } = new();
    public SuspensionConfiguration Suspension { get; init; } = new();
    public TireConfiguration Tires { get; init; } = new();
    public DifferentialSetConfiguration Differentials { get; init; } = new();
    public SurfaceSetConfiguration Surfaces { get; init; } = new();

    /// <summary>Reserved mass component name of the driver (exactly one).</summary>
    public const string DriverComponentName = "driver";
    /// <summary>Reserved mass component name of the fuel load (at most one).</summary>
    public const string FuelComponentName = "fuel";
    public const float MinimumDriverMassKg = 40f;
    public const float MaximumDriverMassKg = 150f;

    /// <summary>Driver mass of the manifest's <c>driver</c> component, in kilograms.</summary>
    [JsonIgnore]
    public float DefaultDriverMassKg => MassComponents?.FirstOrDefault(IsDriver)?.MassKg ?? 0f;

    /// <param name="fuelLoadKg">Fuel load at the start (kg); null keeps the default load.</param>
    /// <param name="driverMassKg">Driver mass (kg, 40 to 150); null keeps the manifest's driver.</param>
    public VehicleSpecs ToVehicleSpecs(float? fuelLoadKg = null, float? driverMassKg = null)
    {
        if (MassComponents is not { Count: > 0 } components)
            throw new InvalidDataException("physics.massComponents is required.");
        float driver = driverMassKg ?? DefaultDriverMassKg;
        if (!float.IsFinite(driver) || driver < MinimumDriverMassKg || driver > MaximumDriverMassKg)
            throw new ArgumentOutOfRangeException(nameof(driverMassKg), driver,
                $"The driver mass must lie between {MinimumDriverMassKg} and {MaximumDriverMassKg} kg.");
        List<MassComponentConfiguration> loaded = components.Select(component => IsDriver(component)
            ? component.WithMass(driver)
            : component).ToList();
        if (Fuel is null || loaded.FirstOrDefault(IsFuel) is not { } tank)
        {
            var (mass, center, inertia, offDiagonal) = MassComponentConfiguration.Combine(loaded);
            VehicleSpecs plain = ToVehicleSpecs(mass, 0.5f + center.X / WheelbaseMeters, center.Y, center.Z, inertia, offDiagonal);
            plain.DriverMassKg = driver;
            return plain;
        }

        float load = fuelLoadKg ?? tank.MassKg;
        if (!float.IsFinite(load) || load < 0f || load > FuelCapacityKg + 0.001f)
            throw new ArgumentOutOfRangeException(nameof(fuelLoadKg), load,
                $"The fuel load must lie between 0 and {FuelCapacityKg} kg.");
        // "Dry" here means without fuel; the driver stays in.
        var (dryMass, dryCenter, dryInertia, dryOffDiagonal) =
            MassComponentConfiguration.Combine(loaded.Where(component => !IsFuel(component)).ToList());
        float[] tankInertia = tank.InertiaKgM2;
        FuelTankSpecs fuelTank = new(dryMass, dryCenter, dryInertia, dryOffDiagonal,
            new(tank.PositionMeters[0], tank.PositionMeters[1], tank.PositionMeters[2]),
            new(tankInertia[0] / tank.MassKg, tankInertia[1] / tank.MassKg, tankInertia[2] / tank.MassKg));
        MassProperties properties = fuelTank.At(load);
        VehicleSpecs specs = ToVehicleSpecs(properties.MassKg, 0.5f + properties.CenterMeters.X / WheelbaseMeters,
            properties.CenterMeters.Y, properties.CenterMeters.Z, properties.InertiaKgM2, properties.InertiaOffDiagonalKgM2);
        specs.DriverMassKg = driver;
        specs.FuelLoadKg = load;
        specs.FuelTank = fuelTank;
        return specs;
    }

    /// <summary>Mass of the <c>fuel</c> component (the default load), or 0 without a <c>fuel</c> section.</summary>
    [JsonIgnore]
    public float DefaultFuelLoadKg => Fuel is null ? 0f : MassComponents?.FirstOrDefault(IsFuel)?.MassKg ?? 0f;

    private static bool IsDriver(MassComponentConfiguration? component) =>
        string.Equals(component?.Name, DriverComponentName, StringComparison.OrdinalIgnoreCase);

    private static bool IsFuel(MassComponentConfiguration? component) =>
        string.Equals(component?.Name, FuelComponentName, StringComparison.OrdinalIgnoreCase);

    private static readonly string[] RemovedMassFields =
        ["massKg", "inertiaTensorKgM2", "frontWeightDistribution", "centerOfMassHeightMeters"];

    private VehicleSpecs ToVehicleSpecs(float mass, float frontWeight, float lateralCenter, float centerHeight,
        Vector3 inertia, Vector3 offDiagonal) => new()
    {
        MassKg = mass,
        InertiaTensorKgM2 = inertia,
        InertiaOffDiagonalKgM2 = offDiagonal,
        WheelbaseMeters = WheelbaseMeters,
        FrontWeightDistribution = frontWeight,
        FrontTrackMeters = FrontTrackMeters,
        RearTrackMeters = RearTrackMeters,
        CenterOfMassHeightMeters = centerHeight,
        CenterOfMassLateralOffsetMeters = lateralCenter,
        ChassisCollisionSpheres = ChassisCollisionSpheres?.Select(ChassisCollisionSphereConfiguration.ToSpec).ToArray(),
        ChassisGroundProbes = ChassisGroundProbes?.ToSpec(),
        WheelRadiusMeters = WheelRadiusMeters,
        TireWidthMeters = Tires.WidthMeters,
        FrontTireModel = Tires.FrontModel,
        RearTireModel = Tires.RearModel,
        SteeringRatio = SteeringRatio,
        MaximumRoadWheelAngleRadians = MaximumRoadWheelAngleRadians,
        Steering = Steering,
        AerodynamicDragKgPerMeter = AerodynamicDragKgPerMeter,
        Aerodynamics = Aerodynamics,
        FrontBrakeTorqueNm = FrontBrakeTorqueNm,
        RearBrakeTorqueNm = RearBrakeTorqueNm,
        FuelCapacityKg = FuelCapacityKg,
        PitLimiter = PitLimiter,
        Fuel = Fuel,
        EngineThermal = EngineThermal,
        Upshift = Upshift,
        Abs = DriverAids?.Abs,
        TractionControl = DriverAids?.TractionControl,
        Cockpit = Cockpit,
        EngineIdleRpm = Engine.IdleRpm,
        EngineRedlineRpm = Engine.RedlineRpm,
        EngineDynamics = Engine.Dynamics,
        IdleCombustionFluctuation = Engine.IdleCombustionFluctuation,
        EngineLimiter = Engine.Limiter,
        EngineTorqueCurveNm = Engine.TorqueCurve
            .Where(point => point.Length >= 2)
            .Select(point => new EngineTorquePoint(point[0], point[1]))
            .ToArray(),
        ForwardGearRatios = Gearbox.ForwardRatios.ToArray(),
        ReverseGearRatio = Gearbox.ReverseRatio,
        FinalDriveRatio = Gearbox.FinalDriveRatio,
        TorqueConverterStallRpm = Gearbox.TorqueConverterStallRpm,
        ClutchDynamics = Gearbox.Clutch,
        ConverterDynamics = Gearbox.Converter,
        GearboxInputInertiaKgM2 = Gearbox.InputInertiaKgM2,
        DrivetrainEfficiency = Gearbox.Efficiency,
        GearChange = Gearbox.ShiftDynamics,
        Drivetrain = Drivetrain,
        SuspensionTravelMeters = Suspension.TravelMeters,
        SuspensionSpringRateNPerMeter = Suspension.SpringRateNPerMeter,
        SuspensionDampingNsPerMeter = Suspension.DampingNsPerMeter,
        HydraulicDampers = Suspension.HydraulicDampers,
        FrontSuspension = Suspension.Front?.ToSpec(Suspension),
        RearSuspension = Suspension.Rear?.ToSpec(Suspension),
        FrontUnsprungWheel = Suspension.Front?.UnsprungWheel ?? Suspension.UnsprungWheel,
        RearUnsprungWheel = Suspension.Rear?.UnsprungWheel ?? Suspension.UnsprungWheel,
        TireLongitudinalGrip = Tires.LongitudinalGrip,
        TireLateralGrip = Tires.LateralGrip,
        TireRollingResistance = Tires.RollingResistance,
        ContactPatchHalfLengthMeters = Tires.ContactPatchHalfLengthMeters,
        ContactPatchHalfWidthMeters = Tires.ContactPatchHalfWidthMeters,
        WheelInertiaKgM2 = Tires.WheelInertiaKgM2,
        TireStaticStiffness = Tires.StaticStiffness,
        TireStaticVelocityDamping = Tires.StaticVelocityDamping,
        TireLongitudinalSlipStiffness = Tires.LongitudinalSlipStiffness,
        Turbo = Engine.Turbo,
        FrontDifferential = Differentials.Front.ToSpec(),
        CenterDifferential = Differentials.Center.ToSpec(),
        RearDifferential = Differentials.Rear.ToSpec(),
        CenterDiffHandbrakeThreshold = Differentials.Center.HandbrakeDisengageThreshold,
        CenterViscousCouplingNmPerRadPerSec = Differentials.Center.ViscousCouplingNmPerRadPerSec,
        TarmacDryProfile = Surfaces.TarmacDry.ToSpec(Tires.Compound?.Front),
        TarmacWetProfile = Surfaces.TarmacWet.ToSpec(Tires.Compound?.Front),
        GravelProfile = Surfaces.Gravel.ToSpec(Tires.Compound?.Front),
        DirtProfile = Surfaces.Dirt?.ToSpec(Tires.Compound?.Front),
        MudProfile = Surfaces.Mud.ToSpec(Tires.Compound?.Front),
        SnowProfile = Surfaces.Snow.ToSpec(Tires.Compound?.Front),
        IceProfile = Surfaces.Ice.ToSpec(Tires.Compound?.Front),
        RearSurfaces = RearAxleSurfaces()
    };

    /// <summary>Rear-axle profiles when the rear compound is set; null when it is absent (the rear then shares the front profiles).</summary>
    private AxleSurfaceProfiles? RearAxleSurfaces()
    {
        if (Tires.Compound?.Rear is not { } rear) return null;
        return new AxleSurfaceProfiles(Surfaces.TarmacDry.ToSpec(rear), Surfaces.TarmacWet.ToSpec(rear),
            Surfaces.Gravel.ToSpec(rear), Surfaces.Dirt?.ToSpec(rear), Surfaces.Mud.ToSpec(rear),
            Surfaces.Snow.ToSpec(rear), Surfaces.Ice.ToSpec(rear));
    }

    public void Validate()
    {
        if (Engine?.TorqueCurve is null || Engine.TorqueCurve.Any(point => point is null) || Gearbox?.ForwardRatios is null ||
            Suspension is null || Tires is null || Differentials is not { Front: not null, Center: not null, Rear: not null } ||
            Surfaces is not { TarmacDry: not null, TarmacWet: not null, Gravel: not null, Mud: not null, Snow: not null, Ice: not null })
            throw new InvalidDataException("Vehicle configuration blocks and their entries must not be null.");
        if (AdditionalSpecs is { } extra)
            foreach (string key in extra.Keys)
                if (RemovedMassFields.Contains(key, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidDataException($"physics.{key} is no longer supported; describe the masses with physics.massComponents.");
        if (Steering is { RemovedRoadTorqueRetention: not null } or { RemovedColumnFrictionNm: not null })
            throw new InvalidDataException("physics.steering.roadTorqueRetention and physics.steering.columnFrictionNm were removed: " +
                "the steering column is now a pure aligning torque. Delete both keys and tune the weight, damping, inertia and " +
                "friction in the force feedback settings (docs/force-feedback.md).");
        if (Steering is { RemovedCues: not null })
            throw new InvalidDataException("physics.steering.cues was removed: the steering column torque is the physical torque alone, " +
                "with no synthetic cue (front saturation, rear breakaway, slip vibration, ABS pulses, road share). Delete the key; " +
                "see docs/force-feedback.md, section \"Principe : physique pure\", and the specification of the project.");
        if (MassComponents is not { Count: > 0 })
            throw new InvalidDataException("physics.massComponents is required.");
        if (ChassisCollisionSpheres is not { Count: > 0 and <= 12 })
            throw new InvalidDataException("physics.chassisCollisionSpheres is required (1 to 12 spheres).");
        if (MassComponents.Count(IsDriver) != 1)
            throw new InvalidDataException("physics.massComponents requires exactly one 'driver' component.");
        if (!(DefaultDriverMassKg >= MinimumDriverMassKg && DefaultDriverMassKg <= MaximumDriverMassKg))
            throw new InvalidDataException(
                $"The 'driver' mass component must weigh between {MinimumDriverMassKg} and {MaximumDriverMassKg} kg.");
        if (MassComponents.Count(IsFuel) > 1)
            throw new InvalidDataException("physics.massComponents allows at most one 'fuel' component.");
        if (Fuel is not null)
        {
            if (MassComponents.Count(IsFuel) != 1)
                throw new InvalidDataException("physics.fuel requires exactly one 'fuel' component in physics.massComponents.");
            if (!(FuelCapacityKg > 0f))
                throw new InvalidDataException("physics.fuel.capacityKg must be positive.");
            if (!(DefaultFuelLoadKg <= FuelCapacityKg + 0.001f))
                throw new InvalidDataException("The 'fuel' mass component must not exceed physics.fuel.capacityKg.");
        }
        if (Engine.TorqueCurve.Any(point => point.Length < 2))
            throw new InvalidDataException("engine.torqueCurve requires an RPM and torque for each sample.");
        if (Aerodynamics is { IsValid: false })
            throw new InvalidDataException("Invalid physics.aerodynamics body, element, map, cooling or actuator settings.");
        foreach ((string name, float? value) in new (string, float?)[] { ("wheelInertiaKgM2", Tires.WheelInertiaKgM2),
                     ("staticStiffness", Tires.StaticStiffness), ("staticVelocityDamping", Tires.StaticVelocityDamping),
                     ("longitudinalSlipStiffness", Tires.LongitudinalSlipStiffness) })
            if (value is { } number && !(number > 0f && float.IsFinite(number)))
                throw new InvalidDataException($"physics.tires.{name} must be positive and finite.");
        if (Tires.Compound is { } compound && (!compound.Front.IsValid || compound.Rear is { IsValid: false }))
            throw new InvalidDataException("physics.tires.compound requires positive longitudinalGrip, lateralGrip and peakSlipAngleDegrees for each axle.");
        if (DriverAids?.Abs?.Cycle is { IsValid: false })
            throw new InvalidDataException("Invalid driverAids.abs.cycle: holdSeconds 0..0.1, reapplyStepFraction 0.01..1, reapplyStepSeconds 0.002..0.1, recoverySlipFraction 0.1..1, minimumPressure 0..0.9.");
        if (!ToVehicleSpecs().IsValid)
            throw new InvalidDataException("Vehicle configuration has invalid dimensions, mass properties or solver settings.");
        if (Engine.TorqueCurve.Count == 0 || Gearbox.ForwardRatios.Count == 0 ||
            Tires.RadiusMeters <= 0 || Tires.LongitudinalGrip <= 0)
            throw new InvalidDataException("Engine, gearbox, suspension, and tire settings must be populated with positive values.");
        if (!(SteeringRateRadPerSecond > 0f) || !float.IsFinite(SteeringRateRadPerSecond))
            throw new InvalidDataException("Steering rate must be positive and finite.");
        if (Gearbox.ShiftSchedule is { } schedule &&
            (schedule.Count != Gearbox.ForwardRatios.Count - 1 || schedule.Any(shift => !shift.IsValid)))
            throw new InvalidDataException("Automatic gearbox needs one valid shift schedule entry per adjacent gear pair.");
    }
}

public sealed class EngineConfiguration
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; init; }
    public float IdleRpm { get; init; }
    public float RedlineRpm { get; init; }
    public List<float[]> TorqueCurve { get; init; } = [];
    public TurboEngineSpecs Turbo { get; init; }
    public EngineDynamicsSpecs? Dynamics { get; init; }
    public IdleCombustionFluctuationSpecs? IdleCombustionFluctuation { get; init; }
    public EngineLimiterSpecs? Limiter { get; init; }
}
public sealed class GearboxConfiguration
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; init; }
    public List<float> ForwardRatios { get; init; } = [];
    public float ReverseRatio { get; init; }
    public float FinalDriveRatio { get; init; }
    public float TorqueConverterStallRpm { get; init; }
    public ClutchDynamicsSpecs? Clutch { get; init; }
    public TorqueConverterDynamicsSpecs? Converter { get; init; }
    public float? InputInertiaKgM2 { get; init; }
    public float? Efficiency { get; init; }
    public List<AutomaticGearShift>? ShiftSchedule { get; init; }
    public GearChangeSpecs? ShiftDynamics { get; init; }

    public int SelectForwardGear(int gear, float engineRpm, float speedMps, float throttle)
    {
        if (gear < 1 || gear > ForwardRatios.Count) return gear;
        if (ShiftSchedule is not { } schedule)
        {
            if (gear < ForwardRatios.Count && engineRpm >= 6350f) return gear + 1;
            if (gear > 1 && engineRpm > 0f && engineRpm <= 2450f && speedMps > 4f) return gear - 1;
            return gear;
        }

        float speedKph = speedMps * 3.6f;
        if (gear <= schedule.Count && speedKph >= schedule[gear - 1].UpshiftKph(throttle)) return gear + 1;
        if (gear > 1 && speedKph <= schedule[gear - 2].DownshiftKph(throttle)) return gear - 1;
        return gear;
    }
}

public readonly record struct AutomaticGearShift(float LightUpshiftKph, float FullUpshiftKph,
    float CoastDownshiftKph, float FullDownshiftKph)
{
    internal bool IsValid => float.IsFinite(FullUpshiftKph) && CoastDownshiftKph > 0f &&
        CoastDownshiftKph < LightUpshiftKph && LightUpshiftKph <= FullUpshiftKph &&
        CoastDownshiftKph <= FullDownshiftKph && FullDownshiftKph < FullUpshiftKph;

    internal float UpshiftKph(float throttle) => LightUpshiftKph + (FullUpshiftKph - LightUpshiftKph) * throttle;
    internal float DownshiftKph(float throttle) => CoastDownshiftKph + (FullDownshiftKph - CoastDownshiftKph) * throttle;
}
public sealed class SuspensionConfiguration
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; init; }
    public float TravelMeters { get; init; }
    public float SpringRateNPerMeter { get; init; }
    public float DampingNsPerMeter { get; init; }
    public HydraulicDamperSpecs HydraulicDampers { get; init; }
    public UnsprungWheelSpecs? UnsprungWheel { get; init; }
    public AxleSuspensionConfiguration? Front { get; init; }
    public AxleSuspensionConfiguration? Rear { get; init; }
}

public sealed class AxleSuspensionConfiguration
{
    public float? TravelMeters { get; init; }
    public float? SpringRateNPerMeter { get; init; }
    public float? DampingNsPerMeter { get; init; }
    public HydraulicDamperSpecs? HydraulicDampers { get; init; }
    public UnsprungWheelSpecs? UnsprungWheel { get; init; }
    public float AntiRollRateNPerMeter { get; init; }

    internal AxleSuspensionSpecs ToSpec(SuspensionConfiguration shared) => new(
        TravelMeters ?? shared.TravelMeters, SpringRateNPerMeter ?? shared.SpringRateNPerMeter,
        DampingNsPerMeter ?? shared.DampingNsPerMeter, HydraulicDampers ?? shared.HydraulicDampers, AntiRollRateNPerMeter);
}
public sealed class TireConfiguration
{
    public float? WidthMeters { get; init; }
    public TireModelSettings? FrontModel { get; init; }
    public TireModelSettings? RearModel { get; init; }
    /// <summary>Compound per axle; absent = surfaces carry absolute coefficients (legacy).</summary>
    public TireCompoundSetConfiguration? Compound { get; init; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; init; }
    public float RadiusMeters { get; init; }
    public float LongitudinalGrip { get; init; }
    public float LateralGrip { get; init; }
    public float RollingResistance { get; init; }
    public float ContactPatchHalfLengthMeters { get; init; }
    public float ContactPatchHalfWidthMeters { get; init; }
    public float? WheelInertiaKgM2 { get; init; }
    public float? StaticStiffness { get; init; }
    public float? StaticVelocityDamping { get; init; }
    public float? LongitudinalSlipStiffness { get; init; }
}
public sealed class DifferentialSetConfiguration { public DifferentialConfiguration Front { get; init; } = new(); public DifferentialConfiguration Center { get; init; } = new(); public DifferentialConfiguration Rear { get; init; } = new(); }
public sealed class DifferentialConfiguration
{
    public float PreloadNm { get; init; }
    public float AccelerationLockPercent { get; init; }
    public float DecelerationLockPercent { get; init; }
    public float ThrottleSensitivity { get; init; }
    public float BrakeSensitivity { get; init; }
    public float SteeringSensitivity { get; init; }
    public float AxleSpeedDifferenceSensitivity { get; init; }
    public float HandbrakeDisengageThreshold { get; init; }
    public float ViscousCouplingNmPerRadPerSec { get; init; }
    public ActiveDiffConfig ToSpec() => new(PreloadNm, AccelerationLockPercent, DecelerationLockPercent,
        ThrottleSensitivity, BrakeSensitivity, SteeringSensitivity, AxleSpeedDifferenceSensitivity);
}
public sealed class SurfaceSetConfiguration
{
    public SurfaceProfileConfiguration TarmacDry { get; init; } = new();
    public SurfaceProfileConfiguration TarmacWet { get; init; } = new();
    public SurfaceProfileConfiguration Gravel { get; init; } = new();
    public SurfaceProfileConfiguration? Dirt { get; init; }
    public SurfaceProfileConfiguration Mud { get; init; } = new();
    public SurfaceProfileConfiguration Snow { get; init; } = new();
    public SurfaceProfileConfiguration Ice { get; init; } = new();
}
/// <summary>
/// <c>physics.tires.compound</c>: what the rubber does, per axle (<c>front</c>, and <c>rear</c> which defaults to
/// the front one). Peak friction coefficients, slip response, drag and sliding behaviour; surfaces only scale it.
/// </summary>
public sealed class TireCompoundSetConfiguration
{
    public TireCompoundConfiguration Front { get; init; } = new();
    public TireCompoundConfiguration? Rear { get; init; }
}

/// <summary>Compound of one axle. Units and meaning follow <see cref="SurfacePhysicsProfile"/>; 0 = unset.</summary>
public sealed class TireCompoundConfiguration
{
    public float LongitudinalGrip { get; init; }
    public float LateralGrip { get; init; }
    public float PeakSlipAngleDegrees { get; init; }
    public float PeakSlipAngleLoadExponent { get; init; }
    public float LoadSensitivity { get; init; }
    public float LateralRelaxationLengthMeters { get; init; }
    public float LongitudinalSlipStiffness { get; init; }
    public float StaticGripMultiplier { get; init; }
    public float LateralSlidingGripFraction { get; init; }
    public float SlidingVelocityScaleMps { get; init; }
    public float RollingResistance { get; init; }
    public BrakeSlipCurve? BrakeSlip { get; init; }
    public TractionSlipCurve? TractionSlip { get; init; }
    public PneumaticTrailSpec? PneumaticTrail { get; init; }
    internal bool IsValid => LongitudinalGrip > 0f && LateralGrip > 0f && PeakSlipAngleDegrees > 0f &&
        float.IsFinite(LongitudinalGrip + LateralGrip + PeakSlipAngleDegrees + RollingResistance);
}

public sealed class SurfaceProfileConfiguration
{
    /// <summary>Absolute peak coefficients (legacy, without a compound). With a compound, use the multipliers.</summary>
    public float LongitudinalGrip { get; init; }
    public float LateralGrip { get; init; }
    /// <summary>Scale of the compound's longitudinal / lateral grip on this surface; setting either makes the
    /// surface inherit the compound (grip, slip response, drag) for every field it does not set itself.</summary>
    public float? LongitudinalGripMultiplier { get; init; }
    public float? LateralGripMultiplier { get; init; }
    /// <summary>Scale of the compound's rolling resistance on this surface (default 1).</summary>
    public float? RollingResistanceMultiplier { get; init; }
    public float DiggingStartSlipRatio { get; init; }
    public float DiggingPeakSlipRatio { get; init; }
    public float LateralPlowDrag { get; init; }
    public float WaterDepthMeters { get; init; }
    public float AquaplaningSpeedMps { get; init; }
    public float SurfaceRoughness { get; init; }
    public float RoughnessLoadAmplitude { get; init; }
    // The fields below override the compound when set (an explicit 0 included); unset = compound value, or 0 without one.
    public float? PeakSlipAngleDegrees { get; init; }
    public float? RollingResistance { get; init; }
    public float? LoadSensitivity { get; init; }
    public float? LateralRelaxationLengthMeters { get; init; }
    public BrakeSlipCurve? BrakeSlip { get; init; }
    public TractionSlipCurve? TractionSlip { get; init; }
    public PneumaticTrailSpec? PneumaticTrail { get; init; }
    public float? StaticGripMultiplier { get; init; }
    public float? LongitudinalSlipStiffness { get; init; }
    public float? LateralSlidingGripFraction { get; init; }
    public float? SlidingVelocityScaleMps { get; init; }
    public float? PeakSlipAngleLoadExponent { get; init; }

    internal bool UsesCompound => LongitudinalGrip <= 0f && LateralGrip <= 0f &&
        (LongitudinalGripMultiplier is not null || LateralGripMultiplier is not null);

    public SurfacePhysicsProfile ToSpec(TireCompoundConfiguration? compound = null)
    {
        TireCompoundConfiguration? source = UsesCompound ? compound : null;
        TireCompoundConfiguration c = source ?? new();
        bool inherit = source is not null;
        float longitudinal = inherit ? c.LongitudinalGrip * (LongitudinalGripMultiplier ?? 1f) : LongitudinalGrip;
        float lateral = inherit ? c.LateralGrip * (LateralGripMultiplier ?? 1f) : LateralGrip;
        float rolling = RollingResistance ?? (inherit ? c.RollingResistance * (RollingResistanceMultiplier ?? 1f) : 0f);
        return new(longitudinal, lateral,
            (PeakSlipAngleDegrees ?? c.PeakSlipAngleDegrees) * (MathF.PI / 180f), DiggingStartSlipRatio, DiggingPeakSlipRatio,
            rolling, LateralPlowDrag, WaterDepthMeters, AquaplaningSpeedMps,
            SurfaceRoughness, RoughnessLoadAmplitude)
        {
            LoadSensitivity = LoadSensitivity ?? c.LoadSensitivity,
            LateralRelaxationLengthMeters = LateralRelaxationLengthMeters ?? c.LateralRelaxationLengthMeters,
            BrakeSlip = BrakeSlip ?? c.BrakeSlip,
            TractionSlip = TractionSlip ?? c.TractionSlip,
            PneumaticTrail = PneumaticTrail ?? c.PneumaticTrail,
            StaticGripMultiplier = StaticGripMultiplier ?? c.StaticGripMultiplier,
            LongitudinalSlipStiffness = LongitudinalSlipStiffness ?? c.LongitudinalSlipStiffness,
            LateralSlidingGripFraction = LateralSlidingGripFraction ?? c.LateralSlidingGripFraction,
            SlidingVelocityScaleMps = SlidingVelocityScaleMps ?? c.SlidingVelocityScaleMps,
            PeakSlipAngleLoadExponent = PeakSlipAngleLoadExponent ?? c.PeakSlipAngleLoadExponent
        };
    }
}

public sealed class DriverAidsConfiguration
{
    public AbsSpecs? Abs { get; init; }
    public TractionControlSpecs? TractionControl { get; init; }
}
