using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Aids;

/// <summary>Driver aids state: cycling or proportional ABS modulator per wheel, traction-control torque cut.</summary>
internal sealed class DriverAidsModel
{
    private readonly float[] _absPressure = [1f, 1f, 1f, 1f];
    // Cycling ABS modulator, per wheel. Durations are in seconds, never in steps.
    private readonly AbsPhase[] _absPhase = new AbsPhase[4];
    private readonly float[] _absPhaseTimer = new float[4];
    private readonly float[] _absStepTimer = new float[4];
    private readonly float[] _absCycleDepth = new float[4];
    private readonly float[] _absLastDumpStart = [-1f, -1f, -1f, -1f];
    private readonly int[] _absCycleCount = new int[4];
    private readonly float[] _absPreviousSlip = new float[4];
    private float _absClock;
    private readonly float[] _absSlipRate = new float[4];
    private const float AbsSlipRateFilterSeconds = 0.008f;
    private const float AbsSlipLookaheadSteps = 2.5f;

    /// <summary>Brake pressure factor of a wheel, 1 when the ABS does not act.</summary>
    public float AbsPressure(int wheel) => _absPressure[wheel];
    /// <summary>Engine torque fraction left by the traction control.</summary>
    public float TractionTorqueFraction { get; private set; } = 1f;
    public AbsPhase Phase(int wheel) => _absPhase[wheel];
    public int CycleCount(int wheel) => _absCycleCount[wheel];
    public float LastDumpStart(int wheel) => _absLastDumpStart[wheel];
    public float CycleDepth(int wheel) => _absCycleDepth[wheel];

    public void Reset()
    {
        Array.Fill(_absPressure, 1f);
        Array.Clear(_absPhase);
        Array.Clear(_absPhaseTimer);
        Array.Clear(_absStepTimer);
        Array.Clear(_absCycleDepth);
        Array.Clear(_absCycleCount);
        Array.Clear(_absPreviousSlip);
        Array.Fill(_absLastDumpStart, -1f);
        _absClock = 0f;
        TractionTorqueFraction = 1f;
    }

    internal void Save(ref StateWriter w)
    {
        w.WriteArray(_absPressure); w.WriteArray(_absPhase); w.WriteArray(_absPhaseTimer); w.WriteArray(_absStepTimer);
        w.WriteArray(_absCycleDepth); w.WriteArray(_absLastDumpStart); w.WriteArray(_absCycleCount); w.WriteArray(_absPreviousSlip);
        w.Write(_absClock); w.WriteArray(_absSlipRate); w.Write(TractionTorqueFraction);
    }

    internal void Load(ref StateReader r)
    {
        r.ReadArray(_absPressure); r.ReadArray(_absPhase); r.ReadArray(_absPhaseTimer); r.ReadArray(_absStepTimer);
        r.ReadArray(_absCycleDepth); r.ReadArray(_absLastDumpStart); r.ReadArray(_absCycleCount); r.ReadArray(_absPreviousSlip);
        _absClock = r.ReadSingle(); r.ReadArray(_absSlipRate); TractionTorqueFraction = r.ReadSingle();
    }

    /// <summary>Updates the aids from the slip of the previous step, before brake and engine torques are applied.</summary>
    public void Update(in VehicleSpecs specs, int? absLevel, int? tcLevel, float brake, float speed, ReadOnlySpan<float> slipRatios, float frontDriveShare, float dt)
    {
        _absClock += dt;
        if (specs.Abs is not null && absLevel == 0)
        {
            Array.Fill(_absPressure, 1f);
            Array.Clear(_absPhase);
        }
        else if (specs.Abs is { Cycle: { } cycle } cyclingAbs)
        {
            float slipScale = absLevel is { } level ? specs.Cockpit!.Abs!.SlipScale(level) : 1f;
            float rateScale = absLevel is { } rateLevel ? specs.Cockpit!.Abs!.RateScale(rateLevel) : 1f;
            float target = MathF.Min(0.9f, cyclingAbs.TargetSlipRatio * slipScale);
            bool active = brake > 0.02f && speed > cyclingAbs.MinimumSpeedMps;
            float floor = cycle.MinimumPressure;
            if (cycle.MinimumPressureAtHighestLevel is { } highestFloor && absLevel is { } floorLevel && specs.Cockpit!.Abs!.Levels > 1)
                floor += (highestFloor - floor) * Math.Clamp((floorLevel - 1f) / (specs.Cockpit.Abs.Levels - 1f), 0f, 1f);
            for (int wheel = 0; wheel < 4; wheel++)
                UpdateAbsCycle(wheel, active, slipRatios[wheel], target, rateScale, floor, in cyclingAbs, in cycle, dt);
        }
        else if (specs.Abs is { } abs)
        {
            // Level scales: 1 at the default level, so a fixed ABS keeps its configured behaviour.
            float slipScale = absLevel is { } level ? specs.Cockpit!.Abs!.SlipScale(level) : 1f;
            float rateScale = absLevel is { } rateLevel ? specs.Cockpit!.Abs!.RateScale(rateLevel) : 1f;
            float target = MathF.Min(0.9f, abs.TargetSlipRatio * slipScale);
            for (int wheel = 0; wheel < 4; wheel++)
            {
                float slip = slipRatios[wheel];
                bool release = brake > 0.02f && speed > abs.MinimumSpeedMps && slip < -target;
                _absPressure[wheel] = Math.Clamp(_absPressure[wheel] +
                    (release ? -abs.ReleaseRatePerSecond * rateScale : abs.ApplyRatePerSecond) * dt, 0f, 1f);
            }
        }

        if (specs.TractionControl is not null && tcLevel == 0) TractionTorqueFraction = 1f;
        else if (specs.TractionControl is { } tc)
        {
            float slipScale = tcLevel is { } level ? specs.Cockpit!.TractionControl!.SlipScale(level) : 1f;
            float cutScale = tcLevel is { } cutLevel ? specs.Cockpit!.TractionControl!.RateScale(cutLevel) : 1f;
            float target = MathF.Min(0.9f, tc.TargetSlipRatio * slipScale);
            float slip = 0f;
            if (frontDriveShare > 0f)
                slip = MathF.Max(slip, MathF.Max(slipRatios[0], slipRatios[1]));
            if (frontDriveShare < 1f)
                slip = MathF.Max(slip, MathF.Max(slipRatios[2], slipRatios[3]));
            bool cut = slip > target;
            TractionTorqueFraction = Math.Clamp(TractionTorqueFraction +
                (cut ? -tc.CutRatePerSecond * cutScale : tc.RecoveryRatePerSecond) * dt, tc.MinimumTorqueFraction, 1f);
        }
    }

