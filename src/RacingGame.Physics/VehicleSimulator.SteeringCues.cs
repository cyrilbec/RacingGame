using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private float _roadLowPass, _roadFlatLowPass;
    private float _rearSlipReference;
    private bool _rearSlipReferenceValid;
    private float _slipVibrationPhase;
    // ABS pulses: one slot per front wheel, in seconds of the steering clock (never in steps).
    private readonly float[] _absPulseStart = new float[2];
    private readonly float[] _absPulseAmplitude = new float[2];
    private readonly float[] _absPulseDepth = new float[2];
    private readonly int[] _absPulseSeenCycles = new int[2];
    private float _absPulseClock;
    private float _absActivity;
    private const float AbsActivitySeconds = 0.08f;

    private void ResetSteeringCues()
    {
        _roadLowPass = 0f;
        _roadFlatLowPass = 0f;
        _rearSlipReference = 0f;
        _rearSlipReferenceValid = false;
        _slipVibrationPhase = 0f;
        Array.Clear(_absPulseStart);
        Array.Clear(_absPulseAmplitude);
        Array.Clear(_absPulseDepth);
        Array.Clear(_absPulseSeenCycles);
        _absPulseClock = 0f;
        _absActivity = 0f;
    }

    /// <summary>
    /// ABS modulator cue at the steering wheel: each front dump start emits one bipolar sine period (no net pull) scaled by
    /// the depth of the previous release of that wheel. The two wheels add with the same sign; a pulse still running when
    /// the next one starts on the same wheel is replaced, so the sum is bounded by twice the amplitude.
    /// </summary>
    private float BuildAbsCue(SteeringCueSpecs cues, float dt, out float activation01)
    {
        _absPulseClock += dt;
        bool gate = _specs.Abs is { } abs && _inputs.Brake > .02f && _velocity.Length() > abs.MinimumSpeedMps && AbsLevel != 0;
        float period = 1f / cues.AbsPulseHertz;
        float sum = 0f;
        bool cycling = false;
        for (int wheel = 0; wheel < 2; wheel++)
        {
            int cycles = _absCycleCount[wheel];
            if (cycles != _absPulseSeenCycles[wheel])
            {
                // New dump this step: the depth remembered from the previous steps is that of the release just finished.
                if (cycles > _absPulseSeenCycles[wheel] && gate)
                {
                    _absPulseStart[wheel] = _absPulseClock;
                    _absPulseAmplitude[wheel] = cues.AbsPulseNm * Math.Clamp(_absPulseDepth[wheel], 0f, 1f);
                }
                _absPulseSeenCycles[wheel] = cycles;
                _absPulseDepth[wheel] = 0f;
            }
            if (_absPhase[wheel] == AbsPhase.Dump)
                _absPulseDepth[wheel] = MathF.Max(_absPulseDepth[wheel], _absCycleDepth[wheel]);
            cycling |= _absPhase[wheel] != AbsPhase.Apply;
            float age = _absPulseClock - _absPulseStart[wheel];
            if (gate && _absPulseAmplitude[wheel] > 0f && age >= 0f && age < period)
                sum += _absPulseAmplitude[wheel] * MathF.Sin(2f * MathF.PI * age * cues.AbsPulseHertz);
        }
        float target = gate && cycling ? 1f : 0f;
        _absActivity += (target - _absActivity) * (1f - MathF.Exp(-dt / AbsActivitySeconds));
        activation01 = _absActivity;
        return sum;
    }

    private static float SmoothStep(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// Builds the aligning torque and the cues from the wheel telemetry of the step. All terms are at the steering
    /// wheel, positive to the left, and vanish when the car stops.
    /// </summary>
    private ForceFeedbackOutput BuildSteeringOutput(in WheelSteering left, in WheelSteering right,
        SteeringSpecs steering, float dt)
    {
        SteeringCueSpecs cues = steering.Cues;
        WheelTelemetry fl = _wheelTelemetry[0], fr = _wheelTelemetry[1], rl = _wheelTelemetry[2], rr = _wheelTelemetry[3];
        float leftMoment = fl.SteeringPivotMomentNm, rightMoment = fr.SteeringPivotMomentNm;
        float leftColumn = leftMoment * left.WheelPerColumn, rightColumn = rightMoment * right.WheelPerColumn;
        float pure = leftColumn + rightColumn;

        Vector3 body = Vector3.Transform(_velocity, Quaternion.Inverse(_orientation));
        float speed = _velocity.Length();
        float forwardSpeed = body.X;
        float movingGate = SmoothStep(1.5f, 5f, speed);

        // Road relief: variation of the front vertical-load moment above the corner frequency.
        float vertical = fl.NormalForcePivotMomentNm * left.WheelPerColumn + fr.NormalForcePivotMomentNm * right.WheelPerColumn;
        if (cues.RoadLongitudinalShare > 0f)
            vertical += cues.RoadLongitudinalShare * (fl.LongitudinalForcePivotMomentNm * left.WheelPerColumn + fr.LongitudinalForcePivotMomentNm * right.WheelPerColumn);
        _roadLowPass += (vertical - _roadLowPass) * (1f - MathF.Exp(-2f * MathF.PI * cues.RoadCornerHertz * dt));
        float roadBase = (vertical - _roadLowPass) * movingGate;
        float road = roadBase;
        float roadExtra = 0f;
        if (cues.RoadFlatSpotGain != 1f && _specs.GetUnsprungWheel(true) is { } frontUnsprung)
        {
            // Flat-spot share of the vertical-load moment: the load removed by the deficit (rate x deficit), at the same lever arm.
            // The extra (gain - 1) times that share is added on top of the road signal (high band only), not taken from the alignment.
            float FlatMoment(in WheelTelemetry w, float wheelPerColumn) => w.NormalLoadNewtons > 1f
                ? -w.NormalForcePivotMomentNm * wheelPerColumn * frontUnsprung.TireRateNPerMeter * w.FlatSpotDeficitMeters / w.NormalLoadNewtons
                : 0f;
            float flat = (cues.RoadFlatSpotGain - 1f) * (FlatMoment(in fl, left.WheelPerColumn) + FlatMoment(in fr, right.WheelPerColumn));
            _roadFlatLowPass += (flat - _roadFlatLowPass) * (1f - MathF.Exp(-2f * MathF.PI * cues.RoadCornerHertz * dt));
            roadExtra = (flat - _roadFlatLowPass) * movingGate;
            road += roadExtra;
        }

        // Front saturation: lightening proportional to the aligning torque of the wheels near their grip limit.
        float leftSaturation = SmoothStep(cues.FrontSaturationStart, cues.FrontSaturationFull, fl.GripUtilization);
        float rightSaturation = SmoothStep(cues.FrontSaturationStart, cues.FrontSaturationFull, fr.GripUtilization);
        float saturation = -(leftColumn * leftSaturation + rightColumn * rightSaturation) * movingGate;
        float saturation01 = MathF.Max(leftSaturation, rightSaturation) * movingGate;
        // Physical-only front: the synthetic lightening is removed by the share (0 = untouched, bit for bit).
        if (cues.FrontSaturationPhysicalShare != 0f) saturation *= 1f - cues.FrontSaturationPhysicalShare;

        // Rear breakaway: rise of the mean rear slip angle above its recent reference, counter-steer direction.
        int rearWheels = (rl.HasContact ? 1 : 0) + (rr.HasContact ? 1 : 0);
        float rearSlip = rearWheels == 0 ? 0f
            : ((rl.HasContact ? rl.SlipAngleRadians : 0f) + (rr.HasContact ? rr.SlipAngleRadians : 0f)) / rearWheels;
        if (!_rearSlipReferenceValid)
        {
            _rearSlipReference = rearSlip;
            _rearSlipReferenceValid = true;
        }
        float rise = rearSlip - _rearSlipReference;
        _rearSlipReference += rise * (1f - MathF.Exp(-dt / cues.RearSlipReferenceSeconds));
        float rearGate = SmoothStep(3f, 6f, forwardSpeed) * (rearWheels == 0 ? 0f : 1f);
        // Linear after the dead band so that the pull is already felt at 1 to 2 degrees.
        float rearActivation = MathF.Sign(rise) * Math.Clamp((MathF.Abs(rise) - cues.RearSlipDeadbandRadians) /
            (cues.RearSlipFullRadians - cues.RearSlipDeadbandRadians), 0f, 1f) * rearGate;
        float rearTorque = rearActivation * cues.RearSlipTorqueNm;
        if (cues.RearSlipPhysicalShare != 0f) rearTorque *= 1f - cues.RearSlipPhysicalShare;

        // Longitudinal slip: vibration beyond the saturation slip, and traction control activity (the ABS has its own cue).
        float slip = 0f;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            WheelTelemetry w = _wheelTelemetry[wheel];
            if (!w.HasContact) continue;
            float weight = wheel < 2 ? 1f : .5f;
            slip = MathF.Max(slip, weight * SmoothStep(cues.LongitudinalSlipThreshold,
                cues.LongitudinalSlipThreshold + cues.LongitudinalSlipSpan, MathF.Abs(w.LongitudinalSlipRatio)));
        }
        float aids = 0f;
        if (_specs.TractionControl is { } tc && tc.MinimumTorqueFraction < 1f)
            aids = MathF.Max(aids, (1f - _tractionTorqueFraction) / MathF.Max(1e-3f, 1f - tc.MinimumTorqueFraction));
        float slip01 = MathF.Min(1f, MathF.Max(slip, aids * .6f)) * movingGate;
        _slipVibrationPhase += 2f * MathF.PI * cues.LongitudinalVibrationHertz * dt;
        if (_slipVibrationPhase > 2f * MathF.PI) _slipVibrationPhase -= 2f * MathF.PI;
        float vibration = slip01 * cues.LongitudinalVibrationNm * MathF.Sin(_slipVibrationPhase);

        float absNm = BuildAbsCue(cues, dt, out float abs01);

        return new ForceFeedbackOutput(pure + roadExtra, leftMoment, rightMoment, true)
        {
            AlignmentNm = pure - roadBase,
            RoadNm = road,
            FrontSaturationNm = saturation,
            RearSlipNm = rearTorque,
            LongitudinalSlipNm = vibration,
            AbsNm = absNm,
            AbsActivation01 = abs01,
            FrontSaturation01 = saturation01,
            RearSlipActivation01 = rearActivation,
            LongitudinalSlip01 = slip01,
            SpeedMps = speed
        };
    }
}
