using System.Text.Json.Serialization;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Contracts;

/// <summary>Per-wheel surface tuning values for the brush tire model. Coefficients are dimensionless;
/// speeds are m/s. LongitudinalGrip and LateralGrip are the peak friction coefficients; PeakSlipAngleRadians
/// is the slip angle at which the whole contact patch slides (brush saturation, λ = 1).</summary>
public readonly record struct SurfacePhysicsProfile(
    float LongitudinalGrip, float LateralGrip, float PeakSlipAngleRadians,
    float RollingResistance,
    float WaterDepthMeters, float AquaplaningSpeedMps,
    float SurfaceRoughness, float RoughnessLoadAmplitude)
{
    public float LoadSensitivity { get; init; }
    /// <summary>Lateral carcass relaxation length at nominal load and zero saturation (m).</summary>
    public float LateralRelaxationLengthMeters { get; init; }
    public BrakeSlipCurve? BrakeSlip { get; init; }
    public TractionSlipCurve? TractionSlip { get; init; }
    public float StaticGripMultiplier { get; init; }
    /// <summary>Initial longitudinal slip stiffness per unit load, used when no slip curve sets the peak.
    /// Zero keeps the historical solver value.</summary>
    public float LongitudinalSlipStiffness { get; init; }
    /// <summary>Lateral friction kept at high sliding speed, as a fraction of peak. Zero uses 0.7.</summary>
    public float LateralSlidingGripFraction { get; init; }
    /// <summary>Excess sliding speed over which friction falls from peak toward its sliding value (m/s).
    /// Zero uses 4 m/s.</summary>
    public float SlidingVelocityScaleMps { get; init; }
    /// <summary>Growth exponent of peak slip angle with relative load; zero keeps it constant.</summary>
    public float PeakSlipAngleLoadExponent { get; init; }

    internal bool HasValidTireResponse => LoadSensitivity is >= 0f and < 1f &&
        float.IsFinite(LateralRelaxationLengthMeters) && LateralRelaxationLengthMeters >= 0f &&
        BrakeSlip is not { IsValid: false } && TractionSlip is not { IsValid: false } &&
        (StaticGripMultiplier == 0f || StaticGripMultiplier is >= 1f and <= 2f) &&
        LongitudinalSlipStiffness is >= 0f and <= 60f &&
        (LateralSlidingGripFraction == 0f || LateralSlidingGripFraction is > 0f and <= 1f) &&
        SlidingVelocityScaleMps is >= 0f and <= 50f &&
        PeakSlipAngleLoadExponent is >= 0f and <= 1f;
}

/// <summary>Surface profiles of one axle, resolved from its tire compound and the surface multipliers.</summary>
public sealed record AxleSurfaceProfiles(
    SurfacePhysicsProfile TarmacDry, SurfacePhysicsProfile TarmacWet)
{
    public SurfacePhysicsProfile Get(SurfaceType surface) => surface switch
    {
        SurfaceType.TarmacWet => TarmacWet,
        _ => TarmacDry
    };

    internal bool IsValid => TarmacDry.HasValidTireResponse && TarmacWet.HasValidTireResponse;
}

/// <summary>Longitudinal slip ratio at which the drive patch fully slides, and the friction fraction
/// kept at full wheelspin.</summary>
public readonly record struct TractionSlipCurve(float PeakSlipRatio, float SpinningGripFraction)
{
    internal bool IsValid => PeakSlipRatio is > 0f and <= 1f && SpinningGripFraction is > 0f and <= 1f;
}

/// <summary>Braking slip ratio at which the patch fully slides, and the friction fraction kept at full lock.</summary>
public readonly record struct BrakeSlipCurve(float PeakSlipRatio, float LockedGripFraction)
{
    internal bool IsValid => PeakSlipRatio is > 0f and <= 1f && LockedGripFraction is > 0f and <= 1f;
}

/// <summary>Mass per wheel and radial tire compliance for one axle.</summary>
public readonly record struct UnsprungWheelSpecs(float MassKg, float TireRateNPerMeter, float TireDampingNsPerMeter)
{
    internal bool IsValid => float.IsFinite(MassKg) && MassKg > 0f &&
        TireRateNPerMeter is > 0f && TireRateNPerMeter / MassKg <= 30000f &&
        TireDampingNsPerMeter >= 0f && TireDampingNsPerMeter / MassKg <= 250f;
}

