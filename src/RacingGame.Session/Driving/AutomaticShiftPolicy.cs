using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Driving;

internal sealed class AutomaticShiftPolicy
{
    private const float RpmPerRadPerSecond = 60f / (2f * MathF.PI);
    private readonly AutomaticGearShift[] _schedule;
    private readonly GearboxConfiguration _gearbox;
    private readonly float _radius;
    private readonly float _cutRpm;
    private readonly float _softRpm;

    public AutomaticShiftPolicy(VehicleConfiguration vehicle)
    {
        _gearbox = vehicle.Gearbox;
        _radius = vehicle.WheelRadiusMeters;
        EngineConfiguration engine = vehicle.Engine;
        _cutRpm = engine.Limiter?.CutRpm ?? engine.RedlineRpm;
        _softRpm = engine.Limiter?.SoftRpm ?? engine.RedlineRpm * .973f;
        EngineTorquePoint[] curve = engine.TorqueCurve.Select(point => new EngineTorquePoint(point[0], point[1])).ToArray();
        float reduction = _gearbox.ShiftDynamics?.TorqueReductionSeconds ?? .04f;
        float massKg = vehicle.MassComponents?.Sum(component => component.MassKg) ?? 0f;
        _schedule = new AutomaticGearShift[_gearbox.ForwardRatios.Count - 1];
        for (int lowerGear = 1; lowerGear <= _schedule.Length; lowerGear++)
        {
            float crossing = FullLoadShiftSpeed(lowerGear, curve, engine, massKg, reduction);
            AutomaticGearShift nominal = _gearbox.ShiftSchedule is { } pairs ? pairs[lowerGear - 1] :
                new(crossing * .53f, crossing, crossing * .42f, crossing * .86f);
            float full = Math.Clamp(crossing, nominal.LightUpshiftKph, nominal.FullUpshiftKph);
            // Preserve a speed gap at both load endpoints, including when the torque crossover lowers the full threshold.
            float fullDown = MathF.Max(nominal.CoastDownshiftKph, MathF.Min(nominal.FullDownshiftKph, full - 3f));
            _schedule[lowerGear - 1] = nominal with { FullUpshiftKph = full, FullDownshiftKph = fullDown };
        }
    }

    public int SelectGear(int gear, in DriverObservation observation, float throttle)
    {
        if (gear < 1 || gear > _gearbox.ForwardRatios.Count) return gear;
        float speedKph = MathF.Max(0f, observation.ForwardSpeedMps) * 3.6f;
        if (gear <= _schedule.Length)
        {
            AutomaticGearShift pair = _schedule[gear - 1];
            float upshiftKph = float.Lerp(pair.LightUpshiftKph, pair.FullUpshiftKph, throttle);
            if (speedKph >= upshiftKph) return gear + 1;

            // Wheelspin can hit the limiter before the road speed schedule. Only shift early if the next ratio
            // can be used at the actual road speed after the tires regain grip and still has hysteresis.
            float downshiftKph = float.Lerp(pair.CoastDownshiftKph, pair.FullDownshiftKph, throttle);
            if (throttle > .65f && observation.EngineRpm >= _cutRpm - 50f &&
                speedKph >= MathF.Max(upshiftKph * .86f, downshiftKph + 3f))
                return gear + 1;
        }
        if (gear > 1)
        {
            AutomaticGearShift pair = _schedule[gear - 2];
            if (speedKph <= float.Lerp(pair.CoastDownshiftKph, pair.FullDownshiftKph, throttle)) return gear - 1;
        }
        return gear;
    }

    public bool WouldOverrev(int target, in DriverObservation observation)
    {
        if (target < 1 || target > _gearbox.ForwardRatios.Count) return false;
        float roadWheelSpeed = MathF.Abs(observation.ForwardSpeedMps) / _radius;
        float measuredWheelSpeed = MathF.Abs(observation.GearChange?.DrivenWheelSpeedRadPerSec ?? 0f);
        float targetRpm = MathF.Max(roadWheelSpeed, measuredWheelSpeed) * RpmPerSpeed(target);
        return targetRpm >= _cutRpm;
    }

    private float FullLoadShiftSpeed(int gear, ReadOnlySpan<EngineTorquePoint> curve, EngineConfiguration engine,
        float massKg, float reductionSeconds)
    {
        float currentRatio = _gearbox.ForwardRatios[gear - 1];
        float nextRatio = _gearbox.ForwardRatios[gear];
        float rpm = _softRpm * .72f;
        for (; rpm < _cutRpm; rpm += 25f)
        {
            float currentTorque = AvailableNetTorque(curve, engine, rpm) * currentRatio;
            float nextRpm = rpm * nextRatio / currentRatio;
            float nextTorque = AvailableNetTorque(curve, engine, nextRpm) * nextRatio;
            if (nextTorque >= currentTorque) break;
        }

        float candidateRpm = MathF.Min(rpm, _cutRpm - 75f);
        float projectedAcceleration = Math.Clamp(AvailableNetTorque(curve, engine, candidateRpm) * currentRatio *
            _gearbox.FinalDriveRatio * (_gearbox.Efficiency ?? .88f) / (_radius * MathF.Max(massKg, 1f)), 0f, 9.81f);
        // Reserve the speed gained under the initial torque ramp before the current ratio disengages.
        return (candidateRpm * _radius / RpmPerSpeed(gear) - projectedAcceleration * reductionSeconds * .5f) * 3.6f;
    }

    private float RpmPerSpeed(int gear) => _gearbox.ForwardRatios[gear - 1] * _gearbox.FinalDriveRatio * RpmPerRadPerSecond;

    private float AvailableNetTorque(ReadOnlySpan<EngineTorquePoint> curve, EngineConfiguration engine, float rpm)
    {
        float torque = EngineTorqueMap.Sample(curve, rpm);
        if (engine.Turbo.MaximumPowerKw > 0f)
            torque = MathF.Min(torque, 1000f * engine.Turbo.MaximumPowerKw * RpmPerRadPerSecond / rpm);
        float limitFraction = Math.Clamp((rpm - _softRpm) / (_cutRpm - _softRpm), 0f, 1f);
        float dragFraction = Math.Clamp((rpm - engine.IdleRpm) / (engine.RedlineRpm - engine.IdleRpm), 0f, 1f);
        float drag = engine.Dynamics is { } dynamics
            ? float.Lerp(dynamics.EngineBrakeNmAtIdle, dynamics.EngineBrakeNmAtRedline, dragFraction)
            : float.Lerp(20f, 44f, dragFraction);
        return (torque + drag) * (1f - EngineLimiterSpecs.ProgressiveReduction * limitFraction) - drag;
    }
}
