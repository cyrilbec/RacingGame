using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>
    /// Builds the steering column torque from the wheel telemetry of the step: the sum over the front wheels of the pivot
    /// moments times the wheel-per-column ratio, at the steering wheel, positive to the left. The torque is published
    /// with its exact partition by source of effort (vertical, longitudinal, lateral = remainder); nothing is synthesized.
    /// </summary>
    private ForceFeedbackOutput BuildSteeringOutput(in WheelSteering left, in WheelSteering right)
    {
        WheelTelemetry fl = _wheelTelemetry[0], fr = _wheelTelemetry[1];
        float leftMoment = fl.SteeringPivotMomentNm, rightMoment = fr.SteeringPivotMomentNm;
        float torque = leftMoment * left.WheelPerColumn + rightMoment * right.WheelPerColumn;
        float vertical = fl.NormalForcePivotMomentNm * left.WheelPerColumn + fr.NormalForcePivotMomentNm * right.WheelPerColumn;
        float longitudinal = fl.LongitudinalForcePivotMomentNm * left.WheelPerColumn + fr.LongitudinalForcePivotMomentNm * right.WheelPerColumn;
        return new ForceFeedbackOutput(torque, leftMoment, rightMoment, true)
        {
            LateralNm = torque - vertical - longitudinal,
            VerticalNm = vertical,
            LongitudinalNm = longitudinal,
            SpeedMps = _velocity.Length()
        };
    }
}