/// <summary>Calibration for one electronically controlled differential.</summary>
public readonly record struct ActiveDiffConfig(
    float PreloadNm, float AccelerationLockPercent, float DecelerationLockPercent,
    float ThrottleSensitivity, float BrakeSensitivity, float SteeringSensitivity,
    float AxleSpeedDifferenceSensitivity, RampLimitedSlipSpecs? RampLsd = null,
    DifferentialKind Kind = DifferentialKind.Clutch)
{
    /// <summary>Fraction of the axle torque locked by the clutch-pack ramp when the axle has no <c>rampLsd</c>. Default 0.3. Internal: outside the public fingerprint of the manifests.</summary>
    internal float ClutchRampLockFraction { get; init; } = 0.3f;
    /// <summary>Fraction of the total torque locked by the centre differential. Default 0.25.</summary>
    internal float CenterLockFraction { get; init; } = 0.25f;
    /// <summary>Centre lock gain per rad/s of front-rear speed difference. Default 0.03.</summary>
    internal float CenterSpeedGain { get; init; } = 0.03f;
    /// <summary>Upper bound of the centre lock speed correction. Default 0.2.</summary>
    internal float CenterSpeedCorrectionMax { get; init; } = 0.2f;

    internal bool HasValidPreload => float.IsFinite(PreloadNm) && PreloadNm >= 0f;
    internal bool HasValidTuning => ClutchRampLockFraction is >= 0f and <= 1f && CenterLockFraction is >= 0f and <= 1f &&
        CenterSpeedGain is >= 0f and <= 1f && CenterSpeedCorrectionMax is >= 0f and <= 1f;
}

/// <summary>Ramp-type limited-slip differential. Fractions of axle torque locked in power and coast.</summary>
public readonly record struct RampLimitedSlipSpecs(float PreloadNm, float PowerLockFraction, float CoastLockFraction)
{
    /// <summary>Bornes du bloc <c>rampLsd</c> du manifeste ; le chargeur les reprend, elles ne s'écrivent qu'ici.</summary>
    public const float MinPreloadNm = 0f;
    public const float MinRampDeg = 10f;
    public const float MaxRampDeg = 89f;
    public const int MinFrictionFaces = 1;
    public const int MaxFrictionFaces = 20;
    public const float MinFrictionCoefficient = 0.01f;
    public const float MaxFrictionCoefficient = 0.3f;
    public const float MinRadiusMeters = 0.01f;
    public const float MaxRadiusMeters = 0.2f;

    /// <summary>Fractions de blocage L(θ) = min(1, μ·n·r_f / (r_r·tan θ)) en traction (powerRampDeg) et en frein (coastRampDeg).</summary>
    public static RampLimitedSlipSpecs Create(float preloadNm, float powerRampDeg, float coastRampDeg,
        int frictionFaces, float frictionCoefficient, float frictionRadiusMeters, float rampRadiusMeters)
    {
        double numerator = (double)frictionCoefficient * frictionFaces * frictionRadiusMeters;
        double denominator = rampRadiusMeters;
        return new RampLimitedSlipSpecs(preloadNm,
            LockFraction(numerator, denominator, powerRampDeg), LockFraction(numerator, denominator, coastRampDeg));
    }

    private static float LockFraction(double numerator, double rampRadiusMeters, float rampDeg) =>
        (float)Math.Min(1.0, numerator / (rampRadiusMeters * Math.Tan(rampDeg * Math.PI / 180.0)));
}

