using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Steering;

/// <summary>Pivot d'une roue directrice : géométrie du manifeste, axe de pivot et décalage moyeu-pivot dans le repère du châssis.</summary>
internal readonly record struct FrontPivot(SteeringWheelGeometry Settings, Vector3 Axis, Vector3 HubToPivot);

/// <summary>Géométrie d'une roue pour le pas : avant et essieu dans le repère monde, pivot, angle, rapport roue par colonne.</summary>
internal readonly record struct WheelSteering(Vector3 Forward, Vector3 Axle, Vector3 PivotAxis = default,
    Vector3 HubToPivot = default, float PivotAngle = 0f, float WheelPerColumn = 0f, float TreadTwistDelta = 0f,
    float Yaw = 0f, float Camber = 0f);

/// <summary>
/// Géométrie de la roue directrice (Ackermann, rapport de levier, pince, carrossage par la course) et couple de colonne issu de la
/// télémétrie des roues avant. Fonctions pures, sans état ni allocation.
/// </summary>
internal static class SteeringModel
{
    public static WheelSteering FrontWheel(in FrontPivot pivot, int wheel, float sin, float cos, float compression,
        float referenceCompression, float ackermannSpread, float steeringRatio, float previousPivotAngle, Quaternion orientation)
    {
        SteeringWheelGeometry geometry = pivot.Settings;
        float side = wheel == 0 ? 1f : -1f;
        float bump = compression - referenceCompression;
        float denominator = cos - side * ackermannSpread * sin;
        float leverage = geometry.Leverage + bump * geometry.LeverageGainPerMeter;
        float steer = MathF.Atan2(sin, denominator) * leverage;
        float toe = geometry.ToeRadians + bump * geometry.ToeGainRadiansPerMeter;
        float pivotAngle = Math.Clamp(steer, -geometry.MaxPivotAngleRadians, geometry.MaxPivotAngleRadians) - side * toe;
        // Virtual work through the rigid linkage uses the derivative of the Ackermann
        // mapping. Extend it up to the lock so the road can still push back at full steer.
        float wheelPerColumn = leverage / ((sin * sin + denominator * denominator) * steeringRatio);
        float camber = geometry.CamberRadians + bump * geometry.CamberGainRadiansPerMeter;
        (float camberSin, float camberCos) = MathF.SinCos(camber);
        Vector3 axle = Vector3.Transform(new Vector3(0f, camberCos, -side * camberSin),
            Quaternion.CreateFromAxisAngle(pivot.Axis, pivotAngle));
        float yaw = MathF.Atan2(-axle.X, axle.Y);
        camber = MathF.Asin(Math.Clamp(-side * axle.Z, -1f, 1f));
        Vector3 forward = Vector3.Normalize(Vector3.Cross(axle, Vector3.UnitZ));
        return new WheelSteering(Vector3.Transform(forward, orientation), Vector3.Transform(axle, orientation),
            Vector3.Transform(pivot.Axis, orientation), Vector3.Transform(pivot.HubToPivot, orientation),
            pivotAngle, wheelPerColumn, pivotAngle - previousPivotAngle, yaw, camber);
    }

    /// <summary>
    /// Couple de colonne du pas : somme sur les roues avant des moments de pivot fois le rapport roue par colonne, au volant, positif
    /// à gauche, publié avec sa partition exacte par source d'effort (vertical, longitudinal, latéral = reste).
    /// </summary>
    public static ForceFeedbackOutput ColumnOutput(in WheelSteering left, in WheelSteering right, in WheelTelemetry frontLeft,
        in WheelTelemetry frontRight, float speedMps, SteeringAssistSpecs? assist = null)
    {
        WheelTelemetry fl = frontLeft, fr = frontRight;
        float leftMoment = fl.SteeringPivotMomentNm, rightMoment = fr.SteeringPivotMomentNm;
        // Virtual work of the mechanical contact efforts on the rack, one contribution per effort. The assistance curve of the manifest
        // (absent = unassisted, T_bt = T_col) splits the column torque: T_col = T_bt + A(T_bt), and the published torque is T_bt.
        // Only contact efforts enter, never a cue.
        double column = SteeringDynamics.ColumnTorque(left.WheelPerColumn, leftMoment) + SteeringDynamics.ColumnTorque(right.WheelPerColumn, rightMoment);
        SteeringAssistSpecs curve = assist.GetValueOrDefault();
        SteeringDynamics.SolveAssist(column, assist is not null, curve.KneeNm, curve.LowSlope, curve.HighSlope, out double bar, out _);
        float torque = (float)bar;
        double vertical = SteeringDynamics.ColumnTorque(left.WheelPerColumn, fl.NormalForcePivotMomentNm) +
            SteeringDynamics.ColumnTorque(right.WheelPerColumn, fr.NormalForcePivotMomentNm);
        double longitudinal = SteeringDynamics.ColumnTorque(left.WheelPerColumn, fl.LongitudinalForcePivotMomentNm) +
            SteeringDynamics.ColumnTorque(right.WheelPerColumn, fr.LongitudinalForcePivotMomentNm);
        if (assist is not null && column != 0d)
        {
            // The partition follows the torque the driver feels: the assistance carries the same share of every source.
            double share = bar / column;
            vertical *= share;
            longitudinal *= share;
        }
        return new ForceFeedbackOutput(torque, leftMoment, rightMoment, true)
        {
            LateralNm = torque - (float)vertical - (float)longitudinal,
            VerticalNm = (float)vertical,
            LongitudinalNm = (float)longitudinal,
            SpeedMps = speedMps
        };
    }
}
