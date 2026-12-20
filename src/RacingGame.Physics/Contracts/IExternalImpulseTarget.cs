using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>
/// Optional capability of a solver: receives the effect of a contact resolved elsewhere, on a copy of the car (ghost body). ISO 8855 world
/// coordinates, SI units.
/// </summary>
public interface IExternalImpulseTarget
{
    /// <summary>
    /// Accumulates a linear impulse (N·s), an angular impulse about the reference position of the car (N·m·s) and a translation (m). The
    /// effect on the velocities, through the mass and the inertia of the chassis, and the translation are applied at the start of the next step.
    /// </summary>
    void ApplyExternalImpulse(Vector3 linearNs, Vector3 angularNmsAboutPosition, Vector3 shiftMeters);
}
