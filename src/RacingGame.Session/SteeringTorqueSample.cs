namespace RacingGame.Session;

/// <summary>A raw steering sample for the single FFB consumer. Timestamp uses Stopwatch ticks.</summary>
/// <param name="SteeringWheelTorqueNm">Pure aligning torque (alignment plus road), at the steering wheel.</param>
/// <param name="SteeringLockExcessRad">Physical wheel rotation beyond the vehicle lock, with the steering sign.</param>
/// <remarks>
/// At rates above 1 000 Hz this is the mean of the sub-steps of one 1 ms batch. The component properties are
/// meaningful when <see cref="HasComponents"/> is true; a sample built with the torque alone is treated as alignment.
/// </remarks>
public readonly record struct SteeringTorqueSample(
    long Attempt, long Tick, long Timestamp, bool IsValid, float SteeringWheelTorqueNm,
    float FrontLeftPivotMomentNm = 0f, float FrontRightPivotMomentNm = 0f, float SteeringLockExcessRad = 0f)
{
    public bool HasComponents { get; init; }
    public float AlignmentNm { get; init; }
    public float RoadNm { get; init; }
    public float FrontSaturationNm { get; init; }
    public float RearSlipNm { get; init; }
    public float LongitudinalSlipNm { get; init; }
    /// <summary>ABS modulator pulses at the steering wheel, in N·m (not scaled by the nominal gain).</summary>
    public float AbsNm { get; init; }
    public float AbsActivation01 { get; init; }
    public float FrontSaturation01 { get; init; }
    public float RearSlipActivation01 { get; init; }
    public float LongitudinalSlip01 { get; init; }
    public float SpeedMps { get; init; }
    /// <summary>Steering wheel angle applied to the solver, in radians, positive to the left.</summary>
    public float SteeringWheelAngleRad { get; init; }

    /// <summary>Builds the sample published for one solver step from the solver output.</summary>
    public static SteeringTorqueSample From(in RacingGame.Physics.Contracts.ForceFeedbackOutput torque, long attempt, long tick,
        long timestamp, float lockExcessRad, float steeringWheelAngleRad) =>
        new(attempt, tick, timestamp, torque.IsValid && float.IsFinite(torque.SteeringWheelTorqueNm),
            torque.SteeringWheelTorqueNm, torque.FrontLeftPivotMomentNm, torque.FrontRightPivotMomentNm,
            float.IsFinite(lockExcessRad) ? lockExcessRad : 0f)
        {
            HasComponents = torque.IsValid, AlignmentNm = torque.AlignmentNm, RoadNm = torque.RoadNm,
            FrontSaturationNm = torque.FrontSaturationNm, RearSlipNm = torque.RearSlipNm,
            LongitudinalSlipNm = torque.LongitudinalSlipNm, AbsNm = torque.AbsNm,
            AbsActivation01 = torque.AbsActivation01, FrontSaturation01 = torque.FrontSaturation01,
            RearSlipActivation01 = torque.RearSlipActivation01, LongitudinalSlip01 = torque.LongitudinalSlip01,
            SpeedMps = torque.SpeedMps,
            SteeringWheelAngleRad = float.IsFinite(steeringWheelAngleRad) ? steeringWheelAngleRad : 0f
        };

    /// <summary>Alignment torque for the low band, whether or not the components were published.</summary>
    public float LowBandAlignmentNm => HasComponents ? AlignmentNm : SteeringWheelTorqueNm;
}

/// <summary>Running sum of the steering samples of one batch of solver sub-steps (decimation by averaging).</summary>
public struct SteeringTorqueAccumulator
{
    private int _count;
    private bool _valid;
    private float _torque, _left, _right, _alignment, _road, _saturation, _rear, _longitudinal, _abs, _abs01;
    private float _saturation01, _rear01, _longitudinal01, _speed, _angle;

    public readonly int Count => _count;

    public void Add(in SteeringTorqueSample sample)
    {
        _valid = _count == 0 ? sample.IsValid : _valid && sample.IsValid;
        _count++;
        _torque += sample.SteeringWheelTorqueNm;
        _left += sample.FrontLeftPivotMomentNm;
        _right += sample.FrontRightPivotMomentNm;
        _alignment += sample.AlignmentNm;
        _road += sample.RoadNm;
        _saturation += sample.FrontSaturationNm;
        _rear += sample.RearSlipNm;
        _longitudinal += sample.LongitudinalSlipNm;
        _abs += sample.AbsNm;
        _abs01 += sample.AbsActivation01;
        _saturation01 += sample.FrontSaturation01;
        _rear01 += sample.RearSlipActivation01;
        _longitudinal01 += sample.LongitudinalSlip01;
        _speed += sample.SpeedMps;
        _angle += sample.SteeringWheelAngleRad;
    }

    /// <summary>Mean of the accumulated samples, with the identity, lock excess and tick of the newest one.</summary>
    public readonly SteeringTorqueSample Mean(in SteeringTorqueSample newest)
    {
        if (_count == 0) return newest;
        float scale = 1f / _count;
        return newest with
        {
            IsValid = _valid, SteeringWheelTorqueNm = _torque * scale,
            FrontLeftPivotMomentNm = _left * scale, FrontRightPivotMomentNm = _right * scale,
            AlignmentNm = _alignment * scale, RoadNm = _road * scale, FrontSaturationNm = _saturation * scale,
            RearSlipNm = _rear * scale, LongitudinalSlipNm = _longitudinal * scale, AbsNm = _abs * scale, AbsActivation01 = _abs01 * scale,
            FrontSaturation01 = _saturation01 * scale, RearSlipActivation01 = _rear01 * scale,
            LongitudinalSlip01 = _longitudinal01 * scale, SpeedMps = _speed * scale, SteeringWheelAngleRad = _angle * scale
        };
    }
}