/// <summary>Turbocharged engine and anti-lag calibration.</summary>
public readonly record struct TurboEngineSpecs(
    float DisplacementLiters, float RestrictorDiameterMm, float MaximumBoostAbsoluteBar,
    float TurboSpoolTimeSeconds, float AntiLagBoostRetentionPercent,
    float AntiLagEngineBrakingScale, float ShiftIgnitionCutSeconds,
    float MaximumPowerKw, bool AntiLagEnabled)
{
    public float BoostStartRpm { get; init; }
    public float FullBoostRpm { get; init; }
    public float BoostFallTimeSeconds { get; init; }
    public float RestrictorStartRpm { get; init; }
    public float RestrictorLossAtRedline { get; init; }
    /// <summary>Wastegate pressure (bar absolute, above 1); 0 = no wastegate. Internal: outside the public fingerprint of the manifests.</summary>
    [JsonInclude] internal float WastegateAbsoluteBar { get; init; }
    /// <summary>Compressor limit as [rpm, bar absolute] pairs; required with a wastegate, absent without one. Internal, as above.</summary>
    [JsonInclude] internal float[][]? AvailableBoostCurve { get; init; }

    /// <summary>Control constants of the boost and of the restrictor (<c>turbo.tuning</c>); absent = the defaults of <see cref="TurboTuning"/>. Internal, as above.</summary>
    [JsonInclude] internal TurboTuning? Tuning { get; init; }

    internal TurboTuning Tune => Tuning ?? new TurboTuning();

    internal bool IsValid(float redline) =>
        Tune.IsValid && DisplacementLiters is >= 0f and <= 15f && RestrictorDiameterMm is >= 0f and <= 120f &&
        (MaximumBoostAbsoluteBar == 0f || MaximumBoostAbsoluteBar is >= 1f and <= 6f) &&
        TurboSpoolTimeSeconds is >= 0f and <= 10f && BoostFallTimeSeconds is >= 0f and <= 10f &&
        AntiLagBoostRetentionPercent is >= 0f and <= 1f && AntiLagEngineBrakingScale is >= 0f and <= 1f &&
        ShiftIgnitionCutSeconds is >= 0f and <= 1f && MaximumPowerKw is >= 0f and <= 2500f &&
        (BoostStartRpm == 0f && FullBoostRpm == 0f ||
         BoostStartRpm > 0f && BoostStartRpm < FullBoostRpm && FullBoostRpm <= redline) &&
        RestrictorStartRpm >= 0f && RestrictorStartRpm < redline &&
        RestrictorLossAtRedline is >= 0f and < 0.65f &&
        (WastegateAbsoluteBar == 0f ? AvailableBoostCurve is null
            : WastegateAbsoluteBar is > 1f and <= 6f && TurboWastegateSpecs.IsValidCurve(AvailableBoostCurve)) &&
        (RestrictorDiameterMm > 0f || RestrictorStartRpm == 0f && RestrictorLossAtRedline == 0f);
}

/// <summary>
/// Constants of the turbo and restrictor model (<c>turbo.tuning</c>). Every member is optional in the manifest; the defaults are
/// the values the model always used.
/// </summary>
internal record struct TurboTuning
{
    public TurboTuning() { }

    /// <summary>Restrictor diameter, in mm, for which <c>restrictorLossAtRedline</c> is given; the loss scales with the inverse square of the diameter ratio. Default 34.</summary>
    public float RestrictorReferenceDiameterMm { get; set; } = 34f;
    /// <summary>Ceiling of the restrictor loss, as a fraction of the boost demand (0 to 1). Default 0.65.</summary>
    public float RestrictorLossCeiling { get; set; } = 0.65f;
    /// <summary>Restrictor onset as a multiple of the full-boost speed when <c>restrictorStartRpm</c> is absent. Default 1.35.</summary>
    public float RestrictorOnsetFullBoostRatio { get; set; } = 1.35f;
    /// <summary>Exponent of the throttle in the boost demand. Default 0.75.</summary>
    public float BoostLoadExponent { get; set; } = 0.75f;

    internal bool IsValid => RestrictorReferenceDiameterMm is > 0f and <= 120f && RestrictorLossCeiling is > 0f and <= 1f &&
        RestrictorOnsetFullBoostRatio is > 0f and <= 10f && BoostLoadExponent is > 0f and <= 4f;
}

