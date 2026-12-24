using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Brakes;
using RacingGame.Physics.Components.Drivetrain;

namespace RacingGame.Physics.Configuration;

// Conversion du manifeste en VehicleSpecs : gomme choisie, masses et blocs moteur et freins.
public sealed partial class VehicleConfiguration
{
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
        EngineCylinders = Engine.Cylinders is { } cylinders ? cylinders with { DisplacementLiters = EngineDisplacementLiters } : null,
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
        Driveshafts = Gearbox.Driveshafts,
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
        BrakeThermal = Brakes?.Thermal is { } brakeThermal ? BrakeThermalSpec(brakeThermal) : null,
        ChassisTorsion = Chassis?.Torsion,
        HandbrakeTorqueNm = Brakes?.HandbrakeTorqueNm,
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
            OverlayModel(OverlayModel(Tires.FrontModel, variant.ModelOverrides, "frontModel"), variant.FrontModelOverrides, "frontModel"),
            OverlayModel(OverlayModel(Tires.RearModel, variant.ModelOverrides, "rearModel"), variant.RearModelOverrides, "rearModel"),
            variant.EvacuationMm * 0.001f, variant.TreadDepthMm * 0.001f);
    }

    /// <summary>The tire model with the cited fields replaced; every other field keeps its value, those of <c>thermal</c> included.</summary>
    private static TireModelSettings? OverlayModel(TireModelSettings? model, Dictionary<string, JsonElement>? overrides, string block)
    {
        if (overrides is not { Count: > 0 }) return model;
        if (model is not { } baseModel)
            throw new InvalidDataException($"physics.tires.compounds modelOverrides require physics.tires.{block}.");
        JsonObject node = JsonSerializer.SerializeToNode(baseModel, PhysicsJsonContext.Vehicle.TireModelSettings)!.AsObject();
        node.Remove(nameof(TireModelSettings.IsValid));
        Overlay(node, overrides.Select(pair => (pair.Key, pair.Value)), "");
        return node.Deserialize(PhysicsJsonContext.Vehicle.TireModelSettings);
    }

    private static void Overlay(JsonObject node, IEnumerable<(string Key, JsonElement Value)> overrides, string path)
    {
        foreach ((string key, JsonElement value) in overrides)
        {
            string? field = node.Select(pair => pair.Key).FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
            if (field is null)
                throw new InvalidDataException($"physics.tires.compounds modelOverrides.{path}{key} is not a tire model field.");
            if (path.Length == 0 && field.Equals(nameof(TireModelSettings.Thermal), StringComparison.OrdinalIgnoreCase) && node[field] is JsonObject thermal && value.ValueKind == JsonValueKind.Object)
                Overlay(thermal, value.EnumerateObject().Select(pair => (pair.Name, pair.Value)), key + ".");
            else node[field] = JsonNode.Parse(value.GetRawText());
        }
    }
}
