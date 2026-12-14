using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Pure ramp-type limited-slip calculation.</summary>
internal static class RampLimitedSlip
{
    /// <summary>Torque difference limit between the two wheels of the axle.</summary>
    internal static float Limit(in RampLimitedSlipSpecs specs, bool driving, float axleTorque) =>
        0.5f * (specs.PreloadNm + (driving ? specs.PowerLockFraction : specs.CoastLockFraction) * MathF.Abs(axleTorque));
}