/// <summary>Two-stage damper calibration with progressive hydraulic bump stops.</summary>
public readonly record struct HydraulicDamperSpecs(
    float SlowCompressionNsPerMeter, float FastCompressionNsPerMeter,
    float ReboundNsPerMeter, float BumpStopEngagementTravelFraction,
    float BumpStopForceN, float BumpStopExponent)
{
    /// <summary>Four-slope law (E12), active when this and <see cref="KneeSpeedMetersPerSecond"/> are positive: below the knee the
    /// slopes are <c>SlowCompressionNsPerMeter</c> and <c>ReboundNsPerMeter</c>, above it <c>FastCompressionNsPerMeter</c> and this
    /// one (N·s/m). The force is continuous at the knee and the coefficient returned to the solver is force over speed.</summary>
    [JsonInclude] internal float ReboundFastNsPerMeter { get; init; }
    /// <summary>Damper speed of the knee between the low and high slopes (m/s); 0 keeps the legacy law.</summary>
    [JsonInclude] internal float KneeSpeedMetersPerSecond { get; init; }

    internal bool HasKnee => KneeSpeedMetersPerSecond > 0f && ReboundFastNsPerMeter > 0f;

    /// <summary>Straight segment <paramref name="index"/> (0 to 3, by increasing speed) of the four-slope law: on
    /// <c>[lower, upper]</c> (m/s) the force is <c>offset + slope·speed</c> (N). The law is continuous and increasing, so the
    /// segments join; the implicit step solves the segment that holds the end-of-step speed.</summary>
    internal void KneeSegment(int index, out float lower, out float upper, out float slope, out float offset)
    {
        float knee = KneeSpeedMetersPerSecond;
        switch (index)
        {
            case 0: lower = float.NegativeInfinity; upper = -knee; slope = ReboundFastNsPerMeter; offset = -(ReboundNsPerMeter - ReboundFastNsPerMeter) * knee; break;
            case 1: lower = -knee; upper = 0f; slope = ReboundNsPerMeter; offset = 0f; break;
            case 2: lower = 0f; upper = knee; slope = SlowCompressionNsPerMeter; offset = 0f; break;
            default: lower = knee; upper = float.PositiveInfinity; slope = FastCompressionNsPerMeter; offset = (SlowCompressionNsPerMeter - FastCompressionNsPerMeter) * knee; break;
        }
    }

    /// <summary>Damper force for a compression speed (N, positive in compression), four-slope law.</summary>
    internal float KneeForce(float compressionRate)
    {
        float speed = MathF.Abs(compressionRate);
        float low = compressionRate < 0f ? ReboundNsPerMeter : SlowCompressionNsPerMeter;
        float high = compressionRate < 0f ? ReboundFastNsPerMeter : FastCompressionNsPerMeter;
        return MathF.Sign(compressionRate) * (low * MathF.Min(speed, KneeSpeedMetersPerSecond) + high * MathF.Max(0f, speed - KneeSpeedMetersPerSecond));
    }
}

/// <summary>
/// Third spring of an axle (« heave », <c>suspension.&lt;axle&gt;.heaveSpring</c>), optional. It acts on the mean of the two wheel travels
/// <c>z = (c_L + c_R) / 2</c> (m from full droop, as the springs): nil in pure roll, equal on both wheels. Its force on the axle is
/// <c>k (z - gap) + c dz/dt</c> once <c>z</c> exceeds <see cref="GapMeters"/>; the virtual work gives each wheel half of it. Rates are
/// at the wheel (the axle total per metre of mean travel), like the anti-roll bar of an axle without tables. Internal, outside the
/// public surface of the manifests.
/// </summary>
internal readonly record struct HeaveSpringSpecs
{
    /// <summary>Axle rate per metre of mean wheel travel (N/m, &gt; 0).</summary>
    public float RateNPerMeter { get; init; }
    /// <summary>Axle damping per m/s of mean wheel travel speed (N·s/m, &gt;= 0), engaged with the spring.</summary>
    public float DampingNsPerMeter { get; init; }
    /// <summary>Mean wheel travel from full droop below which the spring is free (m, &gt;= 0); 0 = always engaged.</summary>
    public float GapMeters { get; init; }

    internal bool IsValid => float.IsFinite(RateNPerMeter) && RateNPerMeter > 0f && float.IsFinite(DampingNsPerMeter) && DampingNsPerMeter >= 0f &&
        float.IsFinite(GapMeters) && GapMeters >= 0f && GapMeters < 0.5f;

    /// <summary>Force on one wheel (N, positive in compression): half of the axle force.</summary>
    internal float WheelForce(float meanTravelMeters, float meanTravelSpeed) =>
        meanTravelMeters > GapMeters ? 0.5f * (RateNPerMeter * (meanTravelMeters - GapMeters) + DampingNsPerMeter * meanTravelSpeed) : 0f;

    /// <summary>Tangent stiffness on one wheel of its own travel (N/m): <c>k / 4</c> once engaged.</summary>
    internal float WheelStiffness(float meanTravelMeters) => meanTravelMeters > GapMeters ? 0.25f * RateNPerMeter : 0f;

    /// <summary>Tangent damping on one wheel of its own speed (N·s/m): <c>c / 4</c> once engaged.</summary>
    internal float WheelDamping(float meanTravelMeters) => meanTravelMeters > GapMeters ? 0.25f * DampingNsPerMeter : 0f;

    /// <summary>Energy stored by the axle spring (J).</summary>
    internal double Energy(float meanTravelMeters) =>
        meanTravelMeters > GapMeters ? 0.5 * RateNPerMeter * (double)(meanTravelMeters - GapMeters) * (meanTravelMeters - GapMeters) : 0.0;
}

