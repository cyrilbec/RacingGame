using System.Diagnostics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Driver inputs read by the centre differential lock.</summary>
internal readonly record struct CenterDriverInputs(float Throttle, float Brake, float SteeringWheelAngleRad, float SteeringRatio);

/// <summary>Pure axle and centre differential torque split (wheel side of the drivetrain).</summary>
internal static class DifferentialModel
{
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
                    // Same convention as RampLimitedSlip: the lock torque (left minus right) is the sum of the preload and the
                    // ramp term, and each side carries half of it.
                    limit = 0.5f * (diff.PreloadNm + MathF.Abs(axleTorque) * rampLock * diff.ClutchRampLockFraction);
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
            // A viscous coupling transmits c·Δω whatever the input torque; LimitTransfer only keeps it from reversing the speed difference.
            float viscousLimit = MathF.Abs(speedDifference) * viscousNmPerRadPerSec;
            return totalTorque * 0.5f - LimitTransfer(speedDifference, viscousLimit, sideInertiaKgM2, dt);
        }

        float limit = diff.PreloadNm + MathF.Abs(totalTorque) * ComputeCenterLock(diff, inputs, speedDifference) * diff.CenterLockFraction;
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
        float speedCorrection = Math.Clamp(MathF.Abs(speedDifference) * diff.AxleSpeedDifferenceSensitivity * diff.CenterSpeedGain, 0f, diff.CenterSpeedCorrectionMax);
        return Math.Clamp(acceleration + deceleration - turnRelease + speedCorrection, 0f, 1f);
    }
}
