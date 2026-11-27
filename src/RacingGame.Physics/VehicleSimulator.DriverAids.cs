using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly float[] _absPressure = [1f, 1f, 1f, 1f];
    private float _tractionTorqueFraction = 1f;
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

    private void ResetDriverAids()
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
        _tractionTorqueFraction = 1f;
    }

    /// <summary>Updates the aids from the slip of the previous step, before brake and engine torques are applied.</summary>
    private void UpdateDriverAids(float frontDriveShare, float dt)
    {
        float speed = _velocity.Length();
        int? absLevel = AbsLevel;
        _absClock += dt;
        if (_specs.Abs is not null && absLevel == 0)
        {
            Array.Fill(_absPressure, 1f);
            Array.Clear(_absPhase);
        }
        else if (_specs.Abs is { Cycle: { } cycle } cyclingAbs)
        {
            float slipScale = absLevel is { } level ? _specs.Cockpit!.Abs!.SlipScale(level) : 1f;
            float rateScale = absLevel is { } rateLevel ? _specs.Cockpit!.Abs!.RateScale(rateLevel) : 1f;
            float target = MathF.Min(0.9f, cyclingAbs.TargetSlipRatio * slipScale);
            bool active = _inputs.Brake > 0.02f && speed > cyclingAbs.MinimumSpeedMps;
            float floor = cycle.MinimumPressure;
            if (cycle.MinimumPressureAtHighestLevel is { } highestFloor && absLevel is { } floorLevel && _specs.Cockpit!.Abs!.Levels > 1)
                floor += (highestFloor - floor) * Math.Clamp((floorLevel - 1f) / (_specs.Cockpit.Abs.Levels - 1f), 0f, 1f);
            for (int wheel = 0; wheel < 4; wheel++)
                UpdateAbsCycle(wheel, active, _wheelTelemetry[wheel].LongitudinalSlipRatio, target, rateScale, floor, in cyclingAbs, in cycle, dt);
        }
        else if (_specs.Abs is { } abs)
        {
            // Level scales: 1 at the default level, so a fixed ABS keeps its configured behaviour.
            float slipScale = absLevel is { } level ? _specs.Cockpit!.Abs!.SlipScale(level) : 1f;
            float rateScale = absLevel is { } rateLevel ? _specs.Cockpit!.Abs!.RateScale(rateLevel) : 1f;
            float target = MathF.Min(0.9f, abs.TargetSlipRatio * slipScale);
            for (int wheel = 0; wheel < 4; wheel++)
            {
                float slip = _wheelTelemetry[wheel].LongitudinalSlipRatio;
                bool release = _inputs.Brake > 0.02f && speed > abs.MinimumSpeedMps && slip < -target;
                _absPressure[wheel] = Math.Clamp(_absPressure[wheel] +
                    (release ? -abs.ReleaseRatePerSecond * rateScale : abs.ApplyRatePerSecond) * dt, 0f, 1f);
            }
        }

        int? tcLevel = TcLevel;
        if (_specs.TractionControl is not null && tcLevel == 0) _tractionTorqueFraction = 1f;
        else if (_specs.TractionControl is { } tc)
        {
            float slipScale = tcLevel is { } level ? _specs.Cockpit!.TractionControl!.SlipScale(level) : 1f;
            float cutScale = tcLevel is { } cutLevel ? _specs.Cockpit!.TractionControl!.RateScale(cutLevel) : 1f;
            float target = MathF.Min(0.9f, tc.TargetSlipRatio * slipScale);
            float slip = 0f;
            if (frontDriveShare > 0f)
                slip = MathF.Max(slip, MathF.Max(_wheelTelemetry[0].LongitudinalSlipRatio, _wheelTelemetry[1].LongitudinalSlipRatio));
            if (frontDriveShare < 1f)
                slip = MathF.Max(slip, MathF.Max(_wheelTelemetry[2].LongitudinalSlipRatio, _wheelTelemetry[3].LongitudinalSlipRatio));
            bool cut = slip > target;
            _tractionTorqueFraction = Math.Clamp(_tractionTorqueFraction +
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

    private AbsModulatorTelemetry ReadAbsModulator()
    {
        if (_specs.Abs?.Cycle is null) return default;
        return new AbsModulatorTelemetry
        {
            Phase = new((float)_absPhase[0], (float)_absPhase[1], (float)_absPhase[2], (float)_absPhase[3]),
            CycleCount = new(_absCycleCount[0], _absCycleCount[1], _absCycleCount[2], _absCycleCount[3]),
            LastDumpStartSeconds = new(_absLastDumpStart[0], _absLastDumpStart[1], _absLastDumpStart[2], _absLastDumpStart[3]),
            CycleDepth = new(_absCycleDepth[0], _absCycleDepth[1], _absCycleDepth[2], _absCycleDepth[3]),
            RemovedBrakeTorqueNm = new(RemovedBrakeTorque(0), RemovedBrakeTorque(1), RemovedBrakeTorque(2), RemovedBrakeTorque(3))
        };
    }

    private float RemovedBrakeTorque(int wheel) => _inputs.Brake * MaxBrakeTorque(wheel) * (1f - _absPressure[wheel]);

    private float MaxBrakeTorque(int wheel)
    {
        bool front = wheel < 2;
        float maxBrakeTorque = front ? _specs.EffectiveFrontBrakeTorqueNm : _specs.EffectiveRearBrakeTorqueNm;
        if (_specs.Cockpit?.BrakeBias is not null)
        {
            // The total torque stays the same; the bias moves the share between the axles.
            float total = _specs.EffectiveFrontBrakeTorqueNm + _specs.EffectiveRearBrakeTorqueNm;
            maxBrakeTorque = total * (front ? FrontBrakeShare() : 1f - FrontBrakeShare());
        }
        return maxBrakeTorque;
    }

    private float GetWheelBrakeTorque(int wheel) =>
        _inputs.Brake * MaxBrakeTorque(wheel) * _absPressure[wheel] + (wheel >= 2 ? _inputs.Handbrake * 2400f : 0f);
}
