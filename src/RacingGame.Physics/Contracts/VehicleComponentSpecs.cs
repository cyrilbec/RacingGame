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
    public PneumaticTrailSpec? PneumaticTrail { get; init; }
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
        PneumaticTrail is not { IsValid: false } && (StaticGripMultiplier == 0f || StaticGripMultiplier is >= 1f and <= 2f) &&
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

/// <summary>Pneumatic trail of the brush model. At zero slip the trail equals NominalMeters × (Fz/Fz0)^LoadExponent
/// (a third of the patch half-length for a parabolic pressure). It shrinks as the sliding zone grows with the
/// combined saturation λ, evaluated at λ^DecayExponent (1 = rigid brush; higher values model carcass compliance
/// that keeps the trail longer), and tends to SlidingTrailFraction × nominal once the patch slides.</summary>
public readonly record struct PneumaticTrailSpec(float NominalMeters, float LoadExponent = 0f,
    float DecayExponent = 1f, float SlidingTrailFraction = 0f)
{
    internal bool IsValid => NominalMeters is > 0f and <= 0.25f && LoadExponent is >= 0f and <= 1f &&
        DecayExponent is >= 0.5f and <= 4f && SlidingTrailFraction is >= -0.5f and <= 0f;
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
    float AxleSpeedDifferenceSensitivity, RampLimitedSlipSpecs? RampLsd = null)
{
    internal bool HasValidPreload => float.IsFinite(PreloadNm) && PreloadNm >= 0f;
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

    internal bool IsValid(float redline) =>
        DisplacementLiters is >= 0f and <= 15f && RestrictorDiameterMm is >= 0f and <= 120f &&
        (MaximumBoostAbsoluteBar == 0f || MaximumBoostAbsoluteBar is >= 1f and <= 6f) &&
        TurboSpoolTimeSeconds is >= 0f and <= 10f && BoostFallTimeSeconds is >= 0f and <= 10f &&
        AntiLagBoostRetentionPercent is >= 0f and <= 1f && AntiLagEngineBrakingScale is >= 0f and <= 1f &&
        ShiftIgnitionCutSeconds is >= 0f and <= 1f && MaximumPowerKw is >= 0f and <= 2500f &&
        (BoostStartRpm == 0f && FullBoostRpm == 0f ||
         BoostStartRpm > 0f && BoostStartRpm < FullBoostRpm && FullBoostRpm <= redline) &&
        RestrictorStartRpm >= 0f && RestrictorStartRpm < redline &&
        RestrictorLossAtRedline is >= 0f and < 0.65f &&
        (RestrictorDiameterMm > 0f || RestrictorStartRpm == 0f && RestrictorLossAtRedline == 0f);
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

    /// <summary>Damper force for a compression speed (N, positive in compression), four-slope law.</summary>
    internal float KneeForce(float compressionRate)
    {
        float speed = MathF.Abs(compressionRate);
        float low = compressionRate < 0f ? ReboundNsPerMeter : SlowCompressionNsPerMeter;
        float high = compressionRate < 0f ? ReboundFastNsPerMeter : FastCompressionNsPerMeter;
        return MathF.Sign(compressionRate) * (low * MathF.Min(speed, KneeSpeedMetersPerSecond) + high * MathF.Max(0f, speed - KneeSpeedMetersPerSecond));
    }
}

/// <summary>Spring, damper and anti-roll bar settings shared by the two wheels on one axle.</summary>
public readonly record struct AxleSuspensionSpecs(
    float TravelMeters, float SpringRateNPerMeter, float DampingNsPerMeter,
    HydraulicDamperSpecs HydraulicDampers, float AntiRollRateNPerMeter = 0f, SuspensionKinematicsSpecs? Kinematics = null)
{
    internal bool IsValid => float.IsFinite(TravelMeters) && TravelMeters > 0f &&
        float.IsFinite(SpringRateNPerMeter) && SpringRateNPerMeter > 0f &&
        float.IsFinite(DampingNsPerMeter) && DampingNsPerMeter >= 0f &&
        float.IsFinite(AntiRollRateNPerMeter) && AntiRollRateNPerMeter >= 0f;

    public float EstimateStaticCompressionMeters(float wheelLoadNewtons)
    {
        float low = 0f;
        float high = TravelMeters;
        for (int i = 0; i < 16; i++)
        {
            float middle = (low + high) * 0.5f;
            if (GetSpringForce(middle) < wheelLoadNewtons) low = middle;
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
