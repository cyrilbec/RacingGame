using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics.Components.Brakes;
using RacingGame.Physics.Components.Drivetrain;

namespace RacingGame.Physics.Contracts;

/// <summary>Immutable-by-convention vehicle parameters, all expressed in SI units.</summary>
public struct VehicleSpecs
{
    internal const float Gravity = 9.80665f;
    private float? _frontWeightDistribution;
    private float? _frontWheelRadiusMeters;

    /// <summary>Total mass (kg): empty vehicle, driver, fuel and ballast.</summary>
    public float MassKg;
    /// <summary>Driver mass at the start (kg), included in <see cref="MassKg"/>; constant while driving.</summary>
    public float DriverMassKg;
    /// <summary>Diagonal inertia tensor (kg·m²), chassis-local coordinates.</summary>
    public Vector3 InertiaTensorKgM2;
    /// <summary>Off-diagonal entries of the chassis inertia tensor [XY, XZ, YZ], in kg·m².</summary>
    public Vector3 InertiaOffDiagonalKgM2;
    public float WheelbaseMeters;
    /// <summary>Fraction of the static weight supported by the front axle on level ground.</summary>
    public float FrontWeightDistribution
    {
        readonly get => _frontWeightDistribution ?? 0.5f;
        set => _frontWeightDistribution = value;
    }
    public readonly float FrontAxleOffsetMeters => WheelbaseMeters * (1f - FrontWeightDistribution);
    public readonly float RearAxleOffsetMeters => -WheelbaseMeters * FrontWeightDistribution;
    public float FrontTrackMeters;
    public float RearTrackMeters;
    public float CenterOfMassHeightMeters;
    public float CenterOfMassLateralOffsetMeters;
    public readonly Vector3 CenterOfMassFromAxleMidpointMeters =>
        new(WheelbaseMeters * (FrontWeightDistribution - 0.5f), CenterOfMassLateralOffsetMeters, CenterOfMassHeightMeters);
    public ChassisCollisionSphere[]? ChassisCollisionSpheres;
    /// <summary>Bodywork points that replace the sphere terrain contacts when present.</summary>
    public ChassisGroundProbes? ChassisGroundProbes;
    /// <summary>Rear wheel radius (m), the reference of the drive axle (gearbox, speed, driver models).</summary>
    public float WheelRadiusMeters;
    /// <summary>Front wheel radius (m); 0 or unset = <see cref="WheelRadiusMeters"/>. Follows the rear radius while it is not set.</summary>
    public float FrontWheelRadiusMeters
    {
        readonly get => _frontWheelRadiusMeters ?? WheelRadiusMeters;
        set => _frontWheelRadiusMeters = value == 0f ? null : value;
    }
    /// <summary>Wheel radius of an axle (m): per-wheel contact, height and geometry sites use it, the drive-axle sites use <see cref="WheelRadiusMeters"/>.</summary>
    public readonly float WheelRadius(bool front) => front ? FrontWheelRadiusMeters : WheelRadiusMeters;

