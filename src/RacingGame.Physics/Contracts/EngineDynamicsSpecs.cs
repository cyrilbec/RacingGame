namespace RacingGame.Physics.Contracts;

public sealed record EngineDynamicsSpecs
{
    public float InertiaKgM2 { get; init; } = 0.42f;
    public float IdleControlTorqueNm { get; init; } = 140f;
    public float StallRpm { get; init; } = 450f;
    public float EngineBrakeNmAtIdle { get; init; } = 20f;
    public float EngineBrakeNmAtRedline { get; init; } = 44f;
    public float ThrottleExponent { get; init; } = 1.12f;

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
    public float EventsPerRevolution { get; init; } = 1f;
    public float PeriodicAmplitudeFraction { get; init; } = 0.025f;
    public float CycleVariabilityFraction { get; init; } = 0.005f;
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
