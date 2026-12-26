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
    /// <summary>Longest wait, in s, beyond the synchronization time for a dog downshift blip to match the speed. Default 0.25.</summary>
    public float BlipSettleSeconds { get; set; } = 0.25f;
    /// <summary>Margin, in rpm, added to the target input speed by the downshift blip. Default 150.</summary>
    public float BlipTargetMarginRpm { get; set; } = 150f;
    /// <summary>Part of the target input speed added to that margin (dimensionless). Default 0.</summary>
    public float BlipTargetMarginFraction { get; set; }
    /// <summary>Speed gap, in rpm, that opens the blip fully. Default 800.</summary>
    public float BlipSpanRpm { get; set; } = 800f;
    /// <summary>
    /// Engine speed still missing, in rpm, under which the blip has matched the target and the dogs may engage. Default 200.
    /// </summary>
    public float BlipMatchToleranceRpm { get; set; } = 200f;
    /// <summary>Part of the target input speed added to that tolerance (dimensionless). Default 0.</summary>
    public float BlipMatchToleranceFraction { get; set; }
    /// <summary>
    /// Time constant of the engine speed the blip controller reads, in s: a real controller sees the speed late, so the faster the engine
    /// climbs the further it goes past the target. Default 0, no delay.
    /// </summary>
    public float BlipSensorSeconds { get; set; }
    /// <summary>
    /// Part of the torque the controller removes by retarding the ignition during the blip when the engine reaches its cut speed (0 to 1),
    /// throttle open: a lightly loaded engine would otherwise shoot past the target near the limiter. Default 0.
    /// </summary>
    public float BlipRetardFraction { get; set; }
    /// <summary>Engine speed, as a part of the cut speed, from which that retard grows (0 to below 1). Default 0.5.</summary>
    public float BlipRetardOnsetFraction { get; set; } = 0.5f;
    /// <summary>Time constant of the throttle plate that opens for the blip, in s. Default 0.05.</summary>
    public float BlipOpenSeconds { get; set; } = 0.05f;
    /// <summary>Time constant of the throttle plate that closes after the blip, in s. Default 0.012.</summary>
    public float BlipCloseSeconds { get; set; } = 0.012f;
    /// <summary>
    /// Time constant of the clutch actuator that closes after a forward shift, in s; its capacity follows the square of its travel. 0: no
    /// actuator, clutch and torque return together over the recovery. With an actuator the throttle plate, not the ignition, takes the
    /// torque away and gives it back, with <see cref="BlipCloseSeconds"/> and <see cref="BlipOpenSeconds"/>. Default 0.
    /// </summary>
    public float ClutchCloseSeconds { get; set; }
    /// <summary>Time constant of the clutch actuator that opens for a forward shift, in s. Default 0.004.</summary>
    public float ClutchOpenSeconds { get; set; } = 0.004f;

    /// <summary>
    /// With an actuator: time, in s, from the start of the synchronization to the dogs engaging the new gear, clutch still open. The
    /// synchronization and engagement times then only hold the clutch open. Default 0.
    /// </summary>
    public float DogEngageSeconds { get; set; }

    internal readonly bool HasActuators => ClutchCloseSeconds > 0f;
    /// <summary>Constant part of the speed tolerance of the engagement with the clutch open, in rpm. Default 200.</summary>
    public float MatchToleranceBaseRpm { get; set; } = 200f;
    /// <summary>Part of the tolerance proportional to the target input speed (dimensionless). Default 0.13.</summary>
    public float MatchToleranceFraction { get; set; } = 0.13f;
    /// <summary>Torque limit of the synchronizer, in N·m. Default 70.</summary>
    public float SynchronizerTorqueLimitNm { get; set; } = 70f;

    internal bool IsValid => InRange(RecoveryExcessOnsetRpm, 0f, 5000f) && RecoveryExcessSpanRpm is > 0f and <= 10000f &&
        InRange(RecoveryExcessReduction, 0f, 1f) && InRange(RecoveryExcessTimeoutSeconds, 0f, 2f) &&
        InRange(BlipSettleSeconds, 0f, 2f) && InRange(BlipTargetMarginRpm, 0f, 2000f) && BlipSpanRpm is > 0f and <= 10000f &&
        InRange(BlipMatchToleranceRpm, 0f, 4000f) && InRange(BlipTargetMarginFraction, 0f, 0.5f) &&
        InRange(BlipMatchToleranceFraction, 0f, 0.5f) && InRange(BlipSensorSeconds, 0f, 0.1f) &&
        InRange(BlipRetardFraction, 0f, 1f) && InRange(BlipRetardOnsetFraction, 0f, 0.95f) && InRange(BlipOpenSeconds, 0f, 1f) && InRange(BlipCloseSeconds, 0f, 1f) &&
        InRange(ClutchCloseSeconds, 0f, 1f) && InRange(ClutchOpenSeconds, 0f, 1f) &&
        InRange(DogEngageSeconds, 0f, 1f) &&
        InRange(MatchToleranceBaseRpm, 0f, 4000f) && InRange(MatchToleranceFraction, 0f, 1f) &&
        InRange(SynchronizerTorqueLimitNm, 0f, 1000f);

    private static bool InRange(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
}

public enum GearShiftPhase { Idle, TorqueReduction, Synchronization, Engagement, TorqueRecovery }

public enum GearEngagementRefusal { None, ClutchOrRevMatch, Overrev, ReverseSpeed }

public readonly record struct GearChangeTelemetry(
    int RequestedGear, int EngagedGear, GearShiftPhase Phase, GearEngagementRefusal Refusal,
    float DrivenWheelSpeedRadPerSec, float TargetInputRpm);