    /// <summary>Radius (m) turning the driven wheel angular speed into road speed: the driven axle's, or on all-wheel drive the harmonic mean
    /// of both (the driven speed is the average of the axle angular speeds).</summary>
    internal readonly float DrivenWheelRadiusMeters => Drivetrain switch
    {
        Drivetrain.Fwd => FrontWheelRadiusMeters,
        Drivetrain.Rwd => WheelRadiusMeters,
        _ => FrontWheelRadiusMeters == WheelRadiusMeters ? WheelRadiusMeters
            : 2f / (1f / FrontWheelRadiusMeters + 1f / WheelRadiusMeters)
    };
    /// <summary>Full tire section width. A missing width scales with the wheel radius.</summary>
    public float? TireWidthMeters;
    public TireModelSettings? FrontTireModel;
    public TireModelSettings? RearTireModel;
    /// <summary>Name of the tire compound these specs were resolved for (<c>slick</c> without a <c>compounds</c> block).</summary>
    public string? TireCompoundName;
    /// <summary>Mode de calcul « nouveau » (bloc <c>physicsModel</c>, plan 108) ; null = mode historique, mêmes opérations et mêmes bits.</summary>
    public PhysicsModelSpecs? PhysicsModel;
    /// <summary>Water depth the tread grooves clear at full tread (m); 0 for a slick. Used by the aquaplaning lift.</summary>
    public float EvacuationMeters;
    /// <summary>Tread depth of the new tire (m); 0 for a slick.</summary>
    public float TreadDepthMeters;
    internal readonly float TireHalfWidthMeters => TireWidthMeters is { } width ? width * 0.5f : WheelRadiusMeters * 0.32f;
    public float SteeringRatio;
    /// <summary>Maximum central road-wheel steering angle in radians.</summary>
    public float MaximumRoadWheelAngleRadians;
    public readonly float EffectiveMaximumRoadWheelAngleRadians => MaximumRoadWheelAngleRadians > 0f
        ? MaximumRoadWheelAngleRadians : 0.52f;
    public float? AerodynamicDragKgPerMeter;
    public AerodynamicsSpec? Aerodynamics;
    public float? FrontBrakeTorqueNm;
    public float? RearBrakeTorqueNm;
    /// <summary>Front brake torque per wheel used when <see cref="FrontBrakeTorqueNm"/> is absent (N·m).</summary>
    public const float DefaultFrontBrakeTorqueNm = 760f;

    /// <summary>Handbrake torque on each rear wheel (N·m); null = <see cref="DefaultHandbrakeTorqueNm"/>.</summary>
    public float? HandbrakeTorqueNm;

    /// <summary>Handbrake torque used when <see cref="HandbrakeTorqueNm"/> is absent (N·m).</summary>
    public const float DefaultHandbrakeTorqueNm = 2400f;

