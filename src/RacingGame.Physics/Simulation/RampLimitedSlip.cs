using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Simulation;

/// <summary>Pure ramp-type limited-slip calculation (plan 28, contrat-rampes.md).</summary>
internal static class RampLimitedSlip
{
    /// <summary>Torque difference limit between the two wheels of the axle.</summary>
    internal static float Limit(in RampLimitedSlipSpecs specs, bool driving, float axleTorque) =>
        throw new NotImplementedException("plan 28, prompt 03");
}