/// <summary>
/// Dry friction of the dampers and joints of an axle (<c>suspension.&lt;axle&gt;.damperFriction</c>), optional: Dahl law with one state per
/// wheel. The force rises towards <see cref="ForceN"/> over a pre-sliding displacement <see cref="PreSlidingMeters"/> and never exceeds it;
/// at rest it holds, so there is no creep. Force and displacement are at the damper (at the wheel without kinematics). Internal, outside
/// the public surface of the manifests.
/// </summary>
internal readonly record struct DamperFrictionSpecs
{
    /// <summary>Sliding friction force (N, &gt; 0).</summary>
    public float ForceN { get; init; }
    /// <summary>Damper travel over which the force rises to about 63 % of <see cref="ForceN"/> (m, &gt; 0).</summary>
    public float PreSlidingMeters { get; init; }

    internal bool IsValid => float.IsFinite(ForceN) && ForceN > 0f && ForceN <= 5000f &&
        float.IsFinite(PreSlidingMeters) && PreSlidingMeters >= 1e-5f && PreSlidingMeters <= 0.01f;

    /// <summary>Dahl rate of the force at the damper per metre of damper travel in the direction <paramref name="sign"/> (N/m).</summary>
    internal float Tangent(float force, float sign) => (ForceN - force * sign) / PreSlidingMeters;

    /// <summary>Exact solution of the Dahl law over a damper displacement <paramref name="displacement"/> (m): the force relaxes towards
    /// ±<see cref="ForceN"/> with the length <see cref="PreSlidingMeters"/>. Passive and bounded for any step.</summary>
    internal float Advance(float force, float displacement)
    {
        if (displacement == 0f) return force;
        float target = displacement > 0f ? ForceN : -ForceN;
        return target + (force - target) * MathF.Exp(-MathF.Abs(displacement) / PreSlidingMeters);
    }
}

/// <summary>
/// Torsion of the chassis (<c>physics.chassis.torsion</c>), optional: a relative roll degree of freedom between the front and the rear of
/// the body (see <c>VehicleSimulator.Torsion.cs</c>). Absent = infinitely stiff body, bit-identical result. Internal, outside the public
/// surface of the manifests.
/// </summary>
internal readonly record struct ChassisTorsionSpecs
{
    /// <summary>Torsional stiffness between the front and the rear of the body (N·m per degree of relative roll, &gt; 0).</summary>
    public float StiffnessNmPerDegree { get; init; }
    /// <summary>Torsional damping (N·m·s per degree per second of relative roll, &gt;= 0).</summary>
    public float DampingNmsPerDegree { get; init; }
    /// <summary>Share of the roll inertia of the body carried by its front half (0.05 to 0.95); 0 = 0.5.</summary>
    public float FrontInertiaShare { get; init; }

    private const float DegreesPerRadian = 57.29578f;

    internal float FrontShare => FrontInertiaShare > 0f ? FrontInertiaShare : 0.5f;
    internal float StiffnessNmPerRadian => StiffnessNmPerDegree * DegreesPerRadian;
    internal float DampingNmsPerRadian => DampingNmsPerDegree * DegreesPerRadian;

    internal bool IsValid => float.IsFinite(StiffnessNmPerDegree) && StiffnessNmPerDegree >= 1000f && StiffnessNmPerDegree <= 1_000_000f &&
        float.IsFinite(DampingNmsPerDegree) && DampingNmsPerDegree >= 0f && DampingNmsPerDegree <= 20_000f &&
        float.IsFinite(FrontInertiaShare) && (FrontInertiaShare == 0f || FrontInertiaShare is >= 0.05f and <= 0.95f);
}

