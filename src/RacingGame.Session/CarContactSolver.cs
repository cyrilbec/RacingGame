using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>
/// Contacts between cars. Sphere against sphere, impulses accumulated by the bodies and applied at the
/// start of their next step. Interpenetration beyond a tolerance is corrected by a shared shift of position (no velocity), accumulated the same way; the work of the impulses is capped at zero as for the chassis-barrier contact. ISO 8855, SI; the normal goes from body b to body a and the impulse applied to a is +J·n.
/// </summary>
internal static class CarContactSolver
{
    private const int MaxSpheres = 12, MaxPairContacts = 8, Iterations = 8;
    private const float MinimumDistance = 1e-4f, ConvergedImpulse = .001f;

    private struct Sphere { public Vector3 Center; public float Radius, Friction, Restitution; }

    private struct Contact
    {
        public Vector3 Point, Normal, TangentImpulse;
        public Vector3 InitialRelative;
        public float InverseMass, Target, NormalImpulse, Friction, Depth;
    }

    /// <summary>
    /// Pushes the pair apart along the normal of its deepest contact by <see cref="ChassisContactModel.PenetrationCorrection"/> of the
    /// interpenetration beyond <see cref="ChassisContactModel.PenetrationTolerance"/>, shared by the effective inverse masses. Horizontal
    /// only (the ground sets the height), no velocity: the shifts wait in the bodies and are applied at the start of their next step.
    /// </summary>
    private static void CorrectPosition(IChassisCollisionBody a, IChassisCollisionBody b, Span<Contact> manifold)
    {
        int deepest = 0;
        for (int k = 1; k < manifold.Length; k++) if (manifold[k].Depth > manifold[deepest].Depth) deepest = k;
        ref Contact contact = ref manifold[deepest];
        float excess = contact.Depth - ChassisContactModel.PenetrationTolerance;
        if (!(excess > 0f)) return;
        float inverseA = a.InverseContactMass(contact.Point, contact.Normal), inverseB = b.InverseContactMass(contact.Point, contact.Normal);
        float total = inverseA + inverseB;
        if (!(total > 0f) || !float.IsFinite(total)) return;
        Vector3 shift = contact.Normal * (excess * ChassisContactModel.PenetrationCorrection);
        shift.Z = 0f;
        a.ApplyContactPositionShift(shift * (inverseA / total));
        b.ApplyContactPositionShift(-shift * (inverseB / total));
    }

    /// <summary>Resolves every pair (i &lt; j) of bodies, in increasing order. Returns the number of pairs in closing contact.</summary>
    public static int Resolve(IChassisCollisionBody?[] bodies, Vector3[] centers, float[] radii, int count) =>
        Resolve(bodies, centers, radii, count, count);

    /// <summary>
    /// Resolves the pairs (i &lt; j) whose first body i is local (i &lt; <paramref name="localCount"/>): the other pairs belong to another resolver.
    /// With <paramref name="localCount"/> = <paramref name="count"/> it is the historical resolution, bit for bit.
    /// </summary>
    public static int Resolve(IChassisCollisionBody?[] bodies, Vector3[] centers, float[] radii, int count, int localCount)
    {
        for (int i = 0; i < count; i++)
        {
            if (bodies[i] is { CollisionSphereCount: > 0 } body) body.GetBoundingSphere(out centers[i], out radii[i]);
            else radii[i] = -1f;
        }
        int resolved = 0;
        for (int i = 0; i < count - 1 && i < localCount; i++)
        {
            if (radii[i] < 0f) continue;
            for (int j = i + 1; j < count; j++)
            {
                if (radii[j] < 0f) continue;
                float reach = radii[i] + radii[j];
                if (Vector3.DistanceSquared(centers[i], centers[j]) >= reach * reach) continue;
                if (ResolvePair(bodies[i]!, bodies[j]!)) resolved++;
            }
        }
        return resolved;
    }

