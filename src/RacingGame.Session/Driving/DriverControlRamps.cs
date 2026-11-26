namespace RacingGame.Session.Driving;

internal sealed class DriverControlRamps(float steeringRatio, float maxRoadWheelAngle, float steeringRateRadPerSecond, float wheelbaseMeters,
    float assistLateralAccelerationMps2 = 8f)
{
    private const float DigitalLockSeconds = 0.3f;
    private const float DigitalReturnRateFactor = 1.76f;
    private const float DefaultWheelRotationRangeDegrees = 900f;
    private float _steeringAngle;
    private float _throttle;
    private float _brake;

    /// <summary>Rotation of the physical wheel beyond the vehicle lock at the last step, in steering-wheel radians.</summary>
    public float SteeringLockExcess { get; private set; }

    public void Reset() => _steeringAngle = _throttle = _brake = SteeringLockExcess = 0f;

    public (float SteeringAngle, float Throttle, float Brake) Apply(float deltaSeconds, in DriverObservation observation,
        in NormalizedDrivingControls controls, float throttle, float brake, bool keyboardReverseHeld, float wheelRotationRangeDegrees)
    {
        float steeringLimit = VehicleLock(steeringRatio, maxRoadWheelAngle);
        float steering = Math.Clamp(controls.Steering, -1f, 1f);
        SteeringLockExcess = 0f;
        if (controls.DigitalSteering)
        {
            float roadWheelLimit = GetRoadWheelLimit(in observation);
            float target = steering * roadWheelLimit * steeringRatio;
            // Une touche vaut tout ou rien : le braquage permis, très réduit à haute vitesse, s'atteint en
            // DigitalLockSeconds au plus vite au lieu d'un échelon ; le retour vers le centre reste plus rapide.
            float rate = MathF.Min(steeringRateRadPerSecond, roadWheelLimit / DigitalLockSeconds);
            if (MathF.Abs(target) < MathF.Abs(_steeringAngle) || target * _steeringAngle < 0f) rate *= DigitalReturnRateFactor;
            _steeringAngle = MoveToward(_steeringAngle, target, rate * steeringRatio * deltaSeconds);
        }
        else
        {
            float physical = PhysicalWheelAngle(steering, wheelRotationRangeDegrees);
            _steeringAngle = Math.Clamp(physical, -steeringLimit, steeringLimit);
            SteeringLockExcess = physical - _steeringAngle;
        }

        _throttle = controls.DigitalThrottle || keyboardReverseHeld
            ? MoveToward(_throttle, throttle, (throttle > _throttle ? 2.2f : 3.6f) * deltaSeconds) : throttle;
        _brake = controls.DigitalBrake ? MoveToward(_brake, brake, 8.0f * deltaSeconds) : brake;
        return (Math.Clamp(_steeringAngle, -steeringLimit, steeringLimit), _throttle, _brake);
    }

    /// <summary>
    /// Angle of the physical wheel, in radians, for a calibrated axis spanning the configured lock-to-lock range.
    /// The in-game wheel follows it 1:1 up to the vehicle lock; the remainder is reported for the FFB soft lock.
    /// </summary>
    internal static float PhysicalWheelAngle(float normalizedAxis, float wheelRotationRangeDegrees)
    {
        float range = float.IsFinite(wheelRotationRangeDegrees) ? wheelRotationRangeDegrees : DefaultWheelRotationRangeDegrees;
        float axis = float.IsFinite(normalizedAxis) ? Math.Clamp(normalizedAxis, -1f, 1f) : 0f;
        return axis * MathF.PI * Math.Clamp(range, 180f, 2880f) / 360f;
    }

    /// <summary>Steering-wheel angle, in radians, at which the road wheels reach the vehicle's maximum lock.</summary>
    internal static float VehicleLock(float steeringRatio, float maximumRoadWheelAngle) =>
        steeringRatio * (maximumRoadWheelAngle > 0f ? maximumRoadWheelAngle : 0.52f);

    private float GetRoadWheelLimit(in DriverObservation observation)
    {
        float speed = observation.SpeedMps;
        float fraction = Math.Clamp(speed / 38f, 0f, 1f);
        float smoothFraction = fraction * fraction * (3f - 2f * fraction);
        float looseSurfaceLimit = maxRoadWheelAngle * (1f - 0.42f * smoothFraction);
        if (observation.TarmacWeight is not { } asphaltWeight) return looseSurfaceLimit;

        float lateralAccelerationMps2 = float.IsFinite(assistLateralAccelerationMps2)
            ? Math.Clamp(assistLateralAccelerationMps2, 4f, 40f) : 8f;
        const float slipAllowanceRadians = 0.07f;
        float asphaltLimit = MathF.Atan2(wheelbaseMeters * lateralAccelerationMps2, speed * speed) + slipAllowanceRadians;
        return float.Lerp(looseSurfaceLimit, MathF.Min(looseSurfaceLimit, asphaltLimit), asphaltWeight);
    }

    private static float MoveToward(float from, float to, float amount) =>
        MathF.Abs(to - from) <= amount ? to : from + MathF.Sign(to - from) * amount;
}