/// <summary>Spring, damper and anti-roll bar settings shared by the two wheels on one axle.</summary>
public readonly record struct AxleSuspensionSpecs(
    float TravelMeters, float SpringRateNPerMeter, float DampingNsPerMeter,
    HydraulicDamperSpecs HydraulicDampers, float AntiRollRateNPerMeter = 0f, SuspensionKinematicsSpecs? Kinematics = null)
{
    /// <summary>Third (heave) spring of the axle; null = none, bit-identical to a manifest without the key. Tables axles only (the
    /// loader refuses it elsewhere). Internal: outside the public surface of the manifests.</summary>
    internal HeaveSpringSpecs? HeaveSpring { get; init; }

    /// <summary>Dry friction of the dampers (Dahl, one state per wheel); null = none, bit-identical to a manifest without the key.</summary>
    internal DamperFrictionSpecs? DamperFriction { get; init; }

    internal bool IsValid => float.IsFinite(TravelMeters) && TravelMeters > 0f &&
        float.IsFinite(SpringRateNPerMeter) && SpringRateNPerMeter > 0f &&
        float.IsFinite(DampingNsPerMeter) && DampingNsPerMeter >= 0f &&
        float.IsFinite(AntiRollRateNPerMeter) && AntiRollRateNPerMeter >= 0f &&
        (HeaveSpring is not { } heave || heave.IsValid) && (DamperFriction is not { } friction || friction.IsValid);

    public float EstimateStaticCompressionMeters(float wheelLoadNewtons)
    {
        float low = 0f;
        float high = TravelMeters;
        for (int i = 0; i < 16; i++)
        {
            float middle = (low + high) * 0.5f;
            float supported = GetSpringForce(middle);
            if (HeaveSpring is { } heave) supported += heave.WheelForce(middle, 0f);
            if (supported < wheelLoadNewtons) low = middle;
            else high = middle;
        }
        return (low + high) * 0.5f;
    }

    internal float GetSpringForce(float compression)
    {
        float force = SpringRateNPerMeter * compression;
        float engagement = Math.Clamp(HydraulicDampers.BumpStopEngagementTravelFraction, 0f, 0.95f);
        if (HydraulicDampers.BumpStopForceN > 0f && compression > TravelMeters * engagement)
        {
            float fraction = Math.Clamp((compression / TravelMeters - engagement) / (1f - engagement), 0f, 1f);
            force += HydraulicDampers.BumpStopForceN * MathF.Pow(fraction, Math.Clamp(HydraulicDampers.BumpStopExponent, 1f, 6f));
        }
        return force;
    }

    /// <summary>Raideur tangente du ressort et de sa butée hydraulique (N/m), par différence avant sur 0,1 mm.</summary>
    internal float GetSpringTangent(float compression)
    {
        const float step = 1e-4f;
        return (GetSpringForce(compression + step) - GetSpringForce(compression)) / step;
    }

    /// <summary>The four-slope law is active (all slopes positive, knee set): the wheel step then solves the damper exactly instead of
    /// taking the secant coefficient of the start of the step.</summary>
    internal bool UsesKneeLaw => HydraulicDampers.SlowCompressionNsPerMeter > 0f && HydraulicDampers.FastCompressionNsPerMeter > 0f &&
        HydraulicDampers.ReboundNsPerMeter > 0f && HydraulicDampers.HasKnee;

    internal float GetDamperCoefficient(float compressionRate)
    {
        HydraulicDamperSpecs damper = HydraulicDampers;
        if (damper.SlowCompressionNsPerMeter <= 0f || damper.FastCompressionNsPerMeter <= 0f || damper.ReboundNsPerMeter <= 0f)
            return DampingNsPerMeter;
        if (damper.HasKnee)
            return compressionRate == 0f ? damper.SlowCompressionNsPerMeter : damper.KneeForce(compressionRate) / compressionRate;
        if (compressionRate < 0f) return damper.ReboundNsPerMeter;
        float fastness = Math.Clamp((compressionRate - 0.08f) / 0.52f, 0f, 1f);
        return damper.SlowCompressionNsPerMeter +
            (damper.FastCompressionNsPerMeter - damper.SlowCompressionNsPerMeter) * fastness;
    }
}

/// <summary>Push-to-pass calibration (plan 112, contrat moteur). Quota and maximum activation in seconds; a zero maximum activation means no limit.</summary>
public readonly record struct PushToPassSpecs(float BoostIncreaseBar, float TotalSeconds, float MaximumActivationSeconds, float CooldownSeconds)
{
    internal bool IsValid => BoostIncreaseBar is >= 0f and <= 1f &&
        TotalSeconds is > 0f and <= 3600f &&
        MaximumActivationSeconds is >= 0f and <= 3600f &&
        CooldownSeconds is >= 0f and <= 3600f;
}

