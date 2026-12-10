using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

internal sealed partial class MobileObjectWorld
{
    private const float GravityMps2 = 9.80665f;

    private void Integrate(int i)
    {
        ref MobileObjectState state = ref States[i];
        Body body = _bodies[i];
        float dt = _dt;
        Vector3 previousVelocity = state.VelocityMps;
        state.VelocityMps -= GravityMps2 * dt * Vector3.UnitZ;
        state.PositionMeters += .5f * dt * (previousVelocity + state.VelocityMps);
        IntegrateOrientation(ref state, dt);

        if (_terrain.TryQuery(state.PositionMeters, out TrackSurfaceSample surface))
            ResolveGround(i, surface, dt);

        if (_terrain is ITrackCollisionQuery collisions)
            ResolveStaticObstacle(i, collisions, dt);

        float speed = state.VelocityMps.Length();
        float angularSpeed = state.AngularVelocityRadPerSec.Length();
        if (speed <= body.Profile.SleepSpeedMps && angularSpeed <= body.Profile.SleepAngularRadPerSec)
        {
            state.RestSeconds += dt;
            if (state.RestSeconds >= body.Profile.SleepSeconds)
            {
                state.VelocityMps = Vector3.Zero;
                state.AngularVelocityRadPerSec = Vector3.Zero;
                state.Sleeping = true;
            }
        }
        else state.RestSeconds = 0;
    }

    private void ResolveGround(int i, TrackSurfaceSample surface, float dt)
    {
        ref MobileObjectState state = ref States[i];
        Body body = _bodies[i];
        Vector3 normal = surface.Normal.LengthSquared() > .99f ? Vector3.Normalize(surface.Normal) : Vector3.UnitZ;
        Vector3 x = Vector3.Transform(Vector3.UnitX, state.Orientation);
        Vector3 y = Vector3.Transform(Vector3.UnitY, state.Orientation);
        Vector3 z = Vector3.Transform(Vector3.UnitZ, state.Orientation);
        float support = MathF.Abs(Vector3.Dot(normal, x)) * body.Half.X
            + MathF.Abs(Vector3.Dot(normal, y)) * body.Half.Y
            + MathF.Abs(Vector3.Dot(normal, z)) * body.Half.Z;
        Vector3 planePoint = new(state.PositionMeters.X, state.PositionMeters.Y, surface.HeightMeters);
        float penetration = support - Vector3.Dot(state.PositionMeters - planePoint, normal);
        if (penetration <= 0) return;

        // The ground contact is the centre of the supporting face. A corner impulse
        // here creates artificial spin on a flat surface and prevents stable sleep.
        Vector3 arm = -SupportRadius(body.Half, state.Orientation, normal) * normal;
        Vector3 point = state.PositionMeters + arm;
        Vector3 velocity = VelocityAt(i, arm);
        float normalSpeed = Vector3.Dot(velocity, normal);
        float inverseMass = InverseMassAt(i, arm, normal);
        float impulse = MathF.Max(0, (-(1 + body.Profile.Restitution) * normalSpeed + .2f * penetration / dt) / inverseMass);
        if (impulse > 0) Apply(i, arm, impulse * normal);

        velocity = VelocityAt(i, arm);
        Vector3 tangentVelocity = velocity - Vector3.Dot(velocity, normal) * normal;
        float tangentSpeed = tangentVelocity.Length();
        if (tangentSpeed > 1e-5f)
        {
            Vector3 tangent = tangentVelocity / tangentSpeed;
            float tangentMass = InverseMassAt(i, arm, tangent);
            float frictionImpulse = MathF.Min(tangentSpeed / tangentMass, body.Profile.GroundFriction * impulse);
            Apply(i, arm, -frictionImpulse * tangent);
        }

        Vector3 angularVelocity = state.AngularVelocityRadPerSec;
        float angularSpeed = angularVelocity.Length();
        float rollingTorqueImpulse = body.Profile.RollingResistance * impulse * MathF.Max(.001f, support);
        if (angularSpeed > 1e-6f && rollingTorqueImpulse > 0)
        {
            Vector3 axis = angularVelocity / angularSpeed;
            float inverseInertia = Vector3.Dot(axis, InverseInertia(i, axis));
            float angularImpulse = MathF.Min(angularSpeed / inverseInertia, rollingTorqueImpulse);
            state.AngularVelocityRadPerSec -= InverseInertia(i, angularImpulse * axis);
        }

        state.PositionMeters += normal * MathF.Min(penetration, MathF.Max(.001f, support));
        if (impulse > 0) _normalImpulses[i] += impulse;
    }

