using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Immutable flat BVH over the exact triangles used by the renderer. Query methods allocate no memory.</summary>
public sealed class FlatBvhTrackQuery : ITrackQuery, ITrackCollisionQuery
{
    private const int LeafSize = 8;
    private readonly TrackTriangle[] _triangles;
    private readonly int[] _order;
    private readonly Node[] _nodes;
    private readonly bool _preferEarlierTriangles;
    private readonly Barrier[] _barriers;
    private readonly int[] _barrierOrder;
    private readonly Node[] _barrierNodes;

    private struct Node
    {
        public Vector2 Min, Max;
        public int Left, Right, Start, Count;
    }
    private readonly record struct Barrier(Vector2 A, Vector2 B, float MinZ, float MaxZ, float Restitution, float Friction);

    public FlatBvhTrackQuery(TrackTriangle[] triangles, ReadOnlySpan<TrackBarrier> barriers = default)
        : this(triangles, barriers, copyTriangles: true)
    {
    }

    internal FlatBvhTrackQuery(TrackTriangle[] triangles, ReadOnlySpan<TrackBarrier> barriers, bool copyTriangles,
        bool preferEarlierTriangles = false)
    {
        ArgumentNullException.ThrowIfNull(triangles);
        _triangles = copyTriangles ? (TrackTriangle[])triangles.Clone() : triangles;
        _preferEarlierTriangles = preferEarlierTriangles;
        _order = Enumerable.Range(0, triangles.Length).ToArray();
        _nodes = new Node[Math.Max(1, triangles.Length * 2)];
        int next = 0;
        if (triangles.Length > 0) Build(0, triangles.Length, ref next);
        _barriers = new Barrier[barriers.Length];
        for (int i = 0; i < barriers.Length; i++)
        {
            TrackBarrier b = barriers[i];
            float halfHeight = MathF.Max(0f, b.HalfHeightMeters);
            _barriers[i] = new Barrier(new Vector2(b.A.X, b.A.Y), new Vector2(b.B.X, b.B.Y),
                MathF.Min(b.A.Z, b.B.Z) - halfHeight, MathF.Max(b.A.Z, b.B.Z) + halfHeight, b.Restitution, b.Friction);
        }
        _barrierOrder = Enumerable.Range(0, _barriers.Length).ToArray();
        _barrierNodes = new Node[Math.Max(1, _barriers.Length * 2)];
        int barrierNext = 0;
        if (_barriers.Length > 0) BuildBarriers(0, _barriers.Length, ref barrierNext);
    }

    public bool TryQuery(in Vector3 p, out TrackSurfaceSample sample)
    {
        sample = default;
        if (_triangles.Length == 0) return false;
        Span<int> stack = stackalloc int[64];
        int top = 0;
        int bestTriangle = int.MaxValue;
        stack[top++] = 0;
        while (top > 0)
        {
            Node node = _nodes[stack[--top]];
            if (p.X < node.Min.X || p.X > node.Max.X || p.Y < node.Min.Y || p.Y > node.Max.Y) continue;
            if (node.Count == 0)
            {
                if (top + 2 > stack.Length) return false;
                stack[top++] = node.Left;
                stack[top++] = node.Right;
                continue;
            }
            for (int j = node.Start; j < node.Start + node.Count; j++)
            {
                int index = _order[j];
                if (index >= bestTriangle) continue;
                ref readonly TrackTriangle tri = ref _triangles[index];
                Vector2 a = new(tri.A.X, tri.A.Y), b = new(tri.B.X, tri.B.Y), c = new(tri.C.X, tri.C.Y), q = new(p.X, p.Y);
                float den = Cross(b - a, c - a);
                if (MathF.Abs(den) < 1e-7f) continue;
                float wb = Cross(q - a, c - a) / den, wc = Cross(b - a, q - a) / den, wa = 1f - wb - wc;
                if (wa < -1e-5f || wb < -1e-5f || wc < -1e-5f) continue;
                Vector3 n = Vector3.Cross(tri.B - tri.A, tri.C - tri.A);
                if (n.Z < 0) n = -n;
                float length = n.Length();
                if (length < 1e-7f) continue;
                sample = new TrackSurfaceSample
                {
                    HeightMeters = wa * tri.A.Z + wb * tri.B.Z + wc * tri.C.Z,
                    Normal = n / length, MaterialId = tri.MaterialId, GripScale = tri.GripScale,
                    Surface = ToSurfaceType(tri.MaterialId), SurfaceRoughness = Roughness(tri.MaterialId)
                };
                if (!_preferEarlierTriangles) return true;
                bestTriangle = index;
            }
        }
        return bestTriangle != int.MaxValue;
    }

