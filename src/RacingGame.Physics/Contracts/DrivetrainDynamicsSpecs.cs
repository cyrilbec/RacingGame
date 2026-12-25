using System.Text.Json.Serialization;

namespace RacingGame.Physics.Contracts;

public sealed record ClutchDynamicsSpecs
{
    public float BitePedalPosition { get; set; } = 0.62f;
    public float EngagementExponent { get; set; } = 1.4f;
    public float StaticCapacityNm { get; set; } = 580f;
    public float DynamicCapacityRatio { get; set; } = 0.82f;
    public float HeatCapacityJPerC { get; set; } = 800f;
    public float CoolingTimeSeconds { get; set; } = 65f;
    public float FadeStartC { get; set; } = 110f;
    public float FadeFullC { get; set; } = 270f;
    public float MinimumCapacityScale { get; set; } = 0.54f;
    public float AssistEngageSeconds { get; set; } = 0.11f;
    public float AssistReleaseSeconds { get; set; } = 0.045f;
    public float AssistIdleMarginRpm { get; set; } = 150f;
    public float AssistLaunchRpm { get; set; } = 2350f;

    [JsonIgnore]
    public bool IsValid => BitePedalPosition is > 0f and <= 1f && EngagementExponent is >= 0.25f and <= 6f &&
        StaticCapacityNm is > 0f and <= 10_000f && DynamicCapacityRatio is > 0f and <= 1f &&
        HeatCapacityJPerC is > 0f and <= 100_000f && CoolingTimeSeconds is > 0f and <= 1000f &&
        FadeStartC >= 20f && FadeFullC > FadeStartC && FadeFullC <= 1000f &&
        MinimumCapacityScale is > 0f and <= 1f && AssistEngageSeconds is > 0f and <= 5f &&
        AssistReleaseSeconds is > 0f and <= 5f && AssistIdleMarginRpm is >= 0f and <= 3000f &&
        AssistLaunchRpm is > 0f and <= 16_000f;
}

/// <summary>
/// Elasticity and lash of the driveline from the gearbox to the driven wheels, all driven wheels together, seen at the wheels.
/// Absent from the vehicle: rigid driveline.
/// </summary>
public sealed record DriveshaftSpecs
{
    /// <summary>Torsional stiffness (N·m/rad at the wheels).</summary>
    public float StiffnessNmPerRad { get; set; } = 20_000f;
    /// <summary>Torsional damping (N·m·s/rad at the wheels).</summary>
    public float DampingNmsPerRad { get; set; } = 60f;
    /// <summary>Total free play of the dogs, gears and joints (degrees at the wheels).</summary>
    public float LashDeg { get; set; } = 2f;

    [JsonIgnore]
    public bool IsValid => StiffnessNmPerRad is >= 1000f and <= 1_000_000f && DampingNmsPerRad is >= 0f and <= 10_000f && LashDeg is >= 0f and <= 15f;
}

public sealed record TorqueConverterDynamicsSpecs
{
    public float StallTorqueRatio { get; set; } = 1.9f;
    public float CouplingSpeedRatio { get; set; } = 0.86f;
    public float OverrunCouplingNmPerRadPerSec { get; set; } = 2.3f;
    public int LockupGear { get; set; } = 4;
    public float LockupEnterKph { get; set; } = 84f;
    public float LockupExitKph { get; set; } = 80f;
    public float LockupThrottle { get; set; } = 0.55f;
    public float UnlockThrottle { get; set; } = 0.72f;
    public float LockupSeconds { get; set; } = 0.42f;
    public float UnlockSeconds { get; set; } = 0.12f;
    public float LockupCapacityNm { get; set; } = 520f;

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