    private void ResolveStaticObstacle(int i, ITrackCollisionQuery collisions, float dt)
    {
        ref MobileObjectState state = ref States[i];
        Body body = _bodies[i];
        float radius = body.Half.Length();
        if (!collisions.TryQueryCollision(state.PositionMeters, radius, out TrackCollisionSample contact)
            || contact.PenetrationMeters <= 0 || contact.Normal.LengthSquared() < .99f) return;

        Vector3 normal = Vector3.Normalize(contact.Normal);
        float support = SupportRadius(body.Half, state.Orientation, normal);
        float penetration = contact.PenetrationMeters - (radius - support);
        if (penetration <= 0) return;
        Vector3 arm = SupportArm(body.Half, state.Orientation, normal);
        Vector3 velocity = VelocityAt(i, arm);
        float normalSpeed = Vector3.Dot(velocity, normal);
        float inverseMass = InverseMassAt(i, arm, normal);
        float restitution = MathF.Min(body.Profile.Restitution, Math.Clamp(contact.Restitution, 0, 1));
        float impulse = MathF.Max(0, (-(1 + restitution) * normalSpeed
            + .2f * penetration / dt) / inverseMass);
        if (impulse <= 0) return;
        Apply(i, arm, impulse * normal);
        state.PositionMeters += normal * MathF.Min(penetration, MathF.Max(.001f, support));
        _normalImpulses[i] += impulse;

        velocity = VelocityAt(i, arm);
        Vector3 tangentVelocity = velocity - Vector3.Dot(velocity, normal) * normal;
        float tangentSpeed = tangentVelocity.Length();
        if (tangentSpeed <= 1e-5f) return;
        Vector3 tangent = tangentVelocity / tangentSpeed;
        float tangentMass = InverseMassAt(i, arm, tangent);
        float frictionImpulse = MathF.Min(tangentSpeed / tangentMass,
            MathF.Sqrt(body.Profile.GroundFriction * MathF.Max(0, contact.Friction)) * impulse);
        Apply(i, arm, -frictionImpulse * tangent);
    }

    private static Vector3 SupportArm(Vector3 half, Quaternion orientation, Vector3 normal)
    {
        Vector3 x = Vector3.Transform(Vector3.UnitX, orientation);
        Vector3 y = Vector3.Transform(Vector3.UnitY, orientation);
        Vector3 z = Vector3.Transform(Vector3.UnitZ, orientation);
        return -MathF.CopySign(half.X, Vector3.Dot(x, normal)) * x
            -MathF.CopySign(half.Y, Vector3.Dot(y, normal)) * y
            -MathF.CopySign(half.Z, Vector3.Dot(z, normal)) * z;
    }

    private static float SupportRadius(Vector3 half, Quaternion orientation, Vector3 normal)
    {
        Vector3 x = Vector3.Transform(Vector3.UnitX, orientation);
        Vector3 y = Vector3.Transform(Vector3.UnitY, orientation);
        Vector3 z = Vector3.Transform(Vector3.UnitZ, orientation);
        return MathF.Abs(Vector3.Dot(x, normal)) * half.X
            + MathF.Abs(Vector3.Dot(y, normal)) * half.Y
            + MathF.Abs(Vector3.Dot(z, normal)) * half.Z;
    }

    private static void IntegrateOrientation(ref MobileObjectState state, float dt)
    {
        Vector3 angular = state.AngularVelocityRadPerSec;
        float speed = angular.Length();
        if (speed <= 1e-7f) return;
        Quaternion delta = Quaternion.CreateFromAxisAngle(angular / speed, speed * dt);
        state.Orientation = Quaternion.Normalize(delta * state.Orientation);
    }
}
