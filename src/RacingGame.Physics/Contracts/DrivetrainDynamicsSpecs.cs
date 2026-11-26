using System.Text.Json.Serialization;

namespace RacingGame.Physics.Contracts;

public sealed record ClutchDynamicsSpecs
{
    public float BitePedalPosition { get; init; } = 0.62f;
    public float EngagementExponent { get; init; } = 1.4f;
    public float StaticCapacityNm { get; init; } = 580f;
    public float DynamicCapacityRatio { get; init; } = 0.82f;
    public float HeatCapacityJPerC { get; init; } = 800f;
    public float CoolingTimeSeconds { get; init; } = 65f;
    public float FadeStartC { get; init; } = 110f;
    public float FadeFullC { get; init; } = 270f;
    public float MinimumCapacityScale { get; init; } = 0.54f;
    public float AssistEngageSeconds { get; init; } = 0.11f;
    public float AssistReleaseSeconds { get; init; } = 0.045f;
    public float AssistIdleMarginRpm { get; init; } = 150f;
    public float AssistLaunchRpm { get; init; } = 2350f;

    [JsonIgnore]
    public bool IsValid => BitePedalPosition is > 0f and <= 1f && EngagementExponent is >= 0.25f and <= 6f &&
        StaticCapacityNm is > 0f and <= 10_000f && DynamicCapacityRatio is > 0f and <= 1f &&
        HeatCapacityJPerC is > 0f and <= 100_000f && CoolingTimeSeconds is > 0f and <= 1000f &&
        FadeStartC >= 20f && FadeFullC > FadeStartC && FadeFullC <= 1000f &&
        MinimumCapacityScale is > 0f and <= 1f && AssistEngageSeconds is > 0f and <= 5f &&
        AssistReleaseSeconds is > 0f and <= 5f && AssistIdleMarginRpm is >= 0f and <= 3000f &&
        AssistLaunchRpm is > 0f and <= 16_000f;
}

public sealed record TorqueConverterDynamicsSpecs
{
    public float StallTorqueRatio { get; init; } = 1.9f;
    public float CouplingSpeedRatio { get; init; } = 0.86f;
    public float OverrunCouplingNmPerRadPerSec { get; init; } = 2.3f;
    public int LockupGear { get; init; } = 4;
    public float LockupEnterKph { get; init; } = 84f;
    public float LockupExitKph { get; init; } = 80f;
    public float LockupThrottle { get; init; } = 0.55f;
    public float UnlockThrottle { get; init; } = 0.72f;
    public float LockupSeconds { get; init; } = 0.42f;
    public float UnlockSeconds { get; init; } = 0.12f;
    public float LockupCapacityNm { get; init; } = 520f;

    [JsonIgnore]
    public bool IsValid => StallTorqueRatio is >= 1f and <= 4f && CouplingSpeedRatio is >= 0.5f and < 1f &&
        OverrunCouplingNmPerRadPerSec is >= 0f and <= 100f && LockupGear > 0 &&
        LockupExitKph > 0f && LockupEnterKph > LockupExitKph && LockupEnterKph <= 300f &&
        LockupThrottle >= 0f && UnlockThrottle > LockupThrottle && UnlockThrottle <= 1f &&
        LockupSeconds is > 0f and <= 5f && UnlockSeconds is > 0f and <= 5f &&
        LockupCapacityNm is > 0f and <= 10_000f;
}

public enum ClutchState { Open, Slipping, Locked }

/// <summary>Signed input-side powertrain values; energy totals are cumulative since the last reset.</summary>
public readonly record struct DrivetrainTelemetry(
    ClutchState ClutchState, float TransmissionInputRpm, float ClutchSlipRpm, float ClutchTorqueNm,
    float ClutchTemperatureC, float ClutchEnergyJ, float ClutchCapacityNm, float ConverterSpeedRatio,
    float ConverterTorqueRatio, float ConverterLockup, float ConverterEnergyLossJ, float GearboxEnergyLossJ);
