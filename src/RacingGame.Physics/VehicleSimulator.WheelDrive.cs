using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Brakes;
using RacingGame.Physics.Components.Drivetrain;

namespace RacingGame.Physics;

/// <summary>Wheel side of the drivetrain: differentials and wheel-speed prediction, called back by <see cref="PowertrainModel"/>.</summary>
public sealed partial class VehicleSimulator
{
    private void DistributeWheelTorque(float totalTorque, float frontDriveShare, float dt, Span<float> wheelDriveTorques)
    {
        float frontSpeed = (_wheelAngularSpeed[0] + _wheelAngularSpeed[1]) * 0.5f;
        float rearSpeed = (_wheelAngularSpeed[2] + _wheelAngularSpeed[3]) * 0.5f;
        float frontTorque = frontDriveShare == 0.5f
            ? GetCenterDifferentialFrontTorque(totalTorque, frontSpeed, rearSpeed, dt)
            : totalTorque * frontDriveShare;
        float rearTorque = totalTorque - frontTorque;
        wheelDriveTorques[0] = _specs.Drivetrain == Drivetrain.Rwd ? 0f :
            GetLeftWheelTorque(frontTorque, _wheelAngularSpeed[0] - _wheelAngularSpeed[1], in _specs.FrontDifferential, dt);
        wheelDriveTorques[1] = frontTorque - wheelDriveTorques[0];
        wheelDriveTorques[2] = _specs.Drivetrain == Drivetrain.Fwd ? 0f :
            GetLeftWheelTorque(rearTorque, _wheelAngularSpeed[2] - _wheelAngularSpeed[3], in _specs.RearDifferential, dt);
        wheelDriveTorques[3] = rearTorque - wheelDriveTorques[2];
    }

    private void PredictNextWheelSpeeds(ReadOnlySpan<float> wheelDriveTorques, ReadOnlySpan<float> resistanceTorques,
        float dt, Span<float> nextSpeeds)
    {
        for (int wheel = 0; wheel < nextSpeeds.Length; wheel++)
        {
            float brake = GetWheelBrakeTorque(wheel);
            nextSpeeds[wheel] = PredictWheelSpeed(wheel, _wheelAngularSpeed[wheel], wheelDriveTorques[wheel], brake,
                resistanceTorques[wheel], dt, out _);
        }
    }

    private float PredictWheelSpeed(int wheel, float wheelSpeed, float driveTorque, float brakeTorque, float resistanceTorque,
        float dt, out float brakeDelta)
    {
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float freeSpeed = wheelSpeed + (driveTorque - resistanceTorque) / inertia * dt;
        brakeDelta = MathF.Min(MathF.Abs(freeSpeed), brakeTorque / inertia * dt);
        return Math.Clamp(MathF.CopySign(MathF.Abs(freeSpeed) - brakeDelta, freeSpeed), -260f, 260f);
    }

    private float GetLeftWheelTorque(float axleTorque, float leftRightSpeed, in ActiveDiffConfig diff, float dt)
    {
        bool driving = axleTorque * _powertrain.Gearbox.EngagedGear > 0f;
        float limit;
        if (diff.RampLsd is { } ramp)
        {
            limit = RampLimitedSlip.Limit(ramp, driving, axleTorque);
        }
        else
        {
            float lockPercent = driving ? diff.AccelerationLockPercent : diff.DecelerationLockPercent;
            float rampLock = Math.Clamp(lockPercent * 0.01f * diff.AxleSpeedDifferenceSensitivity, 0f, 1f);
            limit = diff.PreloadNm + MathF.Abs(axleTorque) * rampLock * 0.3f;
        }

        float transfer = LimitDifferentialTransfer(leftRightSpeed, limit, _wheelInertiaKgM2, dt);
        return axleTorque * 0.5f - transfer;
    }