/// <summary>One sample of the available boost curve: engine speed (rpm) and maximum compressor pressure (bar absolute).</summary>
public readonly record struct BoostCurvePoint(float EngineRpm, float AbsoluteBar);

/// <summary>Wastegate calibration (plan 112, contrat moteur): regulated pressure <paramref name="AbsoluteBar"/> (bar absolute, above 1),
/// and the compressor limit as a function of rpm, rpm strictly increasing.</summary>
public readonly record struct TurboWastegateSpecs(float AbsoluteBar, BoostCurvePoint[] AvailableBoostCurve)
{
    internal bool IsValid => AbsoluteBar is > 1f and <= 6f && AvailableBoostCurve is { Length: > 0 };

    /// <summary>Checks a manifest curve: [rpm, bar] pairs, rpm >= 0 strictly increasing, bar between 1 and 6.</summary>
    internal static bool IsValidCurve(float[][]? curve)
    {
        if (curve is not { Length: > 0 }) return false;
        float previous = -1f;
        foreach (float[]? point in curve)
        {
            if (point is not { Length: 2 } || !(point[0] >= 0f && point[0] > previous) || !(point[1] is >= 1f and <= 6f))
                return false;
            previous = point[0];
        }
        return true;
    }
}

/// <summary>Electric motor on the crankshaft of a hybrid powertrain (plan 112, contrat hybride). Energy in kJ, powers in kW, torque in N·m.</summary>
public readonly record struct HybridSpecs(
    float MotorMaxTorqueNm, float MotorMaxPowerKw, float RegenMaxPowerKw, float StorageCapacityKj,
    float InitialChargeFraction, float DeployEfficiency, float RegenEfficiency, float BrakeRegenFraction, bool RestartEnabled)
{
    internal bool IsValid =>
        MotorMaxTorqueNm is > 0f and <= 5000f &&
        MotorMaxPowerKw is > 0f and <= 2500f &&
        RegenMaxPowerKw is >= 0f and <= 2500f &&
        StorageCapacityKj is > 0f and <= 100000f &&
        InitialChargeFraction is >= 0f and <= 1f &&
        DeployEfficiency is > 0f and <= 1f &&
        RegenEfficiency is > 0f and <= 1f &&
        BrakeRegenFraction is >= 0f and <= 1f;
}

/// <summary>One sample of the pad-to-disc friction curve: disc temperature (°C) and friction coefficient.</summary>
public readonly record struct BrakeFrictionPoint(float TemperatureC, float Coefficient);

/// <summary>Thermal model of one brake disc (plan 112, contrat freins).</summary>
public readonly record struct BrakeDiscThermalSpecs(
    float DiscMassKg, float SpecificHeatJPerKgK, float CoolingAreaM2,
    float ConvectionBaseWPerM2K, float ConvectionSpeedCoefficient, float Emissivity, float HeatToDiscFraction,
    BrakeFrictionPoint[] FrictionCurve, float NominalFriction, float MaxTemperatureC)
{
    internal bool IsValid => DiscMassKg > 0f && SpecificHeatJPerKgK > 0f && CoolingAreaM2 > 0f &&
        ConvectionBaseWPerM2K is >= 0f and <= 200f && ConvectionSpeedCoefficient is >= 0f and <= 100f &&
        Emissivity is >= 0f and <= 1f && HeatToDiscFraction is >= 0f and <= 1f &&
        NominalFriction is > 0f and <= 1f && MaxTemperatureC is > 0f and <= 3000f &&
        FrictionCurve is { Length: > 0 } && IsValidFrictionCurve(FrictionCurve);

    private static bool IsValidFrictionCurve(BrakeFrictionPoint[] curve)
    {
        float previous = float.NegativeInfinity;
        foreach (BrakeFrictionPoint point in curve)
        {
            if (!(point.TemperatureC > previous) || !(point.Coefficient is > 0f and <= 1f)) return false;
            previous = point.TemperatureC;
        }
        return true;
    }
}

/// <summary>Thermal model of both brake discs (plan 112, contrat freins), present only with <c>brakes.thermal</c>.</summary>
public readonly record struct BrakeThermalSpecs(BrakeDiscThermalSpecs Front, BrakeDiscThermalSpecs Rear)
{
    internal bool IsValid => Front.IsValid && Rear.IsValid;
}