    public readonly float EffectiveHandbrakeTorqueNm => HandbrakeTorqueNm ?? DefaultHandbrakeTorqueNm;
    /// <summary>Rear brake torque per wheel used when <see cref="RearBrakeTorqueNm"/> is absent (N·m).</summary>
    public const float DefaultRearBrakeTorqueNm = 560f;
    public readonly float EffectiveFrontBrakeTorqueNm => FrontBrakeTorqueNm ?? DefaultFrontBrakeTorqueNm;
    public readonly float EffectiveRearBrakeTorqueNm => RearBrakeTorqueNm ?? DefaultRearBrakeTorqueNm;
    /// <summary>Front share of the total brake torque at a zero brake-bias offset.</summary>
    public readonly float DefaultFrontBrakeSharePercent => EffectiveFrontBrakeTorqueNm / (EffectiveFrontBrakeTorqueNm + EffectiveRearBrakeTorqueNm) * 100f;
    public float FuelCapacityKg;
    /// <summary>Optional pit-lane speed limiter; absent means the action does nothing.</summary>
    public PitLimiterSpecs? PitLimiter;
    /// <summary>Optional damage section; null means the vehicle takes no damage whatever the mode.</summary>
    public DamageSpecs? Damage;
    /// <summary>Optional fuel burn; absent means the fuel signals are unavailable.</summary>
    public FuelSpecs? Fuel;
    /// <summary>Fuel load at the start, in kg; 0 without a <c>fuel</c> section. Never changes after the specs are installed.</summary>
    public float FuelLoadKg;
    /// <summary>Dry mass properties and tank, used to follow the fuel level; null without a <c>fuel</c> section.</summary>
    public FuelTankSpecs? FuelTank;
    /// <summary>Optional engine water and oil temperatures; absent means those signals are unavailable.</summary>
    public EngineThermalSpecs? EngineThermal;
    /// <summary>Optional upshift-point tuning; absent means the computed point without margin.</summary>
    public UpshiftSpecs? Upshift;
    public AbsSpecs? Abs;
    public TractionControlSpecs? TractionControl;
    /// <summary>Optional settings the driver changes in the cockpit (ABS and TC levels, brake bias, engine maps).</summary>
    public CockpitSpecs? Cockpit;
    public float EngineIdleRpm;
    public float EngineRedlineRpm;
    public EngineTorquePoint[]? EngineTorqueCurveNm;
    public EngineDynamicsSpecs? EngineDynamics;
    /// <summary>Firing-by-firing torque of the engine; null: mean torque.</summary>
    public EngineCylindersSpecs? EngineCylinders;
    public EngineLimiterSpecs? EngineLimiter;
    public float[]? ForwardGearRatios;
    public float ReverseGearRatio;
    public float FinalDriveRatio;
    public float TorqueConverterStallRpm;
    public ClutchDynamicsSpecs? ClutchDynamics;
    public TorqueConverterDynamicsSpecs? ConverterDynamics;
    public float? GearboxInputInertiaKgM2;
    /// <summary>Elasticity and lash between the gearbox and the driven wheels; null: rigid.</summary>
    public DriveshaftSpecs? Driveshafts;
    public float? DrivetrainEfficiency;
    public GearChangeSpecs? GearChange;
    public Drivetrain Drivetrain;
    public float SuspensionTravelMeters;
    public float SuspensionSpringRateNPerMeter;
    public float SuspensionDampingNsPerMeter;
    public HydraulicDamperSpecs HydraulicDampers;
    public AxleSuspensionSpecs? FrontSuspension;
    public AxleSuspensionSpecs? RearSuspension;
    public UnsprungWheelSpecs? FrontUnsprungWheel;
    public UnsprungWheelSpecs? RearUnsprungWheel;
    public float TireLongitudinalGrip;
    public float TireLateralGrip;
    public float TireRollingResistance;
    public float ContactPatchHalfLengthMeters;
    public float ContactPatchHalfWidthMeters;
    /// <summary>Rotating inertia of one wheel with its tire and brake, in kg·m²; null keeps 1.35.</summary>
    public float? WheelInertiaKgM2;
    /// <summary>Stiffness of the static contact patch, per unit load and metre of deflection; null keeps 95.</summary>
    public float? TireStaticStiffness;
    /// <summary>Damping of the static contact patch, per unit load and m/s of slip speed; null keeps 0.85.</summary>
    public float? TireStaticVelocityDamping;
    /// <summary>Longitudinal slip stiffness of the surface profiles that do not set their own, per unit load and
    /// unit of slip; null keeps 5.2.</summary>
    public float? TireLongitudinalSlipStiffness;
    public TurboEngineSpecs Turbo;
    /// <summary>Plan 112 blocks, null when absent from the manifest. Read and validated; not yet used by the solver.</summary>
    public EngineFrictionSpecs? EngineFriction { get; set; }
    public TurboWastegateSpecs? Wastegate { get; set; }
    public PushToPassSpecs? PushToPass { get; set; }
    public HybridSpecs? Hybrid { get; set; }
    public BrakeThermalSpecs? BrakeThermal { get; set; }
    /// <summary>Torsion of the chassis (<c>physics.chassis.torsion</c>); null = rigid body. Internal: outside the public surface.</summary>
    internal ChassisTorsionSpecs? ChassisTorsion { get; set; }
    public ActiveDiffConfig FrontDifferential;
    public ActiveDiffConfig CenterDifferential;
    public ActiveDiffConfig RearDifferential;
    public float CenterDiffHandbrakeThreshold;
    public float CenterViscousCouplingNmPerRadPerSec;
    public SurfacePhysicsProfile TarmacDryProfile;
    public SurfacePhysicsProfile TarmacWetProfile;
    public SteeringSpecs? Steering;
    /// <summary>Profiles of the rear axle when its compound differs from the front one; null = the rear uses the
    /// shared <c>*Profile</c> fields above (front compound).</summary>
    public AxleSurfaceProfiles? RearSurfaces;

    public readonly SurfacePhysicsProfile GetSurfaceProfile(SurfaceType surface, bool front) =>
        !front && RearSurfaces is { } rear ? rear.Get(surface) : GetSurfaceProfile(surface);

