using System.Numerics;

namespace RacingGame.Physics.Track;

internal sealed class StageCollisionQuery : ITrackChassisCollisionQuery
{
    private const float SweepTolerance = .00002f;
    private const float BoundsPadding = .0005f;
    internal const float EquivalentNormalDot = .999f;
    private readonly Entry[] _entries;
    private readonly Node[] _nodes;

    public StageCollisionQuery(StageSolid[] solids)
    {
        _entries = new Entry[solids.Length];
        for (int i = 0; i < solids.Length; i++)
        {
            StageSolid solid = solids[i];
            Vector3 half = Vector3.Abs(solid.Right) * solid.HalfSize.X +
                Vector3.Abs(solid.Up) * solid.HalfSize.Y + Vector3.Abs(solid.Front) * solid.HalfSize.Z;
            _entries[i] = new(solid, new(solid.Center - half, solid.Center + half), i);
        }
        List<Node> nodes = [];
        if (_entries.Length > 0) Build(nodes, 0, _entries.Length);
        _nodes = nodes.ToArray();
    }

    public bool TryQueryCollision(in Vector3 point, float radius, out TrackCollisionSample sample)
    {
        sample = default;
        int bestId = int.MaxValue;
        CandidateEnumerator candidates = new(this, Around(point, point, radius));
        while (candidates.MoveNext(out Entry entry))
        {
            if (!Sample(entry.Solid, point, radius, out TrackCollisionSample hit)) continue;
            if (hit.PenetrationMeters < sample.PenetrationMeters ||
                hit.PenetrationMeters == sample.PenetrationMeters && entry.Id > bestId) continue;
            sample = hit;
            bestId = entry.Id;
        }
        return bestId != int.MaxValue;
    }

    public int CollectChassisContacts(in Vector3 point, float radius, Span<TrackCollisionSample> contacts)
    {
        int count = 0;
        CandidateEnumerator candidates = new(this, Around(point, point, radius));
        while (candidates.MoveNext(out Entry entry))
        {
            if (!Sample(entry.Solid, point, radius, out TrackCollisionSample hit)) continue;
            int equivalent = -1, shallowest = 0;
            for (int i = 0; i < count; i++)
            {
                if (Vector3.Dot(contacts[i].Normal, hit.Normal) >= EquivalentNormalDot)
                {
                    equivalent = i;
                    break;
                }
                if (contacts[i].PenetrationMeters < contacts[shallowest].PenetrationMeters) shallowest = i;
            }
            if (equivalent >= 0)
            {
                if (hit.PenetrationMeters > contacts[equivalent].PenetrationMeters) contacts[equivalent] = hit;
            }
            else if (count < contacts.Length)
                contacts[count++] = hit;
            else if (count > 0 && hit.PenetrationMeters > contacts[shallowest].PenetrationMeters)
                contacts[shallowest] = hit;
        }
        return count;
    }

    public bool TrySweepChassisSphere(in ChassisSphereSweep sweep, bool includeInitialOverlap, out float fraction)
    {
        fraction = float.PositiveInfinity;
        float deviation = sweep.ChordDeviation;
        Vector3 start = sweep.Origin + sweep.Offset;
        Vector3 end = sweep.CenterAt(1);
        CandidateEnumerator candidates = new(this, Around(start, end, sweep.RadiusMeters + deviation));
        while (candidates.MoveNext(out Entry entry))
        {
            if (!SweepSolid(entry.Solid, sweep, deviation, includeInitialOverlap, out float impact)) continue;
            fraction = MathF.Min(fraction, impact);
            if (fraction == 0) break;
        }
        return float.IsFinite(fraction);
    }