    public bool TryQueryCollision(in Vector3 p, float radiusMeters, out TrackCollisionSample sample)
    {
        float best = 0f;
        sample = default;
        if (_barriers.Length == 0) return false;
        Span<int> stack = stackalloc int[64];
        int top = 0;
        stack[top++] = 0;
        while (top > 0)
        {
            Node node = _barrierNodes[stack[--top]];
            if (p.X + radiusMeters < node.Min.X || p.X - radiusMeters > node.Max.X || p.Y + radiusMeters < node.Min.Y || p.Y - radiusMeters > node.Max.Y) continue;
            if (node.Count == 0)
            {
                if (top + 2 > stack.Length) break;
                stack[top++] = node.Left; stack[top++] = node.Right;
                continue;
            }
            for (int j = node.Start; j < node.Start + node.Count; j++)
            {
                Barrier b = _barriers[_barrierOrder[j]];
                if (p.Z + radiusMeters < b.MinZ || p.Z - radiusMeters > b.MaxZ) continue;
                Vector2 ab = b.B - b.A;
                float t = Math.Clamp(Vector2.Dot(new Vector2(p.X, p.Y) - b.A, ab) / MathF.Max(ab.LengthSquared(), 1e-8f), 0f, 1f);
                Vector2 delta = new Vector2(p.X, p.Y) - (b.A + ab * t);
                float distance = delta.Length(), penetration = radiusMeters - distance;
                if (penetration <= best || distance < 1e-6f) continue;
                best = penetration;
                Vector2 n = delta / distance;
                sample = new TrackCollisionSample { Normal = new Vector3(n, 0f), PenetrationMeters = penetration, Restitution = b.Restitution, Friction = b.Friction };
            }
        }
        return best > 0f;
    }

    private int Build(int start, int count, ref int next)
    {
        int index = next++;
        Bounds(start, count, out Vector2 min, out Vector2 max);
        _nodes[index] = new Node { Min = min, Max = max, Start = start, Count = count };
        if (count <= LeafSize) return index;
        bool splitX = max.X - min.X >= max.Y - min.Y;
        Array.Sort(_order, start, count, Comparer<int>.Create((a, b) => Center(a, splitX).CompareTo(Center(b, splitX))));
        int half = count / 2;
        int left = Build(start, half, ref next), right = Build(start + half, count - half, ref next);
        _nodes[index] = new Node { Min = min, Max = max, Left = left, Right = right };
        return index;
    }

    private int BuildBarriers(int start, int count, ref int next)
    {
        int index = next++;
        Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        for (int i = start; i < start + count; i++)
        {
            Barrier b = _barriers[_barrierOrder[i]];
            min = Vector2.Min(min, Vector2.Min(b.A, b.B)); max = Vector2.Max(max, Vector2.Max(b.A, b.B));
        }
        _barrierNodes[index] = new Node { Min = min, Max = max, Start = start, Count = count };
        if (count <= LeafSize) return index;
        bool splitX = max.X - min.X >= max.Y - min.Y;
        Array.Sort(_barrierOrder, start, count, Comparer<int>.Create((a, b) => BarrierCenter(a, splitX).CompareTo(BarrierCenter(b, splitX))));
        int half = count / 2;
        int left = BuildBarriers(start, half, ref next), right = BuildBarriers(start + half, count - half, ref next);
        _barrierNodes[index] = new Node { Min = min, Max = max, Left = left, Right = right };
        return index;
    }

    private float BarrierCenter(int i, bool x) => x ? (_barriers[i].A.X + _barriers[i].B.X) * .5f : (_barriers[i].A.Y + _barriers[i].B.Y) * .5f;

    private void Bounds(int start, int count, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.PositiveInfinity); max = new Vector2(float.NegativeInfinity);
        for (int i = start; i < start + count; i++)
        {
            TrackTriangle t = _triangles[_order[i]];
            min = Vector2.Min(min, new Vector2(MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)), MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y))));
            max = Vector2.Max(max, new Vector2(MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)), MathF.Max(t.A.Y, MathF.Max(t.B.Y, t.C.Y))));
        }
    }
    private float Center(int i, bool x) { TrackTriangle t = _triangles[i]; return x ? (t.A.X + t.B.X + t.C.X) / 3f : (t.A.Y + t.B.Y + t.C.Y) / 3f; }
    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    internal static float Roughness(SurfaceMaterialId id) => id switch
    {
        SurfaceMaterialId.Asphalt => .05f,
        SurfaceMaterialId.Curb => .5f,
        _ => RacingGame.Physics.Surfaces.SurfaceCatalog.Default.Get(ToSurfaceType(id)).Roughness
    };
    internal static SurfaceType ToSurfaceType(SurfaceMaterialId m) => m switch
    {
        SurfaceMaterialId.Curb => SurfaceType.Curb,
        SurfaceMaterialId.Gravel => SurfaceType.Gravel,
        SurfaceMaterialId.Sand => SurfaceType.Sand,
        SurfaceMaterialId.Dirt or SurfaceMaterialId.Snow or SurfaceMaterialId.Ice => SurfaceType.Dirt,
        SurfaceMaterialId.Grass => SurfaceType.Grass,
        _ => SurfaceType.TarmacDry
    };
}

/// <summary>A vertical wall or guardrail centerline, authored in world meters.</summary>
public readonly record struct TrackBarrier(Vector3 A, Vector3 B, float HalfHeightMeters = .8f, float Restitution = .15f, float Friction = .65f);
