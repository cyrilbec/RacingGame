using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Configuration;

/// <summary>Loads the supplied vehicle data and maps the fields supported by this physics contract.</summary>
public static class VehicleConfigLoader
{
    public static VehicleConfiguration Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        VehicleConfiguration config = Deserialize(stream, PhysicsJsonContext.Vehicle.VehicleConfiguration)
            ?? throw new InvalidDataException("Vehicle configuration is empty.");
        config.Validate();
        return config;
    }

    /// <summary>Parses and validates a standalone <c>dashboardLights</c> object, as found in vehicle.json.</summary>
    public static DashboardLightsConfiguration ParseDashboardLights(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        DashboardLightsConfiguration configuration = JsonSerializer.Deserialize(json, PhysicsJsonContext.Vehicle.DashboardLightsConfiguration)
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
        VehiclePackageDefinition package = Deserialize(stream, PhysicsJsonContext.Vehicle.VehiclePackageDefinition)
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
        return package.WithPhysicsModel();
    }

    private static T? Deserialize<T>(Stream stream, JsonTypeInfo<T> typeInfo)
    {
        try { return JsonSerializer.Deserialize(stream, typeInfo); }
        catch (JsonException ex) when (ex.Path is { } path &&
            (path.Contains(".surfaces.", StringComparison.OrdinalIgnoreCase)) &&
            (path.EndsWith(".gravel", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".dirt", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".mud", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".snow", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".ice", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("Les profils hors piste du véhicule ont été supprimés : utiliser surfaces.json.", ex);
        }
    }
}

public sealed partial class VehicleConfiguration
{
    // Retain model-specific tuning blocks until the corresponding solver stages consume them.
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; set; }
    public float WheelbaseMeters { get; init; }
    public float FrontTrackMeters { get; init; }
    public float RearTrackMeters { get; init; }
    /// <summary>Required mass breakdown (X forward from the axle midpoint, Y left, Z height above the ground).</summary>
    public List<MassComponentConfiguration>? MassComponents { get; init; }
    public List<ChassisCollisionSphereConfiguration>? ChassisCollisionSpheres { get; init; }
    public ChassisGroundProbesConfiguration? ChassisGroundProbes { get; init; }
    public float WheelRadiusMeters { get; init; }
    /// <summary>Front wheel radius (m, 0.1 to 1.5) when it differs from <see cref="WheelRadiusMeters"/>, the rear radius; null = same radius on both axles. Internal: the reflection fingerprint of the manifests (JsonContextScenarios) lists public members only and must not move.</summary>
    [JsonInclude] internal float? FrontWheelRadiusMeters { get; init; }
    public float SteeringRatio { get; init; }
    public float MaximumRoadWheelAngleRadians { get; set; } = 0.52f;
    public SteeringSpecs? Steering { get; init; }
    public float SteeringRateRadPerSecond { get; set; } = 2.5f;
    /// <summary>Lateral acceleration assumed by the digital-steering tarmac assist when limiting the road-wheel angle.</summary>
    public float AssistLateralAccelerationMps2 { get; set; } = 8f;
    public float? AerodynamicDragKgPerMeter { get; init; }
    public AerodynamicsSpec? Aerodynamics { get; init; }
    public float? FrontBrakeTorqueNm { get; init; }
    public float? RearBrakeTorqueNm { get; init; }
    /// <summary>Plan 112 <c>physics.brakes</c> block (thermal model of the discs); internal, outside the public fingerprint.</summary>
    [JsonInclude] internal BrakesConfiguration? Brakes { get; init; }
    /// <summary>Tank capacity from <c>physics.fuel.capacityKg</c>; 0 without a fuel block.</summary>
    public float FuelCapacityKg => Fuel?.CapacityKg ?? 0f;
    public PitLimiterSpecs? PitLimiter { get; init; }
    public DamageSpecs? Damage { get; init; }
    public FuelSpecs? Fuel { get; init; }
    public EngineThermalSpecs? EngineThermal { get; init; }
    public UpshiftSpecs? Upshift { get; init; }
    /// <summary>Optional electronic aids fitted to the car.</summary>
    public DriverAidsConfiguration? DriverAids { get; init; }
    /// <summary>Settings adjustable from the cockpit; absent means the aids and maps are fixed.</summary>
    public CockpitSpecs? Cockpit { get; init; }
    public Drivetrain Drivetrain { get; init; }

    public EngineConfiguration Engine { get; set; } = new();
    public GearboxConfiguration Gearbox { get; set; } = new();
    public SuspensionConfiguration Suspension { get; set; } = new();
    public TireConfiguration Tires { get; set; } = new();
    public DifferentialSetConfiguration Differentials { get; set; } = new();
    private SurfaceSetConfiguration? _surfaces;
    private static readonly SurfaceSetConfiguration NoSurfaces = new();
    /// <summary>Asphalt multipliers of the single-compound layout; replaced by <c>tires.compounds[].surfaces</c> with a <c>compounds</c> block.</summary>
    public SurfaceSetConfiguration Surfaces { get => _surfaces ?? NoSurfaces; set => _surfaces = value; }
    internal bool HasSurfaces => _surfaces is not null;

    /// <summary>Reserved mass component name of the driver (exactly one).</summary>
    public const string DriverComponentName = "driver";
    /// <summary>Reserved mass component name of the fuel load (at most one).</summary>
    public const string FuelComponentName = "fuel";
    public const float MinimumDriverMassKg = 40f;
    public const float MaximumDriverMassKg = 150f;

    /// <summary>Driver mass of the manifest's <c>driver</c> component, in kilograms.</summary>
    [JsonIgnore]
    public float DefaultDriverMassKg => MassComponents?.FirstOrDefault(IsDriver)?.MassKg ?? 0f;

    /// <summary>Compounds the car can be fitted with (a single <c>slick</c> without a <c>compounds</c> block).</summary>
    [JsonIgnore]
    public IReadOnlyList<TireCompoundOption> TireCompoundOptions => Tires.Compounds?.List is { Count: > 0 } list
        ? [.. list.Select(variant => new TireCompoundOption(variant.Name ?? "", variant.Label ?? variant.Name ?? ""))]
        : [new TireCompoundOption(LegacyCompoundName, "Slicks")];

    /// <summary>Name of the compound used when none is requested.</summary>
    [JsonIgnore]
    public string DefaultTireCompound => Tires.Compounds?.List is { Count: > 0 } list ? Tires.Compounds.Default ?? list[0].Name ?? "" : LegacyCompoundName;

    /// <summary>Squeal character of a compound (null = the default one); the defaults when the compound declares none. An unknown name throws.</summary>
    public TireSquealSpecs TireSqueal(string? tireCompound = null) => Tires.Compounds?.Squeal(ResolveCompound(tireCompound).Name) ?? TireSquealSpecs.Default;

    internal const string LegacyCompoundName = "slick";

    /// <param name="fuelLoadKg">Fuel load at the start (kg); null keeps the default load.</param>
    /// <param name="driverMassKg">Driver mass (kg, 40 to 150); null keeps the manifest's driver.</param>
    /// <param name="tireCompound">Compound name; null keeps the default one. An unknown name throws.</param>
    public VehicleSpecs ToVehicleSpecs(float? fuelLoadKg = null, float? driverMassKg = null, string? tireCompound = null)
    {
        ResolvedCompound compound = ResolveCompound(tireCompound);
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
            VehicleSpecs plain = ToVehicleSpecs(mass, 0.5f + center.X / WheelbaseMeters, center.Y, center.Z, inertia, offDiagonal, compound);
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
            properties.CenterMeters.Y, properties.CenterMeters.Z, properties.InertiaKgM2, properties.InertiaOffDiagonalKgM2, compound);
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
        Vector3 inertia, Vector3 offDiagonal, ResolvedCompound compound) => new()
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
        FrontWheelRadiusMeters = FrontWheelRadiusMeters ?? 0f,
        TireWidthMeters = Tires.WidthMeters,
        FrontTireModel = compound.FrontModel,
        RearTireModel = compound.RearModel,
        TireCompoundName = compound.Name, PhysicsModel = PhysicsModel,
        EvacuationMeters = compound.EvacuationMeters,
        TreadDepthMeters = compound.TreadDepthMeters,
        SteeringRatio = SteeringRatio,
        MaximumRoadWheelAngleRadians = MaximumRoadWheelAngleRadians,
        Steering = Steering,
        AerodynamicDragKgPerMeter = AerodynamicDragKgPerMeter,
        Aerodynamics = Aerodynamics,
        FrontBrakeTorqueNm = FrontBrakeTorqueNm,
        RearBrakeTorqueNm = RearBrakeTorqueNm,
        FuelCapacityKg = FuelCapacityKg,
        PitLimiter = PitLimiter,
        Damage = Damage,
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
        EngineFriction = Engine.Friction is { } friction ? FrictionSpec(friction) : null,
        Wastegate = WastegateSpec(),
        PushToPass = Engine.PushToPass is { } pushToPass ? PushToPassSpec(pushToPass) : null,
        Hybrid = Engine.Hybrid is { } hybrid ? HybridSpec(hybrid) : null,
        BrakeThermal = Brakes is { } brakes ? BrakeThermalSpec(RequiredBlock(brakes.Thermal, "physics.brakes.thermal")) : null,
        FrontDifferential = Differentials.Front.ToSpec(),
        CenterDifferential = Differentials.Center.ToSpec(),
        RearDifferential = Differentials.Rear.ToSpec(),
        CenterDiffHandbrakeThreshold = Differentials.Center.HandbrakeDisengageThreshold,
        CenterViscousCouplingNmPerRadPerSec = Differentials.Center.ViscousCouplingNmPerRadPerSec,
        TarmacDryProfile = compound.Surfaces.TarmacDry.ToSpec(compound.Rubber?.Front),
        TarmacWetProfile = compound.Surfaces.TarmacWet.ToSpec(compound.Rubber?.Front),
        RearSurfaces = RearAxleSurfaces(compound)
    };

    // Blocs du plan 112 : lus et validés ici (refus par InvalidDataException), jamais consommés par le solveur à ce stade.

    /// <summary><c>engine.displacementLiters</c>, read from the unknown-key bag where the engine keeps it; 0 when absent.</summary>
    private float EngineDisplacementLiters =>
        Engine.AdditionalSpecs is { } extra && extra.TryGetValue("displacementLiters", out JsonElement value) &&
        value.ValueKind == JsonValueKind.Number ? (float)value.GetDouble() : 0f;

    private static T RequiredBlock<T>(T? value, string path) where T : class =>
        value ?? throw new InvalidDataException($"{path} is required.");

    private static float Required(float? value, string path) =>
        value ?? throw new InvalidDataException($"{path} is required.");

    private EngineFrictionSpecs FrictionSpec(EngineFrictionConfiguration friction)
    {
        float displacement = EngineDisplacementLiters;
        if (!(displacement > 0f))
            throw new InvalidDataException("physics.engine.friction requires physics.engine.displacementLiters above 0.");
        return new EngineFrictionSpecs(
            Required(friction.FmepConstantBar, "physics.engine.friction.fmepConstantBar"),
            Required(friction.FmepPerPistonSpeedBar, "physics.engine.friction.fmepPerPistonSpeedBar"),
            Required(friction.FmepPerPistonSpeedSquaredBar, "physics.engine.friction.fmepPerPistonSpeedSquaredBar"),
            Required(friction.PmepClosedThrottleBar, "physics.engine.friction.pmepClosedThrottleBar"),
            Required(friction.StrokeMm, "physics.engine.friction.strokeMm"),
            displacement);
    }

    private TurboWastegateSpecs? WastegateSpec()
    {
        TurboEngineSpecs turbo = Engine.Turbo;
        if (turbo.WastegateAbsoluteBar == 0f)
        {
            if (turbo.AvailableBoostCurve is not null)
                throw new InvalidDataException("physics.engine.turbo.availableBoostCurve requires physics.engine.turbo.wastegateAbsoluteBar.");
            return null;
        }
        if (!(turbo.WastegateAbsoluteBar is > 1f and <= 6f))
            throw new InvalidDataException("physics.engine.turbo.wastegateAbsoluteBar must be above 1 and at most 6 (bar absolute).");
        if (!TurboWastegateSpecs.IsValidCurve(turbo.AvailableBoostCurve))
            throw new InvalidDataException("physics.engine.turbo.availableBoostCurve is required with a wastegate: [rpm, bar] pairs, " +
                "rpm strictly increasing, bar between 1 and 6.");
        BoostCurvePoint[] curve = turbo.AvailableBoostCurve!.Select(point => new BoostCurvePoint(point[0], point[1])).ToArray();
        return new TurboWastegateSpecs(turbo.WastegateAbsoluteBar, curve);
    }

    private static PushToPassSpecs PushToPassSpec(PushToPassConfiguration pushToPass) => new(
        Required(pushToPass.BoostIncreaseBar, "physics.engine.pushToPass.boostIncreaseBar"),
        Required(pushToPass.TotalSeconds, "physics.engine.pushToPass.totalSeconds"),
        Required(pushToPass.MaximumActivationSeconds, "physics.engine.pushToPass.maximumActivationSeconds"),
        Required(pushToPass.CooldownSeconds, "physics.engine.pushToPass.cooldownSeconds"));

    private static HybridSpecs HybridSpec(HybridConfiguration hybrid) => new(
        Required(hybrid.MotorMaxTorqueNm, "physics.engine.hybrid.motorMaxTorqueNm"),
        Required(hybrid.MotorMaxPowerKw, "physics.engine.hybrid.motorMaxPowerKw"),
        Required(hybrid.RegenMaxPowerKw, "physics.engine.hybrid.regenMaxPowerKw"),
        Required(hybrid.StorageCapacityKj, "physics.engine.hybrid.storageCapacityKj"),
        hybrid.InitialChargeFraction ?? 1f,
        Required(hybrid.DeployEfficiency, "physics.engine.hybrid.deployEfficiency"),
        Required(hybrid.RegenEfficiency, "physics.engine.hybrid.regenEfficiency"),
        hybrid.BrakeRegenFraction ?? 0f,
        hybrid.RestartEnabled ?? false);

    private static BrakeThermalSpecs BrakeThermalSpec(BrakeThermalConfiguration thermal) => new(
        BrakeDiscSpec(RequiredBlock(thermal.Front, "physics.brakes.thermal.front"), "physics.brakes.thermal.front"),
        BrakeDiscSpec(RequiredBlock(thermal.Rear, "physics.brakes.thermal.rear"), "physics.brakes.thermal.rear"));

    private static BrakeDiscThermalSpecs BrakeDiscSpec(BrakeDiscThermalConfiguration disc, string path)
    {
        List<float[]>? curve = disc.FrictionCurve;
        if (curve is not { Count: > 0 } || curve.Any(point => point is not { Length: 2 }))
            throw new InvalidDataException($"{path}.frictionCurve requires one or more [°C, coefficient] pairs.");
        return new BrakeDiscThermalSpecs(
            Required(disc.DiscMassKg, path + ".discMassKg"),
            Required(disc.DiscSpecificHeatJPerKgK, path + ".discSpecificHeatJPerKgK"),
            Required(disc.CoolingAreaM2, path + ".coolingAreaM2"),
            Required(disc.ConvectionBaseWPerM2K, path + ".convectionBaseWPerM2K"),
            Required(disc.ConvectionSpeedCoefficient, path + ".convectionSpeedCoefficient"),
            Required(disc.Emissivity, path + ".emissivity"),
            Required(disc.HeatToDiscFraction, path + ".heatToDiscFraction"),
            curve.Select(point => new BrakeFrictionPoint(point[0], point[1])).ToArray(),
            Required(disc.NominalFriction, path + ".nominalFriction"),
            disc.MaxTemperatureC ?? 1200f);
    }

    /// <summary>Rear-axle profiles when the rear compound is set; null when it is absent (the rear then shares the front profiles).</summary>
    private static AxleSurfaceProfiles? RearAxleSurfaces(ResolvedCompound compound)
    {
        if (compound.Rubber?.Rear is not { } rear) return null;
        return new AxleSurfaceProfiles(compound.Surfaces.TarmacDry.ToSpec(rear), compound.Surfaces.TarmacWet.ToSpec(rear));
    }

    /// <summary>What a compound name resolves to: rubber, surface multipliers, tire models and tread.</summary>
    private readonly record struct ResolvedCompound(string Name, TireCompoundSetConfiguration? Rubber, SurfaceSetConfiguration Surfaces,
        TireModelSettings? FrontModel, TireModelSettings? RearModel, float EvacuationMeters, float TreadDepthMeters);

    private ResolvedCompound ResolveCompound(string? name)
    {
        if (Tires.Compounds is not { List: { Count: > 0 } list } catalog)
        {
            if (name is not null && !string.Equals(name, LegacyCompoundName, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Unknown tire compound '{name}': this vehicle has the single compound '{LegacyCompoundName}'.", nameof(name));
            return new(LegacyCompoundName, Tires.Compound, Surfaces, Tires.FrontModel, Tires.RearModel, 0f, 0f);
        }
        string wanted = name ?? catalog.Default ?? list[0].Name ?? "";
        TireCompoundVariantConfiguration variant = list.FirstOrDefault(entry =>
                string.Equals(entry.Name, wanted, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown tire compound '{wanted}'; available: {string.Join(", ", list.Select(entry => entry.Name))}.", nameof(name));
        return new(variant.Name!, variant.Compound, variant.Surfaces ?? new(),
            OverlayModel(Tires.FrontModel, variant.ModelOverrides, "frontModel"),
            OverlayModel(Tires.RearModel, variant.ModelOverrides, "rearModel"),
            variant.EvacuationMm * 0.001f, variant.TreadDepthMm * 0.001f);
    }

    /// <summary>The tire model with the cited fields replaced; every other field keeps its value.</summary>
    private static TireModelSettings? OverlayModel(TireModelSettings? model, Dictionary<string, JsonElement>? overrides, string block)
    {
        if (overrides is not { Count: > 0 }) return model;
        if (model is not { } baseModel)
            throw new InvalidDataException($"physics.tires.compounds modelOverrides require physics.tires.{block}.");
        JsonObject node = JsonSerializer.SerializeToNode(baseModel, PhysicsJsonContext.Vehicle.TireModelSettings)!.AsObject();
        node.Remove(nameof(TireModelSettings.IsValid));
        foreach ((string key, JsonElement value) in overrides)
        {
            string? field = node.Select(pair => pair.Key).FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
            if (field is null)
                throw new InvalidDataException($"physics.tires.compounds modelOverrides.{key} is not a tire model field.");
            node[field] = JsonNode.Parse(value.GetRawText());
        }
        return node.Deserialize(PhysicsJsonContext.Vehicle.TireModelSettings);
    }

    /// <summary>Bloc <c>rampLsd</c> : refusé au centre, exclusif des champs du modèle précédent, bornes de <see cref="RampLimitedSlipSpecs"/>.</summary>
    private void ValidateRampLsd()
    {
        if (Differentials.Center.RampLsd is not null)
            throw new InvalidDataException("physics.differentials.center.rampLsd is not allowed: the centre differential has no ramp model.");
        foreach ((string axle, DifferentialConfiguration diff) in new[] { ("front", Differentials.Front), ("rear", Differentials.Rear) })
        {
            if (diff.RampLsd is not { } ramp) continue;
            if (diff.PreloadNm != 0f || diff.AccelerationLockPercent != 0f || diff.DecelerationLockPercent != 0f ||
                diff.AxleSpeedDifferenceSensitivity != 0f)
                throw new InvalidDataException($"physics.differentials.{axle}.rampLsd excludes preloadNm, accelerationLockPercent, " +
                    "decelerationLockPercent and axleSpeedDifferenceSensitivity on the same axle.");
            RequireRampRange(ramp.PreloadNm, RampLimitedSlipSpecs.MinPreloadNm, float.MaxValue, "preloadNm", axle);
            RequireRampRange(ramp.PowerRampDeg, RampLimitedSlipSpecs.MinRampDeg, RampLimitedSlipSpecs.MaxRampDeg, "powerRampDeg", axle);
            RequireRampRange(ramp.CoastRampDeg, RampLimitedSlipSpecs.MinRampDeg, RampLimitedSlipSpecs.MaxRampDeg, "coastRampDeg", axle);
            RequireRampRange(ramp.FrictionFaces, RampLimitedSlipSpecs.MinFrictionFaces, RampLimitedSlipSpecs.MaxFrictionFaces, "frictionFaces", axle);
            RequireRampRange(ramp.FrictionCoefficient, RampLimitedSlipSpecs.MinFrictionCoefficient, RampLimitedSlipSpecs.MaxFrictionCoefficient,
                "frictionCoefficient", axle);
            RequireRampRange(ramp.FrictionRadiusMeters, RampLimitedSlipSpecs.MinRadiusMeters, RampLimitedSlipSpecs.MaxRadiusMeters,
                "frictionRadiusMeters", axle);
            RequireRampRange(ramp.RampRadiusMeters, RampLimitedSlipSpecs.MinRadiusMeters, RampLimitedSlipSpecs.MaxRadiusMeters,
                "rampRadiusMeters", axle);
        }
    }

    private static void RequireRampRange(float value, float min, float max, string field, string axle)
    {
        if (!(value >= min && value <= max))
            throw new InvalidDataException($"physics.differentials.{axle}.rampLsd.{field} must be between {min} and {max}.");
    }

    private static void RequireRampRange(int value, int min, int max, string field, string axle)
    {
        if (value < min || value > max)
            throw new InvalidDataException($"physics.differentials.{axle}.rampLsd.{field} must be between {min} and {max}.");
    }

    private void ValidateCompounds()
    {
        if (Tires.Compounds is not { } catalog) return;
        if (Tires.Compound is not null || HasSurfaces)
            throw new InvalidDataException("physics.tires.compounds replaces physics.tires.compound and physics.surfaces: move both into each compound entry.");
        if (catalog.List is not { Count: > 0 } list)
            throw new InvalidDataException("physics.tires.compounds.list requires at least one compound.");
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (TireCompoundVariantConfiguration variant in list)
        {
            if (variant is null || string.IsNullOrWhiteSpace(variant.Name) || !names.Add(variant.Name))
                throw new InvalidDataException("physics.tires.compounds.list entries require a unique name.");
            if (variant.Compound is not { } rubber || !rubber.Front.IsValid || rubber.Rear is { IsValid: false } ||
                variant.Surfaces is not { TarmacDry: not null, TarmacWet: not null })
                throw new InvalidDataException($"physics.tires.compounds '{variant.Name}' requires a valid compound (positive longitudinalGrip, lateralGrip, peakSlipAngleDegrees) and surfaces.tarmacDry/tarmacWet.");
            if (!(variant.TreadDepthMm >= 0f && variant.EvacuationMm >= 0f && variant.EvacuationMm <= variant.TreadDepthMm &&
                  float.IsFinite(variant.TreadDepthMm)))
                throw new InvalidDataException($"physics.tires.compounds '{variant.Name}': evacuationMm must lie between 0 and treadDepthMm.");
            variant.Squeal?.Validate(variant.Name);
        }
        if (catalog.Default is { } preferred && !names.Contains(preferred))
            throw new InvalidDataException($"physics.tires.compounds.default '{preferred}' is not in the list.");
    }

    /// <summary>
    /// Validates each compound as a whole vehicle. It runs after every specific check: <see cref="VehicleSpecs.IsValid"/> covers the
    /// whole vehicle, so an invalid unrelated block (driver aids, cockpit...) would otherwise be reported as a tire model error.
    /// </summary>
    private void ValidateCompoundModels()
    {
        if (Tires.Compounds?.List is not { } list) return;
        foreach (TireCompoundVariantConfiguration variant in list)
            if (!ToVehicleSpecs(tireCompound: variant.Name).IsValid)
                throw new InvalidDataException($"physics.tires.compounds '{variant.Name}' has invalid tire model, profile or tread settings.");
    }

    /// <summary>Solves the tables of the <c>kinematics</c> blocks: a geometry the linkage cannot follow is a load error.</summary>
    private void ValidateSuspensionKinematics()
    {
        if (Suspension.Front?.Kinematics is null && Suspension.Rear?.Kinematics is null) return;
        VehicleSpecs specs = ToVehicleSpecs();
        try
        {
            _ = Suspension.Front?.Kinematics is null ? null : AxleKinematics.Create(in specs, true);
            _ = Suspension.Rear?.Kinematics is null ? null : AxleKinematics.Create(in specs, false);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            throw new InvalidDataException($"physics.suspension.*.kinematics: {error.Message}", error);
        }
    }

    public void Validate()
    {
        if (Engine?.TorqueCurve is null || Engine.TorqueCurve.Any(point => point is null) || Gearbox?.ForwardRatios is null ||
            Suspension is null || Tires is null || Differentials is not { Front: not null, Center: not null, Rear: not null } ||
            Surfaces is not { TarmacDry: not null, TarmacWet: not null })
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
        if (FrontWheelRadiusMeters is { } frontRadius && !(frontRadius is >= 0.1f and <= 1.5f))
            throw new InvalidDataException("physics.frontWheelRadiusMeters must be between 0.1 and 1.5 m.");
        if (Aerodynamics is { IsValid: false })
            throw new InvalidDataException("Invalid physics.aerodynamics body, element, map, cooling or actuator settings.");
        foreach ((string name, float? value) in new (string, float?)[] { ("wheelInertiaKgM2", Tires.WheelInertiaKgM2),
                     ("staticStiffness", Tires.StaticStiffness), ("staticVelocityDamping", Tires.StaticVelocityDamping),
                     ("longitudinalSlipStiffness", Tires.LongitudinalSlipStiffness) })
            if (value is { } number && !(number > 0f && float.IsFinite(number)))
                throw new InvalidDataException($"physics.tires.{name} must be positive and finite.");
        if (Tires.Compound is { } compound && (!compound.Front.IsValid || compound.Rear is { IsValid: false }))
            throw new InvalidDataException("physics.tires.compound requires positive longitudinalGrip, lateralGrip and peakSlipAngleDegrees for each axle.");
        ValidateCompounds();
        ValidateRampLsd();
        if (DriverAids?.Abs?.Cycle is { IsValid: false })
            throw new InvalidDataException("Invalid driverAids.abs.cycle: holdSeconds 0..0.1, reapplyStepFraction 0.01..1, reapplyStepSeconds 0.002..0.1, recoverySlipFraction 0.1..1, minimumPressure 0..0.9.");
        if (!ToVehicleSpecs().IsValid)
            throw new InvalidDataException("Vehicle configuration has invalid dimensions, mass properties or solver settings.");
        ValidateSuspensionKinematics();
        ValidateCompoundModels();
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

/// <summary>A compound a car can be fitted with: its name (stored in the replay) and the label shown in the menu.</summary>
public readonly record struct TireCompoundOption(string Name, string Label);
