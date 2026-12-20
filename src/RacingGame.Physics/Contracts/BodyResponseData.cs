using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>
/// Response of a car body to a force or an impulse, in body coordinates: inverse mass, first moment of the wheels, inertia and its inverse
/// (diagonal terms, then the off-diagonal terms xy, xz, yz). The one formula shared by the solver and by the ghost bodies of the session.
/// Same layout as the data saved in the state of the solver (six vectors).
/// </summary>
public readonly record struct BodyResponseData(
    Vector3 InverseMass, Vector3 WheelFirstMoment,
    Vector3 InverseInertiaDiagonal, Vector3 InverseInertiaOffDiagonal,
    Vector3 InertiaDiagonal, Vector3 InertiaOffDiagonal)
{
    internal BodyResponseData(Vector3 inverseMass, Vector3 wheelFirstMoment, ChassisInertia inverseInertia, ChassisInertia inertia)
        : this(inverseMass, wheelFirstMoment, inverseInertia.Diagonal, inverseInertia.OffDiagonal, inertia.Diagonal, inertia.OffDiagonal) { }

    /// <summary>Linear and angular response (body coordinates) to a force and a moment (or an impulse and its angular impulse).</summary>
    public (Vector3 Linear, Vector3 Angular) Solve(Vector3 localImpulse, Vector3 localArm)
    {
        Vector3 uncoupled = localImpulse * InverseMass;
        Vector3 angular = ApplyInverseInertia(localArm - Vector3.Cross(WheelFirstMoment, Transverse(uncoupled)));
        Vector3 linear = uncoupled - Transverse(Vector3.Cross(angular, WheelFirstMoment)) * InverseMass;
        return (linear, angular);
    }

    /// <summary>Inertia times a vector (body coordinates).</summary>
    public Vector3 ApplyInertia(Vector3 vector) => new ChassisInertia(InertiaDiagonal, InertiaOffDiagonal).Apply(vector);

    private Vector3 ApplyInverseInertia(Vector3 vector) => new ChassisInertia(InverseInertiaDiagonal, InverseInertiaOffDiagonal).Apply(vector);

    private static Vector3 Transverse(Vector3 vector) => new(vector.X, vector.Y, 0f);
}