    private static bool Sample(in StageSolid solid, Vector3 point, float radius, out TrackCollisionSample sample)
    {
        sample = default;
        Vector3 local = ToLocal(solid, point - solid.Center);
        Vector3 delta = BoxDelta(local, solid.HalfSize);
        float distanceSquared = delta.LengthSquared();
        if (distanceSquared >= radius * radius) return false;
        float distance = MathF.Sqrt(distanceSquared);
        Vector3 normal;
        if (distance > 1e-6f)
            normal = delta / distance;
        else
        {
            Vector3 gap = solid.HalfSize - Vector3.Abs(local);
            if (gap.X <= gap.Y && gap.X <= gap.Z)
                (normal, distance) = (Vector3.UnitX * MathF.CopySign(1, local.X), -gap.X);
            else if (gap.Y <= gap.Z)
                (normal, distance) = (Vector3.UnitY * MathF.CopySign(1, local.Y), -gap.Y);
            else
                (normal, distance) = (Vector3.UnitZ * MathF.CopySign(1, local.Z), -gap.Z);
        }
        sample = new()
        {
            Normal = solid.Right * normal.X + solid.Up * normal.Y + solid.Front * normal.Z,
            PenetrationMeters = radius - distance, Friction = .64f, Restitution = .12f
        };
        return true;
    }

    private static bool SweepSolid(in StageSolid solid, in ChassisSphereSweep sweep, float deviation,
        bool includeInitialOverlap, out float fraction)
    {
        fraction = 0;
        Vector3 origin = sweep.Origin - solid.Center;
        Vector3 start = ToLocal(solid, origin + sweep.Offset);
        float radiusSquared = sweep.RadiusMeters * sweep.RadiusMeters;
        float startDistance = DistanceSquared(start, solid.HalfSize);
        if (startDistance < radiusSquared) return includeInitialOverlap;

        Vector3 end = LocalAt(solid, sweep, origin, 1);
        // Reject the full chord against the rounded box before subdividing the curved path.
        if (!TryClosestOnChord(start, end, solid.HalfSize, sweep.RadiusMeters + deviation, out _)) return false;

        int segments = Math.Max(1, (int)MathF.Ceiling(MathF.Min(64, MathF.Sqrt(deviation / SweepTolerance))));
        float padding = deviation / (segments * segments);
        for (int i = 0; i < segments; i++)
        {
            float from = i / (float)segments, to = (i + 1) / (float)segments;
            Vector3 next = i + 1 == segments ? end : LocalAt(solid, sweep, origin, to);
            if (TryClosestOnChord(start, next, solid.HalfSize, sweep.RadiusMeters + padding, out float closest))
            {
                float inside = float.Lerp(from, to, closest);
                if (DistanceSquared(LocalAt(solid, sweep, origin, inside), solid.HalfSize) < radiusSquared)
                {
                    // First entry on the real path. The bracket lies within one near-linear segment.
                    float outside = from;
                    for (int j = 0; j < 14; j++)
                    {
                        float mid = (outside + inside) * .5f;
                        if (DistanceSquared(LocalAt(solid, sweep, origin, mid), solid.HalfSize) < radiusSquared)
                            inside = mid;
                        else
                            outside = mid;
                    }
                    fraction = inside;
                    return true;
                }
            }
            start = next;
        }
        return false;
    }

    private static Vector3 LocalAt(in StageSolid solid, in ChassisSphereSweep sweep, Vector3 relativeOrigin, float t) =>
        ToLocal(solid, sweep.RelativeCenterAt(relativeOrigin, t));

    private static Vector3 ToLocal(in StageSolid solid, Vector3 delta) =>
        new(Vector3.Dot(delta, solid.Right), Vector3.Dot(delta, solid.Up), Vector3.Dot(delta, solid.Front));

    private static Vector3 BoxDelta(Vector3 local, Vector3 half) => local - Vector3.Clamp(local, -half, half);
    private static float DistanceSquared(Vector3 local, Vector3 half) => BoxDelta(local, half).LengthSquared();

