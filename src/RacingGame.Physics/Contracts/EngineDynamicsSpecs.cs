namespace RacingGame.Physics.Contracts;

public sealed record EngineDynamicsSpecs
{
    public float InertiaKgM2 { get; set; } = 0.42f;
    public float IdleControlTorqueNm { get; set; } = 140f;
    public float StallRpm { get; set; } = 450f;
    public float EngineBrakeNmAtIdle { get; set; } = 20f;
    public float EngineBrakeNmAtRedline { get; set; } = 44f;
    public float ThrottleExponent { get; set; } = 1.12f;

    internal bool IsValid(float idleRpm) =>
        InertiaKgM2 is >= 0.02f and <= 4f &&
        IdleControlTorqueNm is > 0f and <= 600f &&
        StallRpm >= 100f && StallRpm < idleRpm &&
        EngineBrakeNmAtIdle is > 0f and <= 200f &&
        EngineBrakeNmAtRedline >= EngineBrakeNmAtIdle && EngineBrakeNmAtRedline <= 500f &&
        ThrottleExponent is >= 0.4f and <= 4f;
}

/// <summary>Optional combustion torque modulation near idle. Frequency is combustion events per crank revolution.</summary>
public sealed record IdleCombustionFluctuationSpecs
{
    public float EventsPerRevolution { get; set; } = 1f;
    public float PeriodicAmplitudeFraction { get; set; } = 0.025f;
    public float CycleVariabilityFraction { get; set; } = 0.005f;
    internal bool IsValid => EventsPerRevolution is >= 0.25f and <= 8f &&
        PeriodicAmplitudeFraction is >= 0f and <= 0.15f && CycleVariabilityFraction is >= 0f and <= 0.05f;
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
