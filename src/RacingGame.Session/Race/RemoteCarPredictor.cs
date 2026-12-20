using System.Numerics;

namespace RacingGame.Session.Race;

/// <summary>Model used to extrapolate a remote car from its last received sample (docs/plans/archives/138-multijoueur-reseau-simule/contrat-prediction.md, section 2).</summary>
public enum RemoteCarModel
{
    /// <summary>Constant velocity.</summary>
    M0,
    /// <summary>Constant turn rate and constant longitudinal acceleration.</summary>
    M1,
    /// <summary>M1 with the yaw rate pulled toward the one the steering commands.</summary>
    M2,
}

/// <summary>
/// Extrapolates a remote car from the samples received (position and velocity at the center of mass, orientation, yaw rate, steering of the road wheels).
/// ISO 8855 world coordinates (z up), SI units; no allocation after the construction.
/// </summary>
public sealed class RemoteCarPredictor
{
    /// <summary>Model chosen by the prediction scenario (prompt 04 of the plan 138).</summary>
    public const RemoteCarModel Model = RemoteCarModel.M1;

    private const float MaxSubStepSeconds = .005f, MaxIntervalSeconds = .25f, MinCourseSpeedMps = 1f;
    private const float YawRelaxationSeconds = .15f, GainWindowSeconds = 2f, MinSteerSpeedProduct = .5f;
    private const float InitialGain = 1f / 2.5f, MaxGain = 2f / 2.5f;

    private readonly float _stepSeconds;
    private bool _hasSample;
    private long _step;
    private Vector3 _position, _velocity, _angular;
    private Quaternion _orientation = Quaternion.Identity;
    private float _speed, _course, _yawRate, _steer, _acceleration, _gain = InitialGain;

    public RemoteCarPredictor(SimulationRate rate, RemoteCarModel model = Model)
    {
        _stepSeconds = rate.StepDeltaSeconds;
        Active = model;
    }

    /// <summary>Model in use.</summary>
    public RemoteCarModel Active { get; }

    public bool HasSample => _hasSample;

    /// <summary>Step of the last sample.</summary>
    public long SampleStep => _step;

    /// <summary>Gain of the yaw rate per unit of speed and steering (1/m), learnt by M2.</summary>
    public float Gain => _gain;

    /// <summary>Filtered longitudinal acceleration (m/s2).</summary>
    public float Acceleration => _acceleration;

    /// <summary>Forgets every sample.</summary>
    public void Reset()
    {
        _hasSample = false;
        _acceleration = 0f;
        _gain = InitialGain;
    }

    /// <summary>Takes the sample received for the end of <paramref name="step"/>: pose and velocities of the center of mass, steering of the road wheels (rad).</summary>
    public void AddSample(long step, Vector3 position, Quaternion orientation, Vector3 velocity, Vector3 angularVelocity, float steerRoadWheelRad)
    {
        float speed = MathF.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y);
        float yaw = angularVelocity.Z;
        float course = speed > MinCourseSpeedMps ? MathF.Atan2(velocity.Y, velocity.X) : YawOf(orientation);
        if (_hasSample)
        {
            float dt = (step - _step) * _stepSeconds;
            if (dt > 0f && dt <= MaxIntervalSeconds)
            {
                _acceleration = .5f * _acceleration + .5f * ((speed - _speed) / dt);
                float product = speed * steerRoadWheelRad;
                if (MathF.Abs(product) > MinSteerSpeedProduct)
                    _gain = Math.Clamp(_gain + (yaw / product - _gain) * MathF.Min(1f, dt / GainWindowSeconds), 0f, MaxGain);
            }
        }
        _step = step;
        _position = position;
        _orientation = orientation;
        _velocity = velocity;
        _angular = angularVelocity;
        _speed = speed;
        _course = course;
        _yawRate = yaw;
        _steer = steerRoadWheelRad;
        _hasSample = true;
    }

    /// <summary>Pose and velocities predicted at the end of <paramref name="step"/> (center of mass). Without sample: identity at the origin.</summary>
    public void Predict(long step, out Vector3 position, out Quaternion orientation, out Vector3 velocity, out Vector3 angularVelocity)
    {
        if (!_hasSample)
        {
            position = default; orientation = Quaternion.Identity; velocity = default; angularVelocity = default;
            return;
        }
        float tau = (step - _step) * _stepSeconds;
        if (Active == RemoteCarModel.M0 || tau <= 0f)
        {
            position = _position + _velocity * tau;
            float rate = _angular.Length();
            orientation = rate < 1e-6f ? _orientation
                : Quaternion.Normalize(Quaternion.Concatenate(_orientation, Quaternion.CreateFromAxisAngle(_angular / rate, rate * tau)));
            velocity = _velocity;
            angularVelocity = _angular;
            return;
        }
        int substeps = Math.Max(1, (int)MathF.Ceiling(tau / MaxSubStepSeconds));
        float h = tau / substeps;
        float x = _position.X, y = _position.Y, heading = _course;
        float stopTime = _acceleration < 0f ? _speed / -_acceleration : float.PositiveInfinity;
        bool commanded = Active == RemoteCarModel.M2;
        for (int i = 0; i < substeps; i++)
        {
            float t0 = i * h, t1 = t0 + h;
            // Distance covered: mean speed over the part of the interval before the car stops.
            float tEnd = MathF.Min(t1, stopTime);
            float distance = tEnd > t0 ? (_speed + _acceleration * .5f * (t0 + tEnd)) * (tEnd - t0) : 0f;
            float tMid = t0 + .5f * h;
            float mid;
            float yawRate;
            if (commanded)
            {
                float speedMid = MathF.Max(0f, _speed + _acceleration * tMid);
                float target = _gain * speedMid * _steer;
                yawRate = target + (_yawRate - target) * MathF.Exp(-tMid / YawRelaxationSeconds);
            }
            else yawRate = _yawRate;
            mid = heading + .5f * yawRate * h;
            x += distance * MathF.Cos(mid);
            y += distance * MathF.Sin(mid);
            heading += yawRate * h;
        }
        float speedEnd = MathF.Max(0f, _speed + _acceleration * tau);
        float yawEnd = _yawRate;
        if (commanded)
        {
            float target = _gain * speedEnd * _steer;
            yawEnd = target + (_yawRate - target) * MathF.Exp(-tau / YawRelaxationSeconds);
        }
        position = new Vector3(x, y, _position.Z + _velocity.Z * tau);
        orientation = Quaternion.Normalize(Quaternion.Concatenate(_orientation, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading - _course)));
        velocity = new Vector3(speedEnd * MathF.Cos(heading), speedEnd * MathF.Sin(heading), _velocity.Z);
        angularVelocity = new Vector3(_angular.X, _angular.Y, yawEnd);
    }

    private static float YawOf(Quaternion q) =>
        MathF.Atan2(2f * (q.W * q.Z + q.X * q.Y), 1f - 2f * (q.Y * q.Y + q.Z * q.Z));
}