    private static bool ResolvePair(IChassisCollisionBody a, IChassisCollisionBody b)
    {
        Span<Sphere> spheresA = stackalloc Sphere[MaxSpheres];
        Span<Sphere> spheresB = stackalloc Sphere[MaxSpheres];
        int countA = Fill(a, spheresA), countB = Fill(b, spheresB);
        Span<Contact> contacts = stackalloc Contact[MaxPairContacts];
        int count = 0;
        for (int i = 0; i < countA; i++)
            for (int j = 0; j < countB; j++)
            {
                Vector3 delta = spheresA[i].Center - spheresB[j].Center;
                float reach = spheresA[i].Radius + spheresB[j].Radius;
                float distanceSquared = delta.LengthSquared();
                if (!(distanceSquared < reach * reach) || !(distanceSquared > MinimumDistance * MinimumDistance)) continue;
                float distance = MathF.Sqrt(distanceSquared);
                Vector3 normal = delta / distance;
                float depth = reach - distance;
                // Past the capacity, the deepest contacts are kept (the shallowest one is replaced), whatever the order of the spheres.
                int slot = count;
                if (count == contacts.Length)
                {
                    slot = 0;
                    for (int k = 1; k < count; k++) if (contacts[k].Depth < contacts[slot].Depth) slot = k;
                    if (!(depth > contacts[slot].Depth)) continue;
                }
                else count++;
                contacts[slot] = new Contact
                {
                    Depth = depth,
                    Normal = normal,
                    Point = spheresB[j].Center + normal * (spheresB[j].Radius - depth * .5f),
                    // e and mu: the rules of the chassis-barrier contact (VehicleSimulator.Chassis.cs), through ChassisContactModel.
                    Target = ChassisContactModel.CombinedRestitution(spheresA[i].Restitution, spheresB[j].Restitution),
                    Friction = ChassisContactModel.CombinedFriction(spheresA[i].Friction, spheresB[j].Friction)
                };
            }
        if (count == 0) return false;

        Span<Contact> manifold = contacts[..count];
        bool closing = false;
        foreach (ref Contact contact in manifold)
        {
            contact.InverseMass = a.InverseContactMass(contact.Point, contact.Normal) + b.InverseContactMass(contact.Point, contact.Normal);
            contact.InitialRelative = a.ContactVelocityAt(contact.Point) - b.ContactVelocityAt(contact.Point);
            float speed = Vector3.Dot(contact.InitialRelative, contact.Normal);
            closing |= speed < 0f;
            // The restitution held in Target becomes the target separation speed.
            contact.Target = speed < -ChassisContactModel.RestitutionThreshold ? -speed * contact.Target : 0f;
            if (!(contact.InverseMass > 0f) || !float.IsFinite(contact.InverseMass)) contact.Friction = -1f;
        }
        CorrectPosition(a, b, manifold);
        if (!closing) return false;

        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            float maxChange = 0f;
            for (int k = 0; k < manifold.Length; k++)
            {
                ref Contact contact = ref manifold[(iteration & 1) == 0 ? k : manifold.Length - 1 - k];
                if (contact.Friction < 0f) continue;
                Vector3 relative = a.ContactVelocityAt(contact.Point) - b.ContactVelocityAt(contact.Point);
                float normalSpeed = Vector3.Dot(relative, contact.Normal);
                float normalImpulse = MathF.Max(0f, contact.NormalImpulse + (contact.Target - normalSpeed) / contact.InverseMass);
                float change = normalImpulse - contact.NormalImpulse;
                contact.NormalImpulse = normalImpulse;
                Apply(a, b, contact.Point, contact.Normal * change);

                relative = a.ContactVelocityAt(contact.Point) - b.ContactVelocityAt(contact.Point);
                Vector3 tangent = relative - Vector3.Dot(relative, contact.Normal) * contact.Normal;
                float tangentSpeed = tangent.Length();
                Vector3 next = contact.TangentImpulse;
                if (tangentSpeed > 1e-5f && contact.Friction > 0f)
                {
                    Vector3 direction = tangent / tangentSpeed;
                    float inverse = a.InverseContactMass(contact.Point, direction) + b.InverseContactMass(contact.Point, direction);
                    if (inverse > 0f) next -= direction * (tangentSpeed / inverse);
                }
                float limit = contact.Friction * normalImpulse;
                float length = next.Length();
                if (length > limit) next *= limit / length;
                Vector3 tangentChange = next - contact.TangentImpulse;
                contact.TangentImpulse = next;
                Apply(a, b, contact.Point, tangentChange);
                maxChange = MathF.Max(maxChange, MathF.Max(MathF.Abs(change), tangentChange.Length()));
            }
            if (maxChange < ConvergedImpulse) break;
        }

        // Same rule as the chassis-barrier contact: independent restitution targets can add energy, so the work of the impulses is capped
        // at zero. The velocities are linear in the impulses: the surplus is taken back by an opposite impulse of (1 - scale) of each one.
        double linearWork = 0, quadraticWork = 0;
        foreach (ref readonly Contact contact in manifold)
        {
            Vector3 impulse = contact.Normal * contact.NormalImpulse + contact.TangentImpulse;
            linearWork += Vector3.Dot(impulse, contact.InitialRelative);
            quadraticWork += Vector3.Dot(impulse, a.ContactVelocityAt(contact.Point) - b.ContactVelocityAt(contact.Point) - contact.InitialRelative);
        }
        float scale = ChassisContactModel.EnergyScale(linearWork, quadraticWork);
        if (scale < 1f)
            foreach (ref readonly Contact contact in manifold)
                Apply(a, b, contact.Point, (contact.Normal * contact.NormalImpulse + contact.TangentImpulse) * (scale - 1f));
        return true;
    }

    private static void Apply(IChassisCollisionBody a, IChassisCollisionBody b, Vector3 point, Vector3 impulse)
    {
        if (impulse == Vector3.Zero) return;
        a.ApplyContactImpulse(point, impulse);
        b.ApplyContactImpulse(point, -impulse);
    }

    private static int Fill(IChassisCollisionBody body, Span<Sphere> spheres)
    {
        int count = Math.Min(body.CollisionSphereCount, spheres.Length);
        for (int i = 0; i < count; i++)
            body.GetCollisionSphere(i, out spheres[i].Center, out spheres[i].Radius, out spheres[i].Friction, out spheres[i].Restitution);
        return count;
    }
}
