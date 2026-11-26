using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Anti-lock brakes: each wheel's brake pressure is released while its braking slip ratio exceeds the
/// target, then reapplied. Rates are fractions of full pressure per second. With <paramref name="Cycle"/> the pressure
/// follows a per-wheel dump / hold / stepped reapply modulator instead of the continuous integrator.</summary>
public readonly record struct AbsSpecs(float TargetSlipRatio, float ReleaseRatePerSecond, float ApplyRatePerSecond,
    float MinimumSpeedMps, AbsCycleSpecs? Cycle = null)
{
    internal bool IsValid => TargetSlipRatio is > 0f and < 1f && ReleaseRatePerSecond is > 0f and <= 1000f &&
        ApplyRatePerSecond is > 0f and <= 1000f && MinimumSpeedMps is >= 0f and <= 30f && (Cycle?.IsValid ?? true);
}

/// <summary>Cycling ABS modulator. Dump (release rate x level rate scale) until the slip is back under
/// <paramref name="RecoverySlipFraction"/> x target, hold for <paramref name="HoldSeconds"/>, then reapply in steps of
/// <paramref name="ReapplyStepFraction"/> every <paramref name="ReapplyStepSeconds"/> (divided by the level rate scale). The dump floor is <paramref name="MinimumPressure"/> at the lowest level and
/// <paramref name="MinimumPressureAtHighestLevel"/> (same value when null) at the highest, so high levels cycle shallower; a dump stuck on that floor for <paramref name="FloorRelaxSeconds"/> goes down to
/// <paramref name="MinimumPressure"/> (low-grip surfaces).</summary>
public readonly record struct AbsCycleSpecs(float HoldSeconds = 0.012f, float ReapplyStepFraction = 0.12f,
    float ReapplyStepSeconds = 0.010f, float RecoverySlipFraction = 0.6f, float MinimumPressure = 0.05f,
    float? MinimumPressureAtHighestLevel = null, float FloorRelaxSeconds = 0.025f)
{
    internal bool IsValid => HoldSeconds is >= 0f and <= 0.1f && ReapplyStepFraction is >= 0.01f and <= 1f &&
        ReapplyStepSeconds is >= 0.002f and <= 0.1f && RecoverySlipFraction is >= 0.1f and <= 1f &&
        MinimumPressure is >= 0f and <= 0.9f && (MinimumPressureAtHighestLevel is null or >= 0f and <= 0.9f) &&
        FloorRelaxSeconds is >= 0.005f and <= 0.5f;
}

/// <summary>Phase of one wheel's ABS modulator.</summary>
public enum AbsPhase { Apply = 0, Dump = 1, Hold = 2, Reapply = 3 }

/// <summary>Published state of the cycling ABS modulator per wheel (FL, FR, RL, RR); all zero when idle or absent.</summary>
public struct AbsModulatorTelemetry
{
    /// <summary><see cref="AbsPhase"/> per wheel, as a number.</summary>
    public Vector4 Phase;
    /// <summary>Cumulative number of dump starts per wheel since the last reset.</summary>
    public Vector4 CycleCount;
    /// <summary>Simulation time of the last dump start per wheel, in seconds; negative before the first one.</summary>
    public Vector4 LastDumpStartSeconds;
    /// <summary>Depth of the cycle in progress or last completed, 1 - lowest pressure reached.</summary>
    public Vector4 CycleDepth;
    /// <summary>Brake torque removed by the ABS per wheel, in N.m: brake x maximum torque x (1 - pressure).</summary>
    public Vector4 RemovedBrakeTorqueNm;
}

/// <summary>Traction control: engine torque demand is cut while the driven wheels' drive slip ratio exceeds the
/// target, then restored. Rates are fractions of full demand per second; the cut never goes below the floor.</summary>
public readonly record struct TractionControlSpecs(float TargetSlipRatio, float CutRatePerSecond, float RecoveryRatePerSecond,
    float MinimumTorqueFraction)
{
    internal bool IsValid => TargetSlipRatio is > 0f and < 1f && CutRatePerSecond is > 0f and <= 1000f &&
        RecoveryRatePerSecond is > 0f and <= 1000f && MinimumTorqueFraction is >= 0f and < 1f;
}
