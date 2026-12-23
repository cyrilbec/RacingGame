using System.Numerics;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Components.Steering;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Spin axis of the crankshaft in the chassis frame for a positive engine speed: longitudinal, rotating
    /// counter-clockwise seen from the flywheel (DIN 1940), so the angular velocity points to the rear.</summary>
    private static readonly Vector3 EngineSpinAxis = -Vector3.UnitX;

    /// <summary>
    /// Rate of change of the angular momentum of the rotors carried by the chassis, in the chassis frame (N.m), to subtract from
    /// the moment of the Euler equation (the rigid body term uses the effective inertia, wheels included):
    /// each wheel L = I_w w_w axle gives w x L, plus I_w w_w (steer rate) (pivot x axle) for the front wheels;
    /// the crankshaft L_e = I_e w_e axis gives w x L_e + I_e a_e axis (the reaction of the engine acceleration).
    /// With a differential mounted on the chassis the engine torque reaction about X cancels with the one of the bevel
    /// gear, so only these inertia terms remain. The gyroscopic moment about the steering pivot also reaches the front
    /// pivot moment (steering column): the wheel must be given w x L to follow the body, and the steering link supplies
    /// its component along the pivot. The steer-rate term has none (it is orthogonal to the pivot).
    /// </summary>
    private Vector3 RotorReaction(ReadOnlySpan<WheelSteering> steering, Quaternion inverseOrientation, float dt)
    {
        Vector3 spin = Vector3.Transform(_angularVelocity, inverseOrientation);
        Vector3 reaction = Vector3.Zero;
        bool steered = _specs.Steering.HasValue;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float spinMomentum = _wheelInertiaKgM2 * (_belt.RotationActive(wheel) ? _belt.MomentumSpeed(wheel, _wheelAngularSpeed[wheel]) : _wheelAngularSpeed[wheel]);
            Vector3 momentum = spinMomentum * Vector3.Transform(steering[wheel].Axle, inverseOrientation);
            Vector3 precession = Vector3.Cross(spin, momentum);
            reaction += precession;
            if (wheel >= 2 || !steered) continue;
            Vector3 pivot = Vector3.Transform(steering[wheel].PivotAxis, inverseOrientation);
            reaction += steering[wheel].TreadTwistDelta / dt * Vector3.Cross(pivot, momentum);
            _wheelTelemetry[wheel] = _wheelTelemetry[wheel] with
            {
                SteeringPivotMomentNm = _wheelTelemetry[wheel].SteeringPivotMomentNm - Vector3.Dot(pivot, precession),
                GyroscopicPivotMomentNm = -Vector3.Dot(pivot, precession)
            };
        }
        float engineSpeed = _powertrain.EngineRpm / PowertrainModel.RpmPerRadPerSecond;
        float engineInertia = _powertrain.EngineInertiaKgM2;
        reaction += Vector3.Cross(spin, EngineSpinAxis) * (engineInertia * engineSpeed) +
            EngineSpinAxis * (engineInertia * _powertrain.EngineAngularAcceleration);
        return reaction;
    }
}
