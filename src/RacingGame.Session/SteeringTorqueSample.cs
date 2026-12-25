namespace RacingGame.Session;

/// <summary>A raw steering sample for the single FFB consumer. Timestamp uses Stopwatch ticks.</summary>
/// <param name="SteeringWheelTorqueNm">Physical column torque <c>T</c>, at the steering wheel.</param>
/// <param name="SteeringLockExcessRad">Physical wheel rotation beyond the vehicle lock, with the steering sign.</param>
/// <remarks>
/// At rates above 1 000 Hz this is the mean of the sub-steps of one 1 ms batch. The partition
/// <c>LateralNm + VerticalNm + LongitudinalNm = SteeringWheelTorqueNm</c> is meaningful when <see cref="HasComponents"/> is true;
/// a sample built with the torque alone is treated as lateral.
/// </remarks>
public readonly record struct SteeringTorqueSample(
    long Attempt, long Tick, long Timestamp, bool IsValid, float SteeringWheelTorqueNm,
    float FrontLeftPivotMomentNm = 0f, float FrontRightPivotMomentNm = 0f, float SteeringLockExcessRad = 0f)
{
    public bool HasComponents { get; init; }
    /// <summary>Number of batch samples averaged into this one (1 for a sample read as published).</summary>
    public int Batches { get; init; } = 1;
    /// <summary>Lateral forces and aligning moments (<c>T − VerticalNm − LongitudinalNm</c>).</summary>
    public float LateralNm { get; init; }
    /// <summary>Normal-force pivot moments: load, relief, curbs, flat spot.</summary>
    public float VerticalNm { get; init; }
    /// <summary>Longitudinal-force pivot moments: braking, traction, lock-up, ABS.</summary>
    public float LongitudinalNm { get; init; }
    /// <summary>Vehicle speed in m/s (telemetry only, never read by the processor).</summary>
    public float SpeedMps { get; init; }
    /// <summary>Steering wheel angle applied to the solver, in radians, positive to the left.</summary>
    public float SteeringWheelAngleRad { get; init; }
    /// <summary>Stopwatch timestamp of the reading of the physical wheel behind the angle, or zero when unknown.</summary>
    public long SteeringReadTimestamp { get; init; }

    /// <summary>Builds the sample published for one solver step from the solver output.</summary>
    public static SteeringTorqueSample From(in RacingGame.Physics.Contracts.ForceFeedbackOutput torque, long attempt, long tick,
        long timestamp, float lockExcessRad, float steeringWheelAngleRad) =>
        new(attempt, tick, timestamp, torque.IsValid && float.IsFinite(torque.SteeringWheelTorqueNm),
            torque.SteeringWheelTorqueNm, torque.FrontLeftPivotMomentNm, torque.FrontRightPivotMomentNm,
            float.IsFinite(lockExcessRad) ? lockExcessRad : 0f)
        {
            HasComponents = torque.IsValid, LateralNm = torque.LateralNm, VerticalNm = torque.VerticalNm,
            LongitudinalNm = torque.LongitudinalNm, SpeedMps = torque.SpeedMps,
            SteeringWheelAngleRad = float.IsFinite(steeringWheelAngleRad) ? steeringWheelAngleRad : 0f
        };
}

/// <summary>Running sum of the steering samples of one batch of solver sub-steps (decimation by averaging).</summary>
public struct SteeringTorqueAccumulator
{
    private int _count;
    private bool _valid, _readsDated;
    private long _firstRead, _readOffsets;
    private float _torque, _left, _right, _lateral, _vertical, _longitudinal, _speed, _angle, _excess;

    public readonly int Count => _count;

    public void Add(in SteeringTorqueSample sample)
    {
        _valid = _count == 0 ? sample.IsValid : _valid && sample.IsValid;
        if (_count == 0) (_firstRead, _readOffsets, _readsDated) = (sample.SteeringReadTimestamp, 0L, true);
        _readsDated &= sample.SteeringReadTimestamp != 0;
        _readOffsets += sample.SteeringReadTimestamp - _firstRead;
        _count++;
        _torque += sample.SteeringWheelTorqueNm;
        _left += sample.FrontLeftPivotMomentNm;
        _right += sample.FrontRightPivotMomentNm;
        _lateral += sample.LateralNm;
        _vertical += sample.VerticalNm;
        _longitudinal += sample.LongitudinalNm;
        _speed += sample.SpeedMps;
        _angle += sample.SteeringWheelAngleRad;
        _excess += sample.SteeringLockExcessRad;
    }

    /// <summary>
    /// Mean of the accumulated samples, with the identity and tick of the newest one. The lock excess is averaged with the angle: their sum is
    /// the mean angle of the physical wheel, dated by the mean of the reading times (zero if one of them is unknown).
    /// </summary>
    public readonly SteeringTorqueSample Mean(in SteeringTorqueSample newest)
    {
        if (_count == 0) return newest;
        float scale = 1f / _count;
        return newest with
        {
            IsValid = _valid, SteeringWheelTorqueNm = _torque * scale,
            FrontLeftPivotMomentNm = _left * scale, FrontRightPivotMomentNm = _right * scale,
            LateralNm = _lateral * scale, VerticalNm = _vertical * scale, LongitudinalNm = _longitudinal * scale,
            SpeedMps = _speed * scale, SteeringWheelAngleRad = _angle * scale, SteeringLockExcessRad = _excess * scale,
            SteeringReadTimestamp = _readsDated ? _firstRead + _readOffsets / _count : 0L
        };
    }
}