    public readonly AxleSuspensionSpecs GetSuspension(bool front) =>
        (front ? FrontSuspension : RearSuspension) ??
        new(SuspensionTravelMeters, SuspensionSpringRateNPerMeter, SuspensionDampingNsPerMeter, HydraulicDampers);

    public readonly UnsprungWheelSpecs? GetUnsprungWheel(bool front) => front ? FrontUnsprungWheel : RearUnsprungWheel;
    public readonly TireModelSettings GetTireModel(bool front)
    {
        TireModelSettings? axleSettings = front ? FrontTireModel : RearTireModel;
        return axleSettings ?? (TireModelSettings.Generic with
        {
            WidthMeters = TireWidthMeters ?? WheelRadius(front) * 0.64f
        });
    }

    public readonly (float SuspensionCompressionMeters, float RideHeightLossMeters) EstimateStaticRideHeight(bool front)
    {
        float axleShare = front ? FrontWeightDistribution : 1f - FrontWeightDistribution;
        float wheelLoad = MassKg * Gravity * axleShare * 0.5f;
        float unsprungWeight = (GetUnsprungWheel(front)?.MassKg ?? 0f) * Gravity;
        AxleSuspensionSpecs suspension = GetSuspension(front);
        // Mode nouveau : le ressort d'un train à tables agit au combiné, la raideur à la roue est k x rapport de levier² (le mode historique garde son estimation).
        if (PhysicsModel is not null && suspension.Kinematics is { } block)
            suspension = suspension with { SpringRateNPerMeter = suspension.SpringRateNPerMeter * Suspension.AxleKinematics.RestLeverRatioSquared(block, WheelRadius(front)) };
        float compression = suspension.EstimateStaticCompressionMeters(MathF.Max(0f, wheelLoad - unsprungWeight));
        float deflection = GetUnsprungWheel(front) is { } wheel ? wheelLoad / wheel.TireRateNPerMeter : 0f;
        return (compression, compression + deflection);
    }

    internal readonly Vector3 GetWheelOffset(int wheel)
    {
        bool front = wheel < 2;
        float halfTrack = (front ? FrontTrackMeters : RearTrackMeters) * 0.5f;
        return new(front ? FrontAxleOffsetMeters : RearAxleOffsetMeters,
            ((wheel & 1) == 0 ? halfTrack : -halfTrack) - CenterOfMassLateralOffsetMeters,
            WheelRadius(front) - CenterOfMassHeightMeters);
    }

    public readonly SurfacePhysicsProfile GetSurfaceProfile(SurfaceType surface) => surface switch
    {
        SurfaceType.TarmacWet => TarmacWetProfile,
        _ => TarmacDryProfile
    };

    private static bool IsPositiveFinite(float? value) => value is null || (value.Value > 0f && float.IsFinite(value.Value));

