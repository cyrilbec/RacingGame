namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Locked axle (spool): transmits the torque that makes both wheel speeds equal at the end of the step, tire resistance included.</summary>
internal static class SpoolDifferential
{
    /// <summary>
    /// Left wheel torque of a spool axle. The right wheel receives <paramref name="axleTorque"/> minus this value.
    /// Solving <c>Δω' = Δω + (T_L − R_L − T_R + R_R)·dt/I = 0</c> with <c>T_L + T_R = axleTorque</c> gives
    /// <c>T_L = ½·(axleTorque + ΔR) − Δω·I/(2·dt)</c>, where <c>ΔR = R_L − R_R</c> is the tire resistance torque difference.
    /// </summary>
    internal static float AxleLeftTorque(float axleTorque, float leftRightSpeed, float resistanceDifference,
        float sideInertiaKgM2, float dt) =>
        0.5f * (axleTorque + resistanceDifference) - leftRightSpeed * sideInertiaKgM2 / (2f * dt);
}