    private static bool TryClosestOnChord(Vector3 start, Vector3 end, Vector3 half, float radius, out float closest)
    {
        Vector3 delta = end - start;
        closest = 0;
        float a = 0, b = 1;
        if (!Clip(start.X, delta.X, half.X + radius, ref a, ref b) ||
            !Clip(start.Y, delta.Y, half.Y + radius, ref a, ref b) ||
            !Clip(start.Z, delta.Z, half.Z + radius, ref a, ref b)) return false;

        // Squared distance to the box is convex along the chord. Its derivative locates the
        // closest point without mistaking the corners of the expanded AABB for sphere contacts.
        if (Vector3.Dot(BoxDelta(start + a * delta, half), delta) >= 0)
            closest = a;
        else if (Vector3.Dot(BoxDelta(start + b * delta, half), delta) <= 0)
            closest = b;
        else
        {
            for (int i = 0; i < 14; i++)
            {
                float t = (a + b) * .5f;
                if (Vector3.Dot(BoxDelta(start + t * delta, half), delta) < 0) a = t;
                else b = t;
            }
            closest = (a + b) * .5f;
        }
        return DistanceSquared(start + closest * delta, half) <= radius * radius;
    }

    private static bool Clip(float start, float delta, float half, ref float a, ref float b)
    {
        if (MathF.Abs(delta) < 1e-8f) return MathF.Abs(start) <= half;
        float near = (-half - start) / delta, far = (half - start) / delta;
        a = MathF.Max(a, MathF.Min(near, far));
        b = MathF.Min(b, MathF.Max(near, far));
        return a <= b;
    }

    private static Bounds Around(Vector3 a, Vector3 b, float radius)
    {
        Vector3 padding = new(radius + BoundsPadding);
        return new(Vector3.Min(a, b) - padding, Vector3.Max(a, b) + padding);
    }

    private void Build(List<Node> nodes, int first, int count)
    {
        Bounds bounds = _entries[first].Bounds;
        for (int i = first + 1; i < first + count; i++) bounds = bounds.Union(_entries[i].Bounds);
        int index = nodes.Count;
        nodes.Add(default);
        if (count > 4)
        {
            Vector3 size = bounds.Max - bounds.Min;
            int axis = size.X >= size.Y ? (size.X >= size.Z ? 0 : 2) : (size.Y >= size.Z ? 1 : 2);
            Array.Sort(_entries, first, count, Comparer<Entry>.Create((a, b) =>
            {
                int result = a.Solid.Center[axis].CompareTo(b.Solid.Center[axis]);
                return result != 0 ? result : a.Id.CompareTo(b.Id);
            }));
            int half = count / 2;
            Build(nodes, first, half);
            Build(nodes, first + half, count - half);
        }
        nodes[index] = new(bounds, nodes.Count, first, count <= 4 ? count : 0);
    }

    private readonly record struct Bounds(Vector3 Min, Vector3 Max)
    {
        public Bounds Union(Bounds other) => new(Vector3.Min(Min, other.Min), Vector3.Max(Max, other.Max));
        public bool Overlaps(Bounds other) => Min.X <= other.Max.X && Max.X >= other.Min.X &&
            Min.Y <= other.Max.Y && Max.Y >= other.Min.Y && Min.Z <= other.Max.Z && Max.Z >= other.Min.Z;
    }

    private readonly record struct Entry(StageSolid Solid, Bounds Bounds, int Id);
    private readonly record struct Node(Bounds Bounds, int Next, int First, int Count);

    private struct CandidateEnumerator(StageCollisionQuery query, Bounds bounds)
    {
        private int _node, _entry, _end;

        public bool MoveNext(out Entry entry)
        {
            while (true)
            {
                while (_entry < _end)
                {
                    entry = query._entries[_entry++];
                    if (bounds.Overlaps(entry.Bounds)) return true;
                }
                if (_node == query._nodes.Length)
                {
                    entry = default;
                    return false;
                }
                ref readonly Node node = ref query._nodes[_node];
                if (!bounds.Overlaps(node.Bounds))
                    _node = node.Next;
                else
                {
                    _node++;
                    _entry = node.First;
                    _end = _entry + node.Count;
                }
            }
        }
    }
}
