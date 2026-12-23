using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

internal sealed partial class MobileObjectWorld
{
    internal void ContactCar(IChassisCollisionBody? car)
    {
        if (car is null) return;
        car.GetBoundingSphere(out Vector3 carCenter, out float carRadius);
        Vector3 carVelocity = car.ContactVelocityAt(carCenter);
        // The wheels can reach past the chassis spheres.
        if (car is IWheelContactBody wheels)
            for (int k = 0; k < wheels.WheelContactCount; k++)
            {
                wheels.GetWheelContact(k, out Vector3 center, out _, out float radius, out float halfWidth);
                carRadius = MathF.Max(carRadius, Vector3.Distance(center, carCenter) + radius + halfWidth);
            }
        if (UseGrid)
        {
            // Unmoved bodies are asleep (zero velocity) at their initial place, so the swept car sphere bounds their reach.
            int count = CollectCarCandidates(carCenter, carRadius + carVelocity.Length() * _dt + QueryMarginMeters);
            for (int c = 0; c < count; c++) ContactCarBody(_candidates[c], car, carCenter, carRadius, carVelocity);
        }
        else
            for (int i = 0; i < States.Length; i++) ContactCarBody(i, car, carCenter, carRadius, carVelocity);
    }

    private void ContactCarBody(int i, IChassisCollisionBody car, Vector3 carCenter, float carRadius, Vector3 carVelocity)
    {
        ref var s = ref States[i];
        if (!s.Active) return;
        float reach = _bodies[i].Half.Length() + carRadius + (carVelocity - s.VelocityMps).Length() * _dt;
        if (Vector3.DistanceSquared(carCenter, s.PositionMeters) > reach * reach) return;
        for (int k = 0; k < car.CollisionSphereCount; k++)
        {
            car.GetCollisionSphere(k, out Vector3 center, out float radius, out float friction, out float bounce);
            ContactCarSphere(i, car, center, radius, friction, bounce);
        }
        if (car is not IWheelContactBody wheels) return;
        Span<Vector3> axes = stackalloc Vector3[3];
        for (int a = 0; a < 3; a++)
        {
            Vector3 unit = default;
            unit[a] = 1;
            axes[a] = Vector3.Transform(unit, s.Orientation);
        }
        for (int k = 0; k < wheels.WheelContactCount; k++)
        {
            wheels.GetWheelContact(k, out Vector3 center, out Vector3 axle, out float radius, out float halfWidth);
            // A wheel is a cylinder: the object must overlap its width, then touches the disc facing it.
            float along = Vector3.Dot(s.PositionMeters - center, axle);
            float travel = MathF.Abs(Vector3.Dot(car.ContactVelocityAt(center) - s.VelocityMps, axle)) * _dt;
            if (MathF.Abs(along) > halfWidth + ProjectedRadius(axes, _bodies[i].Half, axle) + travel) continue;
            ContactCarSphere(i, car, center + Math.Clamp(along, -halfWidth, halfWidth) * axle, radius,
                ChassisContactModel.TyreFriction, ChassisContactModel.TyreRestitution);
        }
    }

    private void ContactCarSphere(int i, IChassisCollisionBody car, Vector3 center, float radius, float friction, float bounce)
    {
        ref var s = ref States[i];
        Quaternion local = Quaternion.Conjugate(s.Orientation);
        Vector3 origin = Vector3.Transform(center - s.PositionMeters, local);
        Vector3 relative = car.ContactVelocityAt(center) - VelocityAt(i, center - s.PositionMeters);
        if (!SweepBox(origin, Vector3.Transform(relative * _dt, local), radius, _bodies[i].Half,
            out Vector3 localNormal, out Vector3 localPoint)) return;
        Vector3 normal = Vector3.Transform(localNormal, s.Orientation); // box to car
        Vector3 arm = Vector3.Transform(localPoint, s.Orientation);
        // At a swept contact use each body's own lever arm at impact.
        Vector3 carPoint = center - normal * radius;
        float closing = Vector3.Dot(VelocityAt(i, arm) - car.ContactVelocityAt(carPoint), normal);
        if (closing <= 0) return;
        float inverse = car.InverseContactMass(carPoint, normal) + InverseMassAt(i, arm, normal);
        float e = closing > ChassisContactModel.RestitutionThreshold
            ? ChassisContactModel.CombinedRestitution(_bodies[i].Profile.Restitution, bounce) : 0;
        float impulse = (1 + e) * closing / inverse;
        car.ApplyContactImpulse(carPoint, normal * impulse);
        Apply(i, arm, -normal * impulse);
        if (NoteOtherCars) NoteTouched(i);
        s.RestSeconds = 0;
        _normalImpulses[i] += impulse;
        Vector3 slip = car.ContactVelocityAt(carPoint) - VelocityAt(i, arm);
        slip -= Vector3.Dot(slip, normal) * normal;
        float speed = slip.Length();
        if (speed < 1e-6f) return;
        Vector3 tangent = slip / speed;
        float drag = MathF.Min(impulse * ChassisContactModel.CombinedFriction(friction, _bodies[i].Profile.GroundFriction),
            speed / (car.InverseContactMass(carPoint, tangent) + InverseMassAt(i, arm, tangent)));
        car.ApplyContactImpulse(carPoint, -tangent * drag);
        Apply(i, arm, tangent * drag);
    }

