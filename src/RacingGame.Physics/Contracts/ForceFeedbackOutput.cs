namespace RacingGame.Physics.Contracts;

/// <summary>
/// Signed torques at the steering wheel, in N·m. Positive turns the steering wheel left. The column is neutral:
/// <see cref="SteeringWheelTorqueNm"/> is the pure aligning torque from the front pivot moments, with no assistance
/// imitation and no column friction. Weight, damping and feel belong to the force feedback processor.
/// </summary>
/// <remarks>
/// <para><c>AlignmentNm + RoadNm = SteeringWheelTorqueNm</c>: the road part is the high-passed vertical-load pivot
/// moment (relief, curbs), the alignment part is everything else.</para>
/// <para>The other components are cues derived from the tires and the chassis, expressed in the same unit and sign
/// convention; the processor mixes them with one gain per component.</para>
/// </remarks>
public readonly record struct ForceFeedbackOutput(
    float SteeringWheelTorqueNm, float FrontLeftPivotMomentNm, float FrontRightPivotMomentNm, bool IsValid)
{
    /// <summary>Low-band aligning torque: the pure torque minus <see cref="RoadNm"/>.</summary>
    public float AlignmentNm { get; init; }
    /// <summary>High-band relief: variation of the front vertical-load pivot moment above about 4 Hz.</summary>
    public float RoadNm { get; init; }
    /// <summary>Extra lightening that anticipates front understeer, opposite to the aligning torque of saturating wheels.</summary>
    public float FrontSaturationNm { get; init; }
    /// <summary>Pull toward counter-steer when the rear slip angle rises above its recent reference.</summary>
    public float RearSlipNm { get; init; }
    /// <summary>Zero-mean vibration at lock-up, wheel spin and traction control intervention.</summary>
    public float LongitudinalSlipNm { get; init; }
    /// <summary>ABS modulator pulses at the steering wheel, in N·m, mixed by the processor after the nominal gain.</summary>
    public float AbsNm { get; init; }
    /// <summary>Smoothed ABS modulator activity, 0 (idle) to 1 (cycling).</summary>
    public float AbsActivation01 { get; init; }
    /// <summary>Front saturation activation, 0 (grip) to 1 (at the limit).</summary>
    public float FrontSaturation01 { get; init; }
    /// <summary>Signed rear breakaway activation, −1 to 1, positive when the pull is toward the left.</summary>
    public float RearSlipActivation01 { get; init; }
    /// <summary>Longitudinal slip vibration activation, 0 to 1.</summary>
    public float LongitudinalSlip01 { get; init; }
    /// <summary>Vehicle speed in m/s at the step, used by the processor for the speed dependent damping.</summary>
    public float SpeedMps { get; init; }
}
