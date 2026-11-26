namespace RacingGame.Physics.Contracts;

public enum GearboxKind { Synchronized, Dog, Planetary }

public readonly record struct GearChangeSpecs(
    GearboxKind Kind, float TorqueReductionSeconds, float SynchronizationSeconds,
    float EngagementSeconds, float TorqueRecoverySeconds, float ManualMatchToleranceRpm, float BlipThrottle)
{
    public bool IsValid => Enum.IsDefined(Kind) && IsDuration(TorqueReductionSeconds) &&
        IsDuration(SynchronizationSeconds) && IsDuration(EngagementSeconds) && IsDuration(TorqueRecoverySeconds) &&
        ManualMatchToleranceRpm is > 0f and <= 4000f && BlipThrottle is >= 0f and <= 1f;

    internal static GearChangeSpecs FromTransmission(float converterStallRpm, float shiftCutSeconds) =>
        converterStallRpm > 0f ? new(GearboxKind.Planetary, .05f, .10f, .04f, .16f, 500f, 0f) :
        shiftCutSeconds > 0f ? new(GearboxKind.Dog, .015f, MathF.Max(.01f, shiftCutSeconds - .015f), .015f, .07f, 500f, .85f) :
        new(GearboxKind.Synchronized, .04f, .11f, .025f, .12f, 400f, 0f);

    private static bool IsDuration(float value) => value is > 0f and <= 2f;
}

public enum GearShiftPhase { Idle, TorqueReduction, Synchronization, Engagement, TorqueRecovery }

public enum GearEngagementRefusal { None, ClutchOrRevMatch, Overrev, ReverseSpeed }

public readonly record struct GearChangeTelemetry(
    int RequestedGear, int EngagedGear, GearShiftPhase Phase, GearEngagementRefusal Refusal,
    float DrivenWheelSpeedRadPerSec, float TargetInputRpm);
