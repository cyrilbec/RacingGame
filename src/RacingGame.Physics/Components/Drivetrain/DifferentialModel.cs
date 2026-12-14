using System.Diagnostics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Driver inputs read by the centre differential lock.</summary>
internal readonly record struct CenterDriverInputs(float Throttle, float Brake, float SteeringWheelAngleRad, float SteeringRatio);

/// <summary>Pure axle and centre differential torque split (wheel side of the drivetrain).</summary>
internal static class DifferentialModel
{
    /// <summary>Fraction of axle torque locked by the clutch-pack ramp.</summary>
    internal const float ClutchRampLockFraction = 0.3f;
    /// <summary>Fraction of total torque locked by the centre differential.</summary>
    internal const float CenterLockFraction = 0.25f;
    /// <summary>Viscous coupling torque cap as a fraction of total torque.</summary>
    internal const float ViscousTorqueFraction = 0.4f;
    /// <summary>Centre lock gain per rad/s of front-rear speed difference.</summary>
    internal const float CenterSpeedGain = 0.03f;
    /// <summary>Upper bound of the centre lock speed correction.</summary>
    internal const float CenterSpeedCorrectionMax = 0.2f;

    /// <summary>Left wheel torque of an axle: half the axle torque minus the locking transfer. <paramref name="resistanceDifference"/> (left minus right tire resistance, N·m) is read by the spool only.</summary>
    internal static float AxleLeftTorque(in ActiveDiffConfig diff, bool driving, float axleTorque, float leftRightSpeed,
        float sideInertiaKgM2, float dt, float resistanceDifference = 0f)
    {
        float limit;
        switch (diff.Kind)
        {
            case DifferentialKind.Clutch:
                if (diff.RampLsd is { } ramp)
                {
                    limit = RampLimitedSlip.Limit(ramp, driving, axleTorque);
                }
                else
                {
                    float lockPercent = driving ? diff.AccelerationLockPercent : diff.DecelerationLockPercent;
                    float rampLock = Math.Clamp(lockPercent * 0.01f * diff.AxleSpeedDifferenceSensitivity, 0f, 1f);
                    limit = diff.PreloadNm + MathF.Abs(axleTorque) * rampLock * ClutchRampLockFraction;
                }
                break;
            case DifferentialKind.Spool:
                return SpoolDifferential.AxleLeftTorque(axleTorque, leftRightSpeed, resistanceDifference, sideInertiaKgM2, dt);
            default:
                throw new UnreachableException();
        }

        float transfer = LimitTransfer(leftRightSpeed, limit, sideInertiaKgM2, dt);
        return axleTorque * 0.5f - transfer;
    }

    /// <summary>Front share of the total torque through the centre differential (viscous coupling or locking).</summary>
    internal static float CenterFrontTorque(in ActiveDiffConfig diff, float viscousNmPerRadPerSec, in CenterDriverInputs inputs,
        float totalTorque, float frontSpeed, float rearSpeed, float sideInertiaKgM2, float dt)
    {
        float speedDifference = frontSpeed - rearSpeed;
        if (viscousNmPerRadPerSec > 0f)
        {
            float viscousLimit = MathF.Min(MathF.Abs(speedDifference) * viscousNmPerRadPerSec, MathF.Abs(totalTorque) * ViscousTorqueFraction);
            return totalTorque * 0.5f - LimitTransfer(speedDifference, viscousLimit, sideInertiaKgM2, dt);
        }

        float limit = diff.PreloadNm + MathF.Abs(totalTorque) * ComputeCenterLock(diff, inputs, speedDifference) * CenterLockFraction;
        return totalTorque * 0.5f - LimitTransfer(speedDifference, limit, sideInertiaKgM2, dt);
    }

    // An isolated pair must not reverse its relative speed in one step solely due to locking.
    internal static float LimitTransfer(float speedDifference, float torqueLimit, float sideInertia, float dt) =>
        Math.Clamp(speedDifference * sideInertia / (2f * dt), -torqueLimit, torqueLimit);

    private static float ComputeCenterLock(in ActiveDiffConfig diff, in CenterDriverInputs inputs, float speedDifference)
    {
        float acceleration = diff.AccelerationLockPercent * 0.01f * inputs.Throttle * diff.ThrottleSensitivity;
        float deceleration = diff.DecelerationLockPercent * 0.01f * inputs.Brake * diff.BrakeSensitivity;
        float turnRelease = Math.Clamp(MathF.Abs(inputs.SteeringWheelAngleRad) / MathF.Max(inputs.SteeringRatio * 0.5f, 0.1f), 0f, 1f) * diff.SteeringSensitivity;
        float speedCorrection = Math.Clamp(MathF.Abs(speedDifference) * diff.AxleSpeedDifferenceSensitivity * CenterSpeedGain, 0f, CenterSpeedCorrectionMax);
        return Math.Clamp(acceleration + deceleration - turnRelease + speedCorrection, 0f, 1f);
    }
}