    public readonly bool IsValid
    {
        get
        {
            if (!float.IsFinite(MassKg) || !(MassKg > 0f) ||
                !(WheelbaseMeters > 0f && FrontWeightDistribution > 0f && FrontWeightDistribution < 1f &&
                  FrontTrackMeters > 0f && RearTrackMeters > 0f && WheelRadiusMeters > 0f &&
                  (_frontWheelRadiusMeters is not { } frontRadius || frontRadius > 0f && float.IsFinite(frontRadius)) &&
                  CenterOfMassHeightMeters > 0f && SteeringRatio > 0f &&
                  (MaximumRoadWheelAngleRadians == 0f || MaximumRoadWheelAngleRadians is > 0f and <= 0.75f)) ||
                !ChassisInertia.IsFinite(CenterOfMassFromAxleMidpointMeters) ||
                !(MathF.Abs(CenterOfMassLateralOffsetMeters) <
                  (RearTrackMeters + (FrontTrackMeters - RearTrackMeters) * FrontWeightDistribution) * 0.5f) ||
                ChassisCollisionSpheres is not { Length: > 0 and <= 16 } ||
                ChassisCollisionSpheres.Any(sphere => !sphere.IsValid) ||
                ChassisGroundProbes is { IsValid: false } ||
                !IsPositiveOverride(AerodynamicDragKgPerMeter) || Aerodynamics is { IsValid: false } ||
                !IsPositiveOverride(FrontBrakeTorqueNm) ||
                !IsPositiveOverride(RearBrakeTorqueNm) ||
                !(EffectiveHandbrakeTorqueNm >= 0f && float.IsFinite(EffectiveHandbrakeTorqueNm)) ||
                !(EngineIdleRpm > 0f && EngineRedlineRpm > EngineIdleRpm && float.IsFinite(EngineRedlineRpm)) ||
                EngineDynamics?.IsValid(EngineIdleRpm) == false ||
                EngineCylinders is { IsValid: false } ||
                EngineLimiter?.IsValid(EngineIdleRpm, EngineRedlineRpm) == false ||
                !Turbo.IsValid(EngineRedlineRpm) ||
                EngineFriction is { IsValid: false } || Wastegate is { IsValid: false } || PushToPass is { IsValid: false } ||
                Hybrid is { IsValid: false } || BrakeThermal is { IsValid: false } || ChassisTorsion is { IsValid: false } ||
                !(ReverseGearRatio > 0f && FinalDriveRatio > 0f && float.IsFinite(ReverseGearRatio) && float.IsFinite(FinalDriveRatio)) ||
                Driveshafts is { IsValid: false } || ClutchDynamics is { IsValid: false } || ConverterDynamics is { IsValid: false } ||
                (ConverterDynamics is { } converter &&
                 (TorqueConverterStallRpm <= 0f || converter.LockupGear > ForwardGearRatios?.Length)) ||
                (GearboxInputInertiaKgM2 is { } inertia && !(inertia is > 0f and <= 2f)) ||
                (DrivetrainEfficiency is { } efficiency && !(efficiency is >= 0.5f and <= 1f)) ||
                (GearChange is { } change && (!change.IsValid ||
                    (change.Kind == GearboxKind.Planetary) != (TorqueConverterStallRpm > 0f))) ||
                !Enum.IsDefined(Drivetrain) ||
                !(TorqueConverterStallRpm == 0f || TorqueConverterStallRpm > EngineIdleRpm && TorqueConverterStallRpm < EngineRedlineRpm) ||
                !GetSuspension(true).IsValid || !GetSuspension(false).IsValid ||
                !KinematicsValid(true) || !KinematicsValid(false) ||
                Abs is { IsValid: false } || TractionControl is { IsValid: false } || Cockpit is { IsValid: false } ||
                PitLimiter is { IsValid: false } || Damage is { IsValid: false } || Fuel is { IsValid: false } || EngineThermal is { IsValid: false } ||
                (Upshift is { } upshift && !upshift.IsValid(ForwardGearRatios?.Length ?? 0)) ||
                !float.IsFinite(SteeringRatio) || (Steering is { } steering &&
                    !steering.IsValid(GetSuspension(true).TravelMeters, FrontWheelRadiusMeters)) ||
                FrontUnsprungWheel.HasValue != RearUnsprungWheel.HasValue ||
                FrontUnsprungWheel is { IsValid: false } || RearUnsprungWheel is { IsValid: false } ||
                !SprungChassis.TryCreate(in this, out _) ||
                !(TireLongitudinalGrip > 0f && TireLateralGrip > 0f && TireRollingResistance >= 0f) ||
                (TireWidthMeters is { } width && !(width * 0.5f > 0f && float.IsFinite(width))) ||
                !IsPositiveFinite(WheelInertiaKgM2) || !IsPositiveFinite(TireStaticStiffness) ||
                !IsPositiveFinite(TireStaticVelocityDamping) || !IsPositiveFinite(TireLongitudinalSlipStiffness) ||
                FrontTireModel is { IsValid: false } || RearTireModel is { IsValid: false } ||
                !(ContactPatchHalfLengthMeters >= 0f && ContactPatchHalfLengthMeters < MathF.Min(WheelRadiusMeters, FrontWheelRadiusMeters) &&
                    ContactPatchHalfWidthMeters >= 0f && ContactPatchHalfWidthMeters < MathF.Min(WheelRadiusMeters, FrontWheelRadiusMeters)) ||
                !TarmacDryProfile.HasValidTireResponse || !TarmacWetProfile.HasValidTireResponse ||
                RearSurfaces is { IsValid: false } ||
                !(EvacuationMeters >= 0f && TreadDepthMeters >= 0f && EvacuationMeters <= TreadDepthMeters && float.IsFinite(TreadDepthMeters)) ||
                EngineTorqueCurveNm is not { Length: > 0 } || ForwardGearRatios is not { Length: > 0 } ||
                !FrontDifferential.HasValidPreload || !CenterDifferential.HasValidPreload || !RearDifferential.HasValidPreload ||
                !FrontDifferential.HasValidTuning || !CenterDifferential.HasValidTuning || !RearDifferential.HasValidTuning ||
                (CenterDiffHandbrakeThreshold < 0f || CenterDiffHandbrakeThreshold > 1f) ||
                !float.IsFinite(CenterViscousCouplingNmPerRadPerSec) || CenterViscousCouplingNmPerRadPerSec < 0f)
                return false;

            float previousRpm = 0f;
            foreach (EngineTorquePoint point in EngineTorqueCurveNm)
            {
                if (!float.IsFinite(point.EngineRpm) || !float.IsFinite(point.TorqueNm) ||
                    point.EngineRpm <= previousRpm || point.TorqueNm < 0f) return false;
                previousRpm = point.EngineRpm;
            }
            foreach (float ratio in ForwardGearRatios)
                if (!float.IsFinite(ratio) || ratio <= 0f) return false;
            return true;
        }
    }