    // Conservative advancement against the rounded box. A separating tangent plane bounds
    // the earliest possible arrival, including on an edge or corner.
    private static bool SweepBox(Vector3 origin, Vector3 travel, float radius, Vector3 half,
        out Vector3 normal, out Vector3 point)
    {
        float fraction = 0;
        normal = point = default;
        for (int iteration = 0; iteration < 16; iteration++)
        {
            Vector3 center = origin + fraction * travel;
            point = Vector3.Clamp(center, -half, half);
            Vector3 offset = center - point;
            float distance = offset.Length();
            if (distance < 1e-7f)
            {
                Vector3 gaps = half - Vector3.Abs(center);
                int axis = gaps.X <= gaps.Y && gaps.X <= gaps.Z ? 0 : gaps.Y <= gaps.Z ? 1 : 2;
                normal = default;
                normal[axis] = MathF.CopySign(1, center[axis]);
                point[axis] = normal[axis] * half[axis];
                return true;
            }
            normal = offset / distance;
            float gap = distance - radius;
            if (gap <= .00001f) return true;
            float approach = -Vector3.Dot(travel, normal);
            if (approach <= 0) return false;
            fraction += gap / approach;
            if (fraction > 1) return false;
        }
        return false;
    }

    private void ContactPair(int a, int b)
    {
        ref var sa = ref States[a];
        ref var sb = ref States[b];
        Vector3 separation = sb.PositionMeters - sa.PositionMeters;
        Vector3 travel = (sb.VelocityMps - sa.VelocityMps) * _dt;
        float reach = _bodies[a].Half.Length() + _bodies[b].Half.Length() + travel.Length();
        if (separation.LengthSquared() > reach * reach) return;
        Span<Vector3> axes = stackalloc Vector3[6];
        for (int i = 0; i < 3; i++)
        {
            Vector3 unit = default;
            unit[i] = 1;
            axes[i] = Vector3.Transform(unit, sa.Orientation);
            axes[i + 3] = Vector3.Transform(unit, sb.Orientation);
        }
        float first = 0, last = 1, overlap = float.PositiveInfinity;
        Vector3 impactAxis = default, overlapAxis = default;
        // Project both moving boxes on the six face normals and the nine edge cross products.
        for (int k = 0; k < 15; k++)
        {
            Vector3 v = k < 6 ? axes[k] : Vector3.Cross(axes[(k - 6) / 3], axes[3 + (k - 6) % 3]);
            float len = v.Length();
            if (len < .00001f) continue;
            v /= len;
            float radius = ProjectedRadius(axes[..3], _bodies[a].Half, v) + ProjectedRadius(axes[3..], _bodies[b].Half, v);
            float x = Vector3.Dot(separation, v), dx = Vector3.Dot(travel, v);
            float depth = radius - MathF.Abs(x);
            if (depth < overlap) { overlap = depth; overlapAxis = MathF.CopySign(1, x) * v; }
            if (MathF.Abs(dx) < 1e-8f)
            {
                if (depth < 0) return;
                continue;
            }
            float t0 = (-radius - x) / dx, t1 = (radius - x) / dx;
            float enter = MathF.Min(t0, t1);
            if (enter > first) { first = enter; impactAxis = -MathF.CopySign(1, dx) * v; }
            last = MathF.Min(last, MathF.Max(t0, t1));
            if (first > last) return;
        }
        Vector3 n = first > 0 ? impactAxis : overlapAxis;
        Vector3 d = separation + first * travel;
        Vector3 armA = FacePoint(a, n, .5f * d);
        Vector3 armB = FacePoint(b, -n, -.5f * d);
        // Both impulses act at the same world location at impact.
        armA = (armA + d + armB) * .5f;
        armB = armA - d;
        float closing = Vector3.Dot(VelocityAt(a, armA) - VelocityAt(b, armB), n);
        if (closing > 0)
        {
            float e = closing > ChassisContactModel.RestitutionThreshold
                ? MathF.Min(_bodies[a].Profile.Restitution, _bodies[b].Profile.Restitution) : 0;
            float impulse = (1 + e) * closing / (InverseMassAt(a, armA, n) + InverseMassAt(b, armB, n));
            Apply(a, armA, -impulse * n);
            Apply(b, armB, impulse * n);
            _normalImpulses[a] += impulse;
            _normalImpulses[b] += impulse;
        }
        if (overlap > .0001f)
        {
            float mass = _bodies[a].Mass + _bodies[b].Mass;
            sa.PositionMeters -= n * (overlap * _bodies[b].Mass / mass);
            sb.PositionMeters += n * (overlap * _bodies[a].Mass / mass);
            MarkMoved(a);
            MarkMoved(b);
        }
    }

    private static float ProjectedRadius(ReadOnlySpan<Vector3> axes, Vector3 half, Vector3 n) =>
        half.X * MathF.Abs(Vector3.Dot(axes[0], n)) + half.Y * MathF.Abs(Vector3.Dot(axes[1], n))
        + half.Z * MathF.Abs(Vector3.Dot(axes[2], n));

    private Vector3 FacePoint(int i, Vector3 normal, Vector3 target)
    {
        Quaternion q = States[i].Orientation, local = Quaternion.Conjugate(q);
        Vector3 direction = Vector3.Transform(normal, local), half = _bodies[i].Half;
        Vector3 point = Vector3.Clamp(Vector3.Transform(target, local), -half, half);
        for (int k = 0; k < 3; k++)
            if (MathF.Abs(direction[k]) > .0001f) point[k] = MathF.CopySign(half[k], direction[k]);
        return Vector3.Transform(point, q);
    }
}
