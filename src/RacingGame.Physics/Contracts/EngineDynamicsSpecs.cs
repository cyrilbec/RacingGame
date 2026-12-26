using System.Text.Json.Serialization;

namespace RacingGame.Physics.Contracts;

public sealed record EngineDynamicsSpecs
{
    public float InertiaKgM2 { get; set; } = 0.42f;
    public float IdleControlTorqueNm { get; set; } = 140f;
    public float StallRpm { get; set; } = 450f;
    public float EngineBrakeNmAtIdle { get; set; } = 20f;
    public float EngineBrakeNmAtRedline { get; set; } = 44f;
    public float ThrottleExponent { get; set; } = 1.12f;
    /// <summary>
    /// Time constant with which the cylinders get their full charge back once the throttle reopens after a fuel cut, in s: residual gas
    /// and wall film make the first cycles weaker. 0: full torque at once. Default 0.
    /// </summary>
    public float ChargeRecoverySeconds { get; set; }
    /// <summary>Part of the full torque that the very first cycles give back, in [0, 1]; the rest follows <see cref="ChargeRecoverySeconds"/>. Default 0.</summary>
    public float ChargeFloor { get; set; }
    /// <summary>Time constant with which the charge fades on a closed throttle above idle (overrun fuel cut), in s. Default 0.1.</summary>
    public float ChargeDecaySeconds { get; set; } = 0.1f;

    internal bool IsValid(float idleRpm) =>
        InertiaKgM2 is >= 0.02f and <= 4f &&
        IdleControlTorqueNm is > 0f and <= 600f &&
        StallRpm >= 100f && StallRpm < idleRpm &&
        EngineBrakeNmAtIdle is > 0f and <= 200f &&
        EngineBrakeNmAtRedline >= EngineBrakeNmAtIdle && EngineBrakeNmAtRedline <= 500f &&
        ThrottleExponent is >= 0.4f and <= 4f &&
        ChargeRecoverySeconds is >= 0f and <= 1f && ChargeDecaySeconds is >= 0.005f and <= 1f &&
        ChargeFloor is >= 0f and <= 1f;
}

/// <summary>
/// Cylinders of a four-stroke engine: the mean torque of the maps is delivered firing by firing, with the gas compression.
/// Absent from the vehicle: mean torque only.
/// </summary>
public sealed record EngineCylindersSpecs
{
    public int Count { get; set; } = 6;
    /// <summary>Crank angles of the firings, in firing order, from 0 (degrees, below 720); null: evenly spaced.</summary>
    public float[]? FiringAnglesDeg { get; set; }
    public float CompressionRatio { get; set; } = 12f;
    /// <summary>Largest fixed torque difference between a cylinder and the mean one (filling, mixture).</summary>
    public float CylinderSpreadFraction { get; set; } = 0.02f;
    /// <summary>Cycle-to-cycle standard deviation of the torque of a firing, at idle and at full load.</summary>
    public float IdleVariabilityFraction { get; set; } = 0.08f;
    public float FullLoadVariabilityFraction { get; set; } = 0.015f;
    /// <summary>Defects under trial, set by the engine simulator only; null in the game, whose torque is then unchanged to the bit.</summary>
    [JsonIgnore]
    public EngineIrregularitySpecs? Irregularity { get; set; }
    /// <summary>Engine displacement, copied from <c>engine.displacementLiters</c>.</summary>
    [JsonIgnore]
    public float DisplacementLiters { get; set; }

    [JsonIgnore]
    public bool IsValid => Count is >= 1 and <= 16 && DisplacementLiters is > 0f and <= 15f && CompressionRatio is >= 6f and <= 20f &&
        CylinderSpreadFraction is >= 0f and <= 0.3f && IdleVariabilityFraction is >= 0f and <= 0.3f &&
        FullLoadVariabilityFraction is >= 0f and <= 0.3f && AnglesAreValid();

    private bool AnglesAreValid()
    {
        if (FiringAnglesDeg is not { } angles) return true;
        if (angles.Length != Count || angles[0] != 0f) return false;
        for (int i = 1; i < angles.Length; i++) if (!(angles[i] > angles[i - 1] && angles[i] < 720f)) return false;
        return true;
    }
}

/// <summary>
/// What keeps two firings from being alike, each from 0 (absent) to 3; 1 is the estimated size of a sound engine. Read at every firing:
/// the values may change while the engine runs.
/// </summary>
public sealed class EngineIrregularitySpecs
{
    /// <summary>Burning faster or slower from one cycle to the next: the torque and the exhaust pressure both change.</summary>
    public float Burn { get; set; }
    /// <summary>A cylinder weakens for about half a second, then comes back.</summary>
    public float Drift { get; set; }
    /// <summary>Weak firings when the throttle opens at once and after a cut; a last charge may still burn in a cut.</summary>
    public float Transients { get; set; }
}

public readonly record struct EngineLimiterSpecs(
    float SoftRpm, float CutRpm, float ResumeRpm, float MinimumCutSeconds, float RecoverySeconds)
{
    public const float ProgressiveReduction = 0.50f;

    internal static EngineLimiterSpecs FromRedline(float redline) =>
        new(redline * 0.973f, redline, redline * 0.951f, 0.025f, 0.040f);

    internal bool IsValid(float idle, float redline) =>
        ResumeRpm > idle && ResumeRpm < SoftRpm && SoftRpm < CutRpm &&
        CutRpm <= redline * 1.10f && SoftRpm >= redline * 0.80f &&
        MinimumCutSeconds is > 0f and <= 1f && RecoverySeconds is > 0f and <= 1f;
}

public enum EngineLimiterState : byte { Ready, Limiting, Cut, Recovering }

[Flags]
public enum CombustionCutCause : byte { None = 0, Limiter = 1, Shift = 2, EngineStopped = 4, FuelStarvation = 8 }

public readonly record struct EngineTelemetry(
    bool Running, EngineLimiterState LimiterState, CombustionCutCause CutCause,
    float RequestedCombustionTorqueNm, float AppliedCombustionTorqueNm, float NetTorqueNm,
    float BoostAbsoluteBar, bool MechanicalOverrev);

/// <summary>Engine friction and pumping (plan 112, contrat moteur). FMEP = A + C·c_m + D·c_m² (bar), c_m = 2·stroke·rpm/60 (m/s).
/// Present only when the manifest declares <c>engine.friction</c>; the displacement comes from <c>engine.displacementLiters</c>.</summary>
public readonly record struct EngineFrictionSpecs(
    float FmepConstantBar, float FmepPerPistonSpeedBar, float FmepPerPistonSpeedSquaredBar,
    float PmepClosedThrottleBar, float StrokeMm, float DisplacementLiters)
{
    internal bool IsValid =>
        FmepConstantBar is >= 0f and <= 5f &&
        FmepPerPistonSpeedBar is >= 0f and <= 0.5f &&
        FmepPerPistonSpeedSquaredBar is >= 0f and <= 0.02f &&
        PmepClosedThrottleBar is >= 0f and <= 1f &&
        StrokeMm is >= 20f and <= 150f &&
        DisplacementLiters is > 0f and <= 15f;
}