    /// <summary>One wheel of the cycling modulator: dump while the slip exceeds the target, hold, then reapply in steps.</summary>
    private void UpdateAbsCycle(int wheel, bool active, float slip, float target, float rateScale, float floor, in AbsSpecs abs,
        in AbsCycleSpecs cycle, float dt)
    {
        // The slip is extrapolated a few steps ahead to cancel the sampling and actuation latency of the step, so the cycle
        // timing is nearly the same at 400 and 4 000 Hz (the extrapolation vanishes as the step shrinks).
        float measured = slip;
        slip += AbsSlipLookaheadSteps * (slip - _absPreviousSlip[wheel]);
        _absPreviousSlip[wheel] = measured;
        if (!active)
        {
            _absPressure[wheel] = 1f;
            _absPhase[wheel] = AbsPhase.Apply;
            _absPhaseTimer[wheel] = _absStepTimer[wheel] = 0f;
            return;
        }

        bool overSlip = slip < -target;
        float pressure = _absPressure[wheel];
        switch (_absPhase[wheel])
        {
            case AbsPhase.Apply:
                if (overSlip) StartAbsDump(wheel);
                else pressure = 1f;
                break;
            case AbsPhase.Dump:
                // Sitting on the level floor without the slip recovering means the surface needs more: go down to the
                // absolute floor after FloorRelaxSeconds (wet or icy grip).
                _absPhaseTimer[wheel] = pressure <= floor ? _absPhaseTimer[wheel] + dt : 0f;
                if (_absPhaseTimer[wheel] >= cycle.FloorRelaxSeconds) floor = cycle.MinimumPressure;
                pressure = MathF.Max(floor, pressure - abs.ReleaseRatePerSecond * rateScale * dt);
                _absCycleDepth[wheel] = MathF.Max(_absCycleDepth[wheel], 1f - pressure);
                if (MathF.Abs(slip) < cycle.RecoverySlipFraction * target)
                {
                    _absPhase[wheel] = AbsPhase.Hold;
                    _absPhaseTimer[wheel] = 0f;
                }
                break;
            case AbsPhase.Hold:
                _absPhaseTimer[wheel] += dt;
                if (_absPhaseTimer[wheel] >= cycle.HoldSeconds)
                {
                    _absPhase[wheel] = AbsPhase.Reapply;
                    // The first step restores pressure at the configured apply rate, the next ones at the step fraction.
                    pressure = MathF.Min(1f, pressure + abs.ApplyRatePerSecond * cycle.ReapplyStepSeconds);
                    _absStepTimer[wheel] = _absPhaseTimer[wheel] - cycle.HoldSeconds;
                }
                break;
            default:
                if (overSlip) { StartAbsDump(wheel); break; }
                float interval = cycle.ReapplyStepSeconds / MathF.Max(0.05f, rateScale);
                _absStepTimer[wheel] += dt;
                while (_absStepTimer[wheel] >= interval && pressure < 1f)
                {
                    _absStepTimer[wheel] -= interval;
                    pressure = MathF.Min(1f, pressure + cycle.ReapplyStepFraction);
                }
                if (pressure >= 1f)
                {
                    pressure = 1f;
                    _absPhase[wheel] = AbsPhase.Apply;
                }
                break;
        }
        _absPressure[wheel] = pressure;
    }

    private void StartAbsDump(int wheel)
    {
        _absPhase[wheel] = AbsPhase.Dump;
        _absCycleCount[wheel]++;
        _absLastDumpStart[wheel] = _absClock;
        _absCycleDepth[wheel] = 0f;
        _absPhaseTimer[wheel] = 0f;
    }
}
