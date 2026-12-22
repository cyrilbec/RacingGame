using System.Numerics;
using RacingGame.Session;

namespace RacingGame.AI;

public sealed partial class AiDriver
{
    /// <summary>Steering of the tuned controller: the historical terms with the gains and refinements of <paramref name="tune"/>.</summary>
    private float TuneSteering(AiDriverTuning tune, float dt, in DriverKinematics body, float speed, float pathCurvature, float lateralError, float headingError)
    {
        float steer = MathF.Atan(_specs.WheelbaseMeters * pathCurvature) + tune.HeadingGain * headingError;
        if (tune.UndersteerLearnSeconds > 0f)
        {
            // What the car needed beyond the kinematic angle for the lateral acceleration it had: the understeer gradient, averaged over the corners driven.
            float ay = speed * body.YawRateRadPerSec;
            if (speed > 15f && MathF.Abs(ay) > 2.5f && _hasSteer)
            {
                float needed = _lastSteer - MathF.Atan(_specs.WheelbaseMeters * body.YawRateRadPerSec / speed);
                float weight = Math.Clamp((MathF.Abs(ay) - 2.5f) / 5f, 0f, 1f);
                _understeerGradient += Math.Clamp(dt / tune.UndersteerLearnSeconds, 0f, 1f) * weight * (Math.Clamp(needed / ay, 0f, .03f) - _understeerGradient);
            }
            steer += _understeerGradient * speed * speed * pathCurvature;
        }
        else if (tune.UndersteerRadPerMps2 != 0f) steer += tune.UndersteerRadPerMps2 * speed * speed * pathCurvature;
        steer -= tune.YawGain * _filteredYawError;
        if (tune.LateralIntegralGain != 0f)
        {
            _lateralIntegral = _lateralIntegral * MathF.Exp(-dt / tune.LateralIntegralLeakSeconds) + lateralError * dt;
            _lateralIntegral = Math.Clamp(_lateralIntegral, -1.5f, 1.5f);
            steer += tune.LateralIntegralGain * _lateralIntegral;
        }
        _understeerActive = false;
        if (speed > 8f && (tune.SlipGuardMarginDegrees >= 0f || tune.UndersteerLiftPerSecond > 0f))
        {
            Vector3 local = Vector3.Transform(body.LinearVelocityMps, Quaternion.Inverse(body.Orientation));
            float beta = MathF.Atan2(local.Y + _specs.FrontAxleOffsetMeters * body.YawRateRadPerSec, MathF.Max(local.X, 1f));
            float wheelAngle = steer;
            FrontSlipRad = wheelAngle - beta;
            float limit = (_specs.TarmacDryProfile.PeakSlipAngleRadians + MathF.Max(0f, tune.SlipGuardMarginDegrees) * MathF.PI / 180f);
            float clamped = Math.Clamp(wheelAngle, beta - limit, beta + limit);
            if (MathF.Abs(clamped - wheelAngle) > 1e-4f)
            {
                _understeerActive = true;
                if (tune.SlipGuardMarginDegrees >= 0f) steer = clamped;
            }
            FrontSlipRad = steer - beta;
        }
        if (tune.UndersteerLiftPerSecond > 0f)
        {
            _understeerFactor = _understeerActive
                ? MathF.Max(tune.UndersteerLiftFloor, _understeerFactor - tune.UndersteerLiftPerSecond * dt)
                : MathF.Min(1f, _understeerFactor + tune.UndersteerRecoverPerSecond * dt);
        }
        _lastSteer = steer;
        _hasSteer = true;
        return steer;
    }

    /// <summary>Closes the throttle while the engine runs faster than the wheels would turn it (the driven wheels spin).</summary>
    private float LimitWheelspin(AiDriverTuning tune, float throttle, in DriverObservation observation)
    {
        float[] ratios = _specs.ForwardGearRatios!;
        if (_gear < 1 || _gear > ratios.Length || _shiftCooldown > 0f || observation.ForwardSpeedMps < 8f) return throttle;
        float expected = observation.ForwardSpeedMps / (_specs.WheelRadiusMeters * .97f) * 60f / MathF.Tau * ratios[_gear - 1] * _specs.FinalDriveRatio;
        float spin = observation.EngineRpm / MathF.Max(expected, 1f) - 1f;
        return spin > tune.WheelspinTolerance ? MathF.Max(0f, throttle - tune.WheelspinGain * (spin - tune.WheelspinTolerance)) : throttle;
    }

    /// <summary>Closes the throttle once the rear axle slides beyond the limit of the tuning (the driver feels the tail step out).</summary>
    private float LimitRearSlip(AiDriverTuning tune, float throttle, in DriverKinematics body)
    {
        Vector3 local = Vector3.Transform(body.LinearVelocityMps, Quaternion.Inverse(body.Orientation));
        float rearSlip = MathF.Abs(MathF.Atan2(local.Y + _specs.RearAxleOffsetMeters * body.YawRateRadPerSec, MathF.Max(local.X, 1f)));
        float over = rearSlip - tune.RearSlipLimitDegrees * MathF.PI / 180f;
        return over > 0f ? MathF.Max(0f, throttle - tune.RearSlipGain * over) : throttle;
    }
}
