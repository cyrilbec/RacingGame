using System.Numerics;
using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Contracts;

[InlineArray(96)]
public struct TireSpatialCells
{
    private Vector2 _element0;

    /// <summary>Same value in every cell; the built-in equality is invalid on an inline array.</summary>
    public readonly bool SameAs(in TireSpatialCells other)
    {
        for (int i = 0; i < 96; i++)
            if (this[i] != other[i]) return false;
        return true;
    }

    public override readonly bool Equals(object? obj)
    {
        if (obj is not TireSpatialCells other) return false;
        for (int i = 0; i < 96; i++)
            if (this[i] != other[i]) return false;
        return true;
    }

    public override readonly int GetHashCode()
    {
        HashCode hash = new();
        for (int i = 0; i < 96; i++) hash.Add(this[i]);
        return hash.ToHashCode();
    }
}

/// <summary>Compact render-facing state. Position uses metres and orientation is a unit quaternion.</summary>
public struct VehicleRenderSnapshot
{
    public ActiveAeroState ActiveAero;
    public long SimulationTick;
    public double SimulationTimeSeconds;
    public Vector3 PositionMeters;
    public Quaternion Orientation;
    public Vector3 LinearVelocityMps;
    public Vector3 AngularVelocityRadPerSec;
    public float SteeringAngleRad;
    public float EngineRpm;
    public int Gear;
    public RacingGame.Physics.Dashboard.DashboardSignals Dashboard;
    /// <summary>Current centre of mass from the axle midpoint (X forward, Y left, Z up), which follows the fuel level.</summary>
    public Vector3 CenterOfMassFromAxleMidpointMeters;
    public GearChangeTelemetry? GearChange;
    /// <summary>One-tick event for render/audio adapters.</summary>
    public bool IsBackfireTriggered;
    public bool IsBrakeLightOn;
    public float BrakeDiscTempFrontLeftC;
    public float BrakeDiscTempFrontRightC;
    public float BrakeDiscTempRearLeftC;
    public float BrakeDiscTempRearRightC;
    public float TireTempFrontLeftC;
    public float TireTempFrontRightC;
    public float TireTempRearLeftC;
    public float TireTempRearRightC;
    public Vector4 TireWear01;
    /// <summary>Radial tire deflection in metres, ordered front-left, front-right, rear-left, rear-right.</summary>
    public Vector4 TireDeflectionMeters;
    public bool HasTireDeflection;
    /// <summary>Model-independent tire geometry in the wheel frame, ordered front-left, front-right, rear-left, rear-right.</summary>
    public TireDeformationSet TireDeformations;
    public bool HasTireDeformations;
    /// <summary>Flat-spot depth in millimetres, ordered front-left, front-right, rear-left, rear-right; null when unpublished.</summary>
    public Vector4? TireFlatSpotDepthMm;
    /// <summary>Cumulative tyre emissions, ordered front-left, front-right, rear-left, rear-right.</summary>
    public TireEmissionSet TireEmissions;
    public bool HasTireEmissions;
    public Vector4 TirePressureBar;
    /// <summary>Front min/max then rear min/max of the configured grip window.</summary>
    public Vector4 TireOptimalTemperatureC;
    /// <summary>Carcass (bulk) temperature in °C, ordered front-left, front-right, rear-left, rear-right.</summary>
    public Vector4 TireBulkTemperatureC;
    /// <summary>Inner gas temperature in °C, ordered front-left, front-right, rear-left, rear-right.</summary>
    public Vector4 TireGasTemperatureC;
    public TireSpatialCells TireCells;
    public bool HasTireSpatialCells;
    /// <summary>True when signed rolling speeds are available, including when the wheels are stopped.</summary>
    public bool HasWheelAngularSpeeds;
    public float WheelAngularSpeedFrontLeftRadPerSec;
    public float WheelAngularSpeedFrontRightRadPerSec;
    public float WheelAngularSpeedRearLeftRadPerSec;
    public float WheelAngularSpeedRearRightRadPerSec;

    /// <summary>Suspension compression in metres, clamped by the vehicle's suspension travel.</summary>
    public float SuspensionCompressionFrontLeftMeters;
    public float SuspensionCompressionFrontRightMeters;
    public float SuspensionCompressionRearLeftMeters;
    public float SuspensionCompressionRearRightMeters;

    /// <summary>Absolute longitudinal tire slip ratio; zero is rolling without slip.</summary>
    public float TireSlipRatioFrontLeft;
    public float TireSlipRatioFrontRight;
    public float TireSlipRatioRearLeft;
    public float TireSlipRatioRearRight;

    /// <summary>Pose of the four suspension corners for the suspension hub drawing; read-only, not used by the solver.</summary>
    public SuspensionHubSnapshot SuspensionHub;
    public bool HasSuspensionHub;

    /// <summary>Damage state; published only when <see cref="HasDamage"/>.</summary>
    public DamageState Damage;
    public bool HasDamage;

    public Vector4? WheelSteeringAnglesRad;
    public Vector4? WheelCamberAnglesRad;
    public ForceFeedbackOutput? ForceFeedback;
    /// <summary>Push-to-pass quota and hybrid energy; null when the vehicle has neither an <c>engine.pushToPass</c> nor an <c>engine.hybrid</c> block.</summary>
    public PowertrainPresentation? Powertrain;
}

/// <summary>Powertrain outputs read by the HUD, the dashboard and the sound without feedback on the solver (plan 112).</summary>
public readonly record struct PowertrainPresentation(
    bool PushToPassPresent, bool PushToPassActive, bool HybridPresent,
    float PushToPassRemainingSeconds, float PushToPassCooldownSeconds,
    float HybridEnergyKj, float HybridEnergy01, float HybridPowerKw)
{
    /// <summary>Same blend for the continuous values, the newer state for the flags.</summary>
    public static PowertrainPresentation Lerp(in PowertrainPresentation a, in PowertrainPresentation b, float t) => b with
    {
        PushToPassRemainingSeconds = float.Lerp(a.PushToPassRemainingSeconds, b.PushToPassRemainingSeconds, t),
        PushToPassCooldownSeconds = float.Lerp(a.PushToPassCooldownSeconds, b.PushToPassCooldownSeconds, t),
        HybridEnergyKj = float.Lerp(a.HybridEnergyKj, b.HybridEnergyKj, t),
        HybridEnergy01 = float.Lerp(a.HybridEnergy01, b.HybridEnergy01, t),
        HybridPowerKw = float.Lerp(a.HybridPowerKw, b.HybridPowerKw, t)
    };
}