    /// <summary>Kinematics need the dynamic unsprung wheel. On the steered axle the rack drives the wheels: it needs a rack travel per
    /// steering wheel radian and a stop, and the pivot geometry and Ackermann fraction of <c>physics.steering</c> are refused.</summary>
    private readonly bool KinematicsValid(bool front) => GetSuspension(front).Kinematics is not { } block ||
        GetUnsprungWheel(front).HasValue && block.IsValid(WheelRadius(front), (front ? FrontTrackMeters : RearTrackMeters) * 0.5f) &&
        (!front || Steering is not { } steering ||
            block.RackTravelPerSteeringRadian > 0f && block.RackTravelLimitMeters > 0f && steering.HasNoPivotGeometry);

    private static bool IsPositiveOverride(float? value) =>
        !value.HasValue || (float.IsFinite(value.Value) && value.Value > 0f);
}

public enum Drivetrain
{
    Awd = 0, // Default for specifications and manifests that omit the drivetrain.
    Fwd,
    Rwd
}

public readonly record struct EngineTorquePoint(float EngineRpm, float TorqueNm);

/// <summary>Sphere centered in vehicle geometry coordinates (axle midpoint, nominal ground plane).</summary>
public readonly record struct ChassisCollisionSphere(
    Vector3 CenterMeters, float RadiusMeters, float Friction, float Restitution, DamageZone Zone = DamageZone.Front)
{
    internal bool IsValid => ChassisInertia.IsFinite(CenterMeters) && float.IsFinite(RadiusMeters) &&
        RadiusMeters > 0f && float.IsFinite(Friction) && Friction >= 0f && Restitution is >= 0f and <= 1f &&
        Enum.IsDefined(Zone);
}

/// <summary>
/// Points sampled on the bodywork, in the same coordinates as <see cref="ChassisCollisionSphere"/>.
/// Each point touches the terrain when it goes below the local surface height.
/// </summary>
public readonly record struct ChassisGroundProbes(Vector3[] PointsMeters, float Friction, float Restitution)
{
    public const int MaxPoints = 128;

    internal bool IsValid => PointsMeters is { Length: > 0 and <= MaxPoints } &&
        PointsMeters.All(ChassisInertia.IsFinite) && float.IsFinite(Friction) && Friction >= 0f &&
        Restitution is >= 0f and <= 1f;
}
