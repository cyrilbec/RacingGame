using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly FrontPivot[] _frontPivots = new FrontPivot[2];
    private readonly float[] _previousPivotAngle = new float[2];
    private readonly float[] _treadTwist = new float[2];
    private float _steeringReferenceCompression;
    private float _ackermannSpread;
    private Vector4? _wheelSteeringAngles;
    private Vector4? _wheelCamberAngles;
    private ForceFeedbackOutput? _steeringOutput;

    private readonly record struct FrontPivot(SteeringWheelGeometry Settings, Vector3 Axis, Vector3 HubToPivot);

    private readonly record struct WheelSteering(Vector3 Forward, Vector3 Axle, Vector3 PivotAxis = default,
        Vector3 HubToPivot = default, float PivotAngle = 0f, float WheelPerColumn = 0f, float TreadTwistDelta = 0f,
        float Yaw = 0f, float Camber = 0f);

    private float CentralSteeringAngle => Math.Clamp(_inputs.SteeringWheelAngleRad / _specs.SteeringRatio,
        -_specs.EffectiveMaximumRoadWheelAngleRadians, _specs.EffectiveMaximumRoadWheelAngleRadians);

    /// <summary>Inward lean of a wheel against the ground (rad, positive = top towards the car axis): axle against the
    /// contact normal, so suspension geometry, body roll and banking count. Zero when the axle's tire model uses no camber.</summary>
    private float GetInwardCamber(int wheel, Vector3 axle, Vector3 normal)
    {
        TireModelSettings tire = _specs.GetTireModel(wheel < 2);
        if (!tire.UsesCamber) return 0f;
        float side = (wheel & 1) == 0 ? 1f : -1f;
        float inward = MathF.Asin(Math.Clamp(side * Vector3.Dot(axle, normal), -1f, 1f));
        // Front wheels with steering geometry already carry their static camber in the axle.
        return wheel < 2 && _specs.Steering.HasValue || _hasKinematics && _kinematicWheels[wheel].Active
            ? inward : inward - tire.StaticCamberRadians;
    }

    private void ConfigureSteering()
    {
        if (_specs.Steering is not { } steering) return;
        _steeringReferenceCompression = _specs.EstimateStaticRideHeight(true).SuspensionCompressionMeters;
        _ackermannSpread = steering.AckermannFraction * _specs.FrontTrackMeters / (2f * _specs.WheelbaseMeters);
        for (int wheel = 0; wheel < _frontPivots.Length; wheel++)
        {
            SteeringWheelGeometry geometry = steering.GetWheel(wheel);
            float side = wheel == 0 ? 1f : -1f;
            float inclination = MathF.Tan(geometry.KingpinInclinationRadians);
            Vector3 axis = Vector3.Normalize(new(-MathF.Tan(geometry.CasterRadians), -side * inclination, 1f));
            // At nominal ground height the axis intersects ahead of the tire center and
            // is inboard by the specified scrub radius. The whole line follows the hub guide.
            Vector3 hubToPivot = new(0f, -side * (geometry.ScrubRadiusMeters + _specs.FrontWheelRadiusMeters * inclination), 0f);
            _frontPivots[wheel] = new(geometry, axis, hubToPivot);
        }
    }

    private void ResetSteering()
    {
        Array.Clear(_treadTwist);
        if (!_specs.Steering.HasValue)
        {
            _steeringOutput = null;
            _wheelSteeringAngles = _wheelCamberAngles = null;
            return;
        }

        _steeringOutput = default(ForceFeedbackOutput);
        WheelSteering left, right;
        if (_rackSteering)
        {
            UpdateKinematicPoses();
            left = RackWheelSteering(0);
            right = RackWheelSteering(1);
        }
        else
        {
            (float sin, float cos) = MathF.SinCos(CentralSteeringAngle);
            left = GetFrontWheelSteering(0, sin, cos, _suspensionCompression[0]);
            right = GetFrontWheelSteering(1, sin, cos, _suspensionCompression[1]);
        }
        StoreSteeringGeometry(in left, in right);
    }

    private WheelSteering GetFrontWheelSteering(int wheel, float sin, float cos, float compression)
    {
        FrontPivot pivot = _frontPivots[wheel];
        SteeringWheelGeometry geometry = pivot.Settings;
        float side = wheel == 0 ? 1f : -1f;
        float bump = compression - _steeringReferenceCompression;
        float denominator = cos - side * _ackermannSpread * sin;
        float leverage = geometry.Leverage + bump * geometry.LeverageGainPerMeter;
        float steer = MathF.Atan2(sin, denominator) * leverage;
        float toe = geometry.ToeRadians + bump * geometry.ToeGainRadiansPerMeter;
        float pivotAngle = Math.Clamp(steer, -geometry.MaxPivotAngleRadians, geometry.MaxPivotAngleRadians) - side * toe;
        // Virtual work through the rigid linkage uses the derivative of the Ackermann
        // mapping. Extend it up to the lock so the road can still push back at full steer.
        float wheelPerColumn = leverage / ((sin * sin + denominator * denominator) * _specs.SteeringRatio);
        float camber = geometry.CamberRadians + bump * geometry.CamberGainRadiansPerMeter;
        (float camberSin, float camberCos) = MathF.SinCos(camber);
        Vector3 axle = Vector3.Transform(new Vector3(0f, camberCos, -side * camberSin),
            Quaternion.CreateFromAxisAngle(pivot.Axis, pivotAngle));
        float yaw = MathF.Atan2(-axle.X, axle.Y);
        camber = MathF.Asin(Math.Clamp(-side * axle.Z, -1f, 1f));
        Vector3 forward = Vector3.Normalize(Vector3.Cross(axle, Vector3.UnitZ));
        return new WheelSteering(Vector3.Transform(forward, _orientation), Vector3.Transform(axle, _orientation),
            Vector3.Transform(pivot.Axis, _orientation), Vector3.Transform(pivot.HubToPivot, _orientation),
            pivotAngle, wheelPerColumn, pivotAngle - _previousPivotAngle[wheel], yaw, camber);
    }

    private void StoreSteeringGeometry(in WheelSteering left, in WheelSteering right)
    {
        _previousPivotAngle[0] = left.PivotAngle;
        _previousPivotAngle[1] = right.PivotAngle;
        _wheelSteeringAngles = new(left.Yaw, right.Yaw, 0f, 0f);
        _wheelCamberAngles = new(left.Camber, right.Camber, 0f, 0f);
    }

    private void UpdateSteeringTorque(in WheelSteering left, in WheelSteering right, float dt)
    {
        if (_specs.Steering is null) return;
        ForceFeedbackOutput output = BuildSteeringOutput(in left, in right);
        _steeringOutput = float.IsFinite(output.SteeringWheelTorqueNm) && float.IsFinite(output.LateralNm) &&
            float.IsFinite(output.VerticalNm) && float.IsFinite(output.LongitudinalNm) ? output : default(ForceFeedbackOutput);
        StoreSteeringGeometry(in left, in right);
    }

    private float UpdateTreadTwist(int wheel, float twistDelta, float relativeLoad, float frictionForce,
        float gripUtilization, float staticBlend, float speed, float dt)
    {
        if (wheel >= 2 || _specs.Steering is not { } steering) return 0f;
        float stiffness = steering.StaticTwistStiffnessNmPerRad * relativeLoad;
        if (stiffness <= 0f || staticBlend <= 0f)
        {
            _treadTwist[wheel] = 0f;
            return 0f;
        }

        // Rolling or sliding exchanges the deformed tread in the patch, in either direction.
        float relaxationLength = MathF.Max(.02f, _specs.ContactPatchHalfLengthMeters * 2f);
        float twist = (_treadTwist[wheel] + twistDelta) * MathF.Exp(-speed * dt / relaxationLength);
        float remainingGrip = MathF.Sqrt(MathF.Max(0f, 1f - gripUtilization * gripUtilization));
        float limit = frictionForce * steering.StaticTwistFrictionRadiusMeters * remainingGrip / stiffness;
        _treadTwist[wheel] = Math.Clamp(twist, -limit, limit);
        return -_treadTwist[wheel] * stiffness * staticBlend;
    }
}
