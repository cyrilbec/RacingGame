using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Steering;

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
        // Virtual work of the mechanical contact efforts on the rack, one contribution per effort. The manifest has
        // no assistCurve yet (closed list), so the steering is unassisted: T_bt = T_col. Only contact efforts enter, never a cue.
        double column = SteeringDynamics.ColumnTorque(left.WheelPerColumn, leftMoment) + SteeringDynamics.ColumnTorque(right.WheelPerColumn, rightMoment);
        SteeringDynamics.SolveAssist(column, false, 0d, 0d, 0d, out double bar, out _);
        float torque = (float)bar;
        float vertical = (float)(SteeringDynamics.ColumnTorque(left.WheelPerColumn, fl.NormalForcePivotMomentNm) +
            SteeringDynamics.ColumnTorque(right.WheelPerColumn, fr.NormalForcePivotMomentNm));
        float longitudinal = (float)(SteeringDynamics.ColumnTorque(left.WheelPerColumn, fl.LongitudinalForcePivotMomentNm) +
            SteeringDynamics.ColumnTorque(right.WheelPerColumn, fr.LongitudinalForcePivotMomentNm));
        return new ForceFeedbackOutput(torque, leftMoment, rightMoment, true)
        {
            LateralNm = torque - vertical - longitudinal,
            VerticalNm = vertical,
            LongitudinalNm = longitudinal,
            SpeedMps = _velocity.Length()
        };
    }
}
