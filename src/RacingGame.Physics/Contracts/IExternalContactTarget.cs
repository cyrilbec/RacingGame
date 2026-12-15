using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>
/// Optional capability of a solver: receives impulses from outside its own step, here the contacts
/// between cars resolved by the session. ISO 8855 world coordinates, SI units.
/// </summary>
public interface IExternalContactTarget
{
    /// <summary>
    /// Accumulates an impulse (N·s) applied at a world point. The effect on the velocity and the angular velocity, through the mass and
    /// the inertia of the chassis, is applied at the start of the next step.
    /// </summary>
    void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs);
}

/// <summary>Chassis geometry and response that the session reads to resolve the contacts between two cars.</summary>
public interface IChassisCollisionBody : IExternalContactTarget
{
    int CollisionSphereCount { get; }

    /// <summary>Sphere enclosing all the collision spheres: the center of mass, and the largest reach (distance plus radius).</summary>
    void GetBoundingSphere(out Vector3 centerMeters, out float radiusMeters);

    void GetCollisionSphere(int index, out Vector3 centerMeters, out float radiusMeters, out float friction, out float restitution);

    /// <summary>Velocity of the body at a world point, including the impulses accumulated and not yet applied.</summary>
    Vector3 ContactVelocityAt(Vector3 worldPointMeters);

    /// <summary>Velocity change (m/s) at the point, along <paramref name="direction"/> (unit), per N·s applied there along it.</summary>
    float InverseContactMass(Vector3 worldPointMeters, Vector3 direction);

    /// <summary>
    /// Accumulates a translation (m) of the body, applied with the pending impulses at the start of the next step: position correction of
    /// an interpenetration, without velocity. Default: ignored.
    /// </summary>
    void ApplyContactPositionShift(Vector3 shiftMeters) { }
}

/// <summary>
/// Wheels of a body, as cylinders. Read by the session for the contacts with the light trackside objects only: walls, car-car and
/// tyre barriers keep the chassis spheres. Impulses go through the chassis of the same body.
/// </summary>
public interface IWheelContactBody : IChassisCollisionBody
{
    int WheelContactCount { get; }

    /// <summary>World center, unit spin axis, radius and half width of a wheel.</summary>
    void GetWheelContact(int index, out Vector3 centerMeters, out Vector3 axle, out float radiusMeters, out float halfWidthMeters);
}

/// <summary>Contact parameters shared by the chassis-barrier and the car-car contacts, so that both read the same rules.</summary>
public static class ChassisContactModel
{
    /// <summary>Closing speed (m/s) under which a contact has no restitution.</summary>
    public const float RestitutionThreshold = 1f;

    /// <summary>Interpenetration (m) tolerated between two cars before the position correction moves them apart.</summary>
    public const float PenetrationTolerance = .01f;

    /// <summary>Fraction of the interpenetration beyond the tolerance removed per correction (no velocity is injected).</summary>
    public const float PenetrationCorrection = .5f;

    /// <summary>
    /// Scale (0 to 1) applied to a solved set of impulses so that their total work is not positive. The work is
    /// <c>linearWork + ½·quadraticWork</c>: the impulses against the velocities before the solve, and against the change of velocity
    /// they caused. Independent restitution targets can conflict on a manifold and add energy; chassis-barrier and car-car contacts share this rule.
    /// </summary>
    public static float EnergyScale(double linearWork, double quadraticWork) =>
        linearWork + .5 * quadraticWork > 0 && quadraticWork > 0 ? (float)Math.Clamp(-2 * linearWork / quadraticWork, 0, 1) : 1f;

    /// <summary>Friction and restitution of a tyre tread or sidewall against an object.</summary>
    public const float TyreFriction = .8f, TyreRestitution = .2f;

    /// <summary>Friction of two surfaces: geometric mean, the second one never negative.</summary>
    public static float CombinedFriction(float friction, float otherFriction) => MathF.Sqrt(friction * MathF.Max(0f, otherFriction));

    /// <summary>Restitution of two surfaces: the smaller one, the second clamped to [0, 1].</summary>
    public static float CombinedRestitution(float restitution, float otherRestitution) => MathF.Min(restitution, Math.Clamp(otherRestitution, 0f, 1f));
}
