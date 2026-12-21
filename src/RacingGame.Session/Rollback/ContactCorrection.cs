using System.Numerics;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Correction d'un contact résolu au pas <paramref name="ContactStep"/> : elle modifie le contact en attente du pas <c>ContactStep + 1</c>.
/// Une impulsion provisoire à retirer est une correction de signe opposé.
/// </summary>
public readonly record struct ContactCorrection(long ContactStep, Vector3 LinearDeltaV, Vector3 AngularDeltaW, Vector3 PositionShift)
{
    /// <summary>Premier pas qui subit la correction.</summary>
    public long FirstStep => ContactStep + 1;
}