    private float GetCenterDifferentialFrontTorque(float totalTorque, float frontSpeed, float rearSpeed, float dt)
    {
        float speedDifference = frontSpeed - rearSpeed;
        if (_specs.CenterViscousCouplingNmPerRadPerSec > 0f)
        {
            float viscousLimit = MathF.Min(MathF.Abs(speedDifference) * _specs.CenterViscousCouplingNmPerRadPerSec, MathF.Abs(totalTorque) * 0.4f);
            return totalTorque * 0.5f - LimitDifferentialTransfer(speedDifference, viscousLimit, _wheelInertiaKgM2 * 2f, dt);
        }

        float limit = _specs.CenterDifferential.PreloadNm + MathF.Abs(totalTorque) * ComputeCenterLock(speedDifference) * 0.25f;
        return totalTorque * 0.5f - LimitDifferentialTransfer(speedDifference, limit, _wheelInertiaKgM2 * 2f, dt);
    }

    private float ComputeCenterLock(float speedDifference)
    {
        ActiveDiffConfig diff = _specs.CenterDifferential;
        float acceleration = diff.AccelerationLockPercent * 0.01f * _inputs.Throttle * diff.ThrottleSensitivity;
        float deceleration = diff.DecelerationLockPercent * 0.01f * _inputs.Brake * diff.BrakeSensitivity;
        float turnRelease = Math.Clamp(MathF.Abs(_inputs.SteeringWheelAngleRad) / MathF.Max(_specs.SteeringRatio * 0.5f, 0.1f), 0f, 1f) * diff.SteeringSensitivity;
        float speedCorrection = Math.Clamp(MathF.Abs(speedDifference) * diff.AxleSpeedDifferenceSensitivity * 0.03f, 0f, 0.2f);
        return Math.Clamp(acceleration + deceleration - turnRelease + speedCorrection, 0f, 1f);
    }

    // An isolated pair must not reverse its relative speed in one step solely due to locking.
    private static float LimitDifferentialTransfer(float speedDifference, float torqueLimit, float sideInertia, float dt) =>
        Math.Clamp(speedDifference * sideInertia / (2f * dt), -torqueLimit, torqueLimit);

    private void UpdateWheelRotation(int wheel, float driveTorque, float brakeTorque, float resistanceTorque, float dt)
    {
        float wheelSpeed = _wheelAngularSpeed[wheel];
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float nextSpeed = PredictWheelSpeed(wheel, wheelSpeed, driveTorque, brakeTorque, resistanceTorque, dt, out float brakeDelta);
        float brakeHeatWatts = (brakeDelta * inertia / dt) * (MathF.Abs(wheelSpeed) + MathF.Abs(nextSpeed)) * 0.5f;
        if (_specs.BrakeThermal is { } thermal)
        {
            BrakeDiscThermalSpecs disc = wheel < 2 ? thermal.Front : thermal.Rear;
            _brakeDiscTempC[wheel] = (float)BrakeThermal.StepTemperature(_brakeDiscTempC[wheel], _tireAirC, brakeHeatWatts, _velocity.Length(), dt,
                disc.DiscMassKg, disc.SpecificHeatJPerKgK, disc.CoolingAreaM2, disc.ConvectionBaseWPerM2K, disc.ConvectionSpeedCoefficient,
                disc.Emissivity, disc.HeatToDiscFraction, disc.MaxTemperatureC);
        }
        else
            _brakeDiscTempC[wheel] = Math.Clamp(_brakeDiscTempC[wheel] +
                (brakeHeatWatts / 7000f - (_brakeDiscTempC[wheel] - 20f) * 0.003f) * dt, 20f, 950f);
        _wheelAngularSpeed[wheel] = nextSpeed;
        float spinDelta = nextSpeed * dt;
        _wheelSpinDelta[wheel] = spinDelta;
        _wheelSpinAngle[wheel] = MathF.IEEERemainder(_wheelSpinAngle[wheel] + spinDelta, MathF.Tau) is var a && a < 0f ? a + MathF.Tau : a;
    }
}
