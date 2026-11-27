namespace RacingGame.Physics.Contracts;

/// <summary>
/// Signed torques at the steering wheel, in N·m. Positive turns the steering wheel left. The column is neutral:
/// <see cref="SteeringWheelTorqueNm"/> is the physical column torque <c>T</c> from the front pivot moments, with no assistance
/// imitation, no column friction and no synthetic cue. Weight, gains and mechanics belong to the force feedback processor.
/// </summary>
/// <remarks>
/// <c>LateralNm + VerticalNm + LongitudinalNm = SteeringWheelTorqueNm</c> (exact partition by source of effort, 1e-4 N·m).
/// </remarks>
public readonly record struct ForceFeedbackOutput(
    float SteeringWheelTorqueNm, float FrontLeftPivotMomentNm, float FrontRightPivotMomentNm, bool IsValid)
{
    /// <summary>Lateral forces and aligning moments: <c>T − VerticalNm − LongitudinalNm</c> (weight and load transfer, lightening at the limit, rear breakaway restoring torque).</summary>
    public float LateralNm { get; init; }
    /// <summary>Sum of the normal-force pivot moments times the wheel-per-column ratio: load, relief, curbs, tyre flat spot.</summary>
    public float VerticalNm { get; init; }
    /// <summary>Sum of the longitudinal-force pivot moments times the wheel-per-column ratio: braking, traction, lock-up, ABS, traction control.</summary>
    public float LongitudinalNm { get; init; }
    /// <summary>Vehicle speed in m/s at the step (telemetry only, never read by the processor).</summary>
    public float SpeedMps { get; init; }
}
