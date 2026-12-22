using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Configuration;

// Validation du manifeste.
public sealed partial class VehicleConfiguration
{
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

    /// <summary>Third spring (<c>heaveSpring</c>): positive rate, damping and gap in range, on an axle with <c>kinematics</c> only (the
    /// sliding wheel does not carry it).</summary>
    private void ValidateHeaveSprings()
    {
        foreach ((string name, AxleSuspensionConfiguration? axle) in new (string, AxleSuspensionConfiguration?)[] { ("front", Suspension.Front), ("rear", Suspension.Rear) })
        {
            if (axle?.HeaveSpring is not { } heave) continue;
            if (axle.Kinematics is null)
                throw new InvalidDataException($"physics.suspension.{name}.heaveSpring requires physics.suspension.{name}.kinematics: the third spring is only carried by an axle with tables (the sliding wheel does not support it).");
            if (!heave.IsValid)
                throw new InvalidDataException($"physics.suspension.{name}.heaveSpring requires rateNPerMeter > 0, dampingNsPerMeter >= 0 and gapMeters between 0 and 0.5 m (all finite).");
        }
    }

    /// <summary>Torsion of the chassis (<c>chassis.torsion</c>): stiffness, damping and inertia share in range.</summary>
    private void ValidateChassisTorsion()
    {
        if (Chassis?.Torsion is { IsValid: false })
            throw new InvalidDataException("physics.chassis.torsion requires stiffnessNmPerDegree in [1000, 1000000], dampingNmsPerDegree in [0, 20000] and frontInertiaShare 0 or in [0.05, 0.95] (all finite).");
    }

    /// <summary>Dry friction of the dampers (<c>damperFriction</c>): force and pre-sliding displacement in range.</summary>
    private void ValidateDamperFriction()
    {
        foreach ((string name, AxleSuspensionConfiguration? axle) in new (string, AxleSuspensionConfiguration?)[] { ("front", Suspension.Front), ("rear", Suspension.Rear) })
            if (axle?.DamperFriction is { } friction && !friction.IsValid)
                throw new InvalidDataException($"physics.suspension.{name}.damperFriction requires forceN in ]0, 5000] N and preSlidingMeters between 0.00001 and 0.01 m (all finite).");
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
        if (ChassisCollisionSpheres is not { Count: > 0 and <= 16 })
            throw new InvalidDataException("physics.chassisCollisionSpheres is required (1 to 16 spheres).");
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
        ValidateHeaveSprings();
        ValidateDamperFriction();
        ValidateChassisTorsion();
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
