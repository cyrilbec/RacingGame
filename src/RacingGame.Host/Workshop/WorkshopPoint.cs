using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;

namespace RacingGame.Host.Workshop;

/// <summary>Relevé d'un pas pour l'atelier voiture. Couples en N·m au volant, positifs à gauche ; angles en radians ; accélérations en g ; <c>Output</c> : consigne à la base.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WorkshopPoint
{
    private const float Gravity = 9.80665f;

    public float Time, Wheel, Column, Lateral, Vertical, Longitudinal, Output, Ay, Ax, Speed, Throttle, Brake, FrontSlip, RearSlip, FrontGrip, RearGrip;
    /// <summary>0 : réglage A ; 1 : réglage B.</summary>
    public float Slot;

    public static WorkshopPoint Read(in ForceFeedbackOutput torque, in PhysicsTelemetry telemetry, Quaternion orientation, in DriverInputs inputs, float output, float time)
    {
        Vector3 force = Vector3.Transform(telemetry.TotalForceNewtons, Quaternion.Conjugate(orientation)) / (Math.Max(1f, telemetry.VehicleMassKg) * Gravity);
        return new WorkshopPoint
        {
            Time = time, Wheel = inputs.SteeringWheelAngleRad, Throttle = inputs.Throttle, Brake = inputs.Brake, Output = output,
            Column = torque.SteeringWheelTorqueNm, Lateral = torque.LateralNm, Vertical = torque.VerticalNm, Longitudinal = torque.LongitudinalNm,
            Ax = force.X, Ay = force.Y, Speed = telemetry.SpeedMps,
            FrontSlip = SlipAngle(in telemetry.FrontLeft, in telemetry.FrontRight), RearSlip = SlipAngle(in telemetry.RearLeft, in telemetry.RearRight),
            FrontGrip = Math.Max(telemetry.FrontLeft.GripUtilization, telemetry.FrontRight.GripUtilization),
            RearGrip = Math.Max(telemetry.RearLeft.GripUtilization, telemetry.RearRight.GripUtilization),
        };
    }

    /// <summary>Dérive de l'essieu, pondérée par la charge.</summary>
    private static float SlipAngle(in WheelTelemetry left, in WheelTelemetry right)
    {
        float load = left.NormalLoadNewtons + right.NormalLoadNewtons;
        return load < 1f ? 0f : (left.SlipAngleRadians * left.NormalLoadNewtons + right.SlipAngleRadians * right.NormalLoadNewtons) / load;
    }
}
