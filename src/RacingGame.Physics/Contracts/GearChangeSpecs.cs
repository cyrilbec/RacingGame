using System.Text.Json.Serialization;

namespace RacingGame.Physics.Contracts;

public enum GearboxKind { Synchronized, Dog, Planetary }

public readonly record struct GearChangeSpecs(
    GearboxKind Kind, float TorqueReductionSeconds, float SynchronizationSeconds,
    float EngagementSeconds, float TorqueRecoverySeconds, float ManualMatchToleranceRpm, float BlipThrottle)
{
    /// <summary>Control constants of the gear change (<c>shiftDynamics.tuning</c>); absent = the defaults of <see cref="GearShiftTuning"/>. Internal: outside the public fingerprint of the manifests.</summary>
    [JsonInclude] internal GearShiftTuning? Tuning { get; init; }

    internal GearShiftTuning Tune => Tuning ?? new GearShiftTuning();

    public bool IsValid => Enum.IsDefined(Kind) && IsDuration(TorqueReductionSeconds) &&
        IsDuration(SynchronizationSeconds) && IsDuration(EngagementSeconds) && IsDuration(TorqueRecoverySeconds) &&
        ManualMatchToleranceRpm is > 0f and <= 4000f && BlipThrottle is >= 0f and <= 1f && Tune.IsValid;

    internal static GearChangeSpecs FromTransmission(float converterStallRpm, float shiftCutSeconds) =>
        converterStallRpm > 0f ? new(GearboxKind.Planetary, .05f, .10f, .04f, .16f, 500f, 0f) :
        shiftCutSeconds > 0f ? new(GearboxKind.Dog, .015f, MathF.Max(.01f, shiftCutSeconds - .015f), .015f, .07f, 500f, .85f) :
        new(GearboxKind.Synchronized, .04f, .11f, .025f, .12f, 400f, 0f);

    private static bool IsDuration(float value) => value is > 0f and <= 2f;
}

/// <summary>
/// Control constants of the gear change that do not depend on the gearbox kind (<c>shiftDynamics.tuning</c>). Every member is
/// optional in the manifest; the defaults are the values the model always used.
/// </summary>
internal record struct GearShiftTuning
{
    public GearShiftTuning() { }

    /// <summary>Speed excess of the engine over the target input shaft, in rpm, from which the torque recovery is limited and held. Default 180.</summary>
    public float RecoveryExcessOnsetRpm { get; set; } = 180f;
    /// <summary>Speed excess above the onset, in rpm, over which the recovery limitation reaches its full reduction. Default 720.</summary>
    public float RecoveryExcessSpanRpm { get; set; } = 720f;
    /// <summary>Fraction of the torque removed from the recovery at full excess (0 to 1). Default 0.84.</summary>
    public float RecoveryExcessReduction { get; set; } = 0.84f;
    /// <summary>Longest wait, in s, beyond the recovery time before the recovery ends although the speed excess persists. Default 0.33.</summary>
    public float RecoveryExcessTimeoutSeconds { get; set; } = 0.33f;
    /// <summary>Longest wait, in s, beyond the synchronization time for a dog downshift blip to match the speed. Default 0.10.</summary>
    public float BlipSettleSeconds { get; set; } = 0.10f;
    /// <summary>Margin, in rpm, added to the target input speed by the downshift blip. Default 80.</summary>
    public float BlipTargetMarginRpm { get; set; } = 80f;
    /// <summary>Speed gap, in rpm, that opens the blip fully. Default 600.</summary>
    public float BlipSpanRpm { get; set; } = 600f;
    /// <summary>Constant part of the speed tolerance of the engagement with the clutch open, in rpm. Default 200.</summary>
    public float MatchToleranceBaseRpm { get; set; } = 200f;
    /// <summary>Part of the tolerance proportional to the target input speed (dimensionless). Default 0.13.</summary>
    public float MatchToleranceFraction { get; set; } = 0.13f;
    /// <summary>Torque limit of the synchronizer, in N·m. Default 70.</summary>
    public float SynchronizerTorqueLimitNm { get; set; } = 70f;

    internal bool IsValid => InRange(RecoveryExcessOnsetRpm, 0f, 5000f) && RecoveryExcessSpanRpm is > 0f and <= 10000f &&
        InRange(RecoveryExcessReduction, 0f, 1f) && InRange(RecoveryExcessTimeoutSeconds, 0f, 2f) &&
        InRange(BlipSettleSeconds, 0f, 2f) && InRange(BlipTargetMarginRpm, 0f, 2000f) && BlipSpanRpm is > 0f and <= 10000f &&
        InRange(MatchToleranceBaseRpm, 0f, 4000f) && InRange(MatchToleranceFraction, 0f, 1f) &&
        InRange(SynchronizerTorqueLimitNm, 0f, 1000f);

    private static bool InRange(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
}

public enum GearShiftPhase { Idle, TorqueReduction, Synchronization, Engagement, TorqueRecovery }

public enum GearEngagementRefusal { None, ClutchOrRevMatch, Overrev, ReverseSpeed }

public readonly record struct GearChangeTelemetry(
    int RequestedGear, int EngagedGear, GearShiftPhase Phase, GearEngagementRefusal Refusal,
    float DrivenWheelSpeedRadPerSec, float TargetInputRpm);
