using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Immutable flat BVH over the exact triangles used by the renderer. Query methods allocate no memory.</summary>
public sealed class FlatBvhTrackQuery : ITrackQuery, ITrackCollisionQuery
{
    private const int LeafSize = 8;
    private readonly TrackTriangle[] _triangles;
    private readonly int[] _order;
    private readonly Node[] _nodes;
    // Horizontal bounds of each triangle in leaf order (min X, min Y, max X, max Y), widened well beyond the barycentric
    // tolerance: a cheap reject before the divisions, which never discards a triangle the exact test would accept.
    private readonly Vector4[] _leafBounds;
    private readonly int[] _slotLeaf;
    private readonly bool _preferEarlierTriangles;
    private readonly Barrier[] _barriers;
    private readonly int[] _barrierOrder;
    private readonly Node[] _barrierNodes;

    private struct Node
    {
        public Vector2 Min, Max;
        public float ZMin, ZMax;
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
        _leafBounds = new Vector4[_order.Length];
        _slotLeaf = new int[_order.Length];
        for (int node = 0; node < next; node++)
            if (_nodes[node].Count > 0)
                for (int j = _nodes[node].Start; j < _nodes[node].Start + _nodes[node].Count; j++) _slotLeaf[j] = node;
        for (int j = 0; j < _order.Length; j++)
        {
            TrackTriangle t = _triangles[_order[j]];
            Vector2 min = Vector2.Min(Vector2.Min(new(t.A.X, t.A.Y), new(t.B.X, t.B.Y)), new(t.C.X, t.C.Y));
            Vector2 max = Vector2.Max(Vector2.Max(new(t.A.X, t.A.Y), new(t.B.X, t.B.Y)), new(t.C.X, t.C.Y));
            Vector2 margin = (max - min) * 1e-3f + new Vector2(1e-3f);
            _leafBounds[j] = new Vector4(min.X - margin.X, min.Y - margin.Y, max.X + margin.X, max.Y + margin.Y);
        }
        _barriers =new Barrier[barriers.Length];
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

    /// <summary>Highest a surface may sit above the queried point and still support it: the point is a hub or a probe
    /// above the ground, so a deck higher than this (a bridge over the point) is not the ground.</summary>
    internal const float SurfaceReachMeters = 1f;
    /// <summary>Height gap under which two overlapping triangles are one surface (kerb laid on asphalt): the legacy
    /// order (<c>preferEarlierTriangles</c>, then first found) decides between them.</summary>
    internal const float CoplanarToleranceMeters = .25f;
    private const float HeightSlack = .01f;

    // Among the triangles holding (X, Y): the highest surface not above p.Z + reach, else the lowest one above it;
    // surfaces within the coplanar tolerance of each other keep the legacy order.
    private bool Better(float h, int index, float bestH, int bestIndex, float reach)
    {
        bool ok = h <= reach;
        if (ok != (bestH <= reach)) return ok;
        float d = h - bestH;
        if (MathF.Abs(d) <= CoplanarToleranceMeters) return _preferEarlierTriangles && index < bestIndex;
        return ok ? d > 0f : d < 0f;
    }

    public bool TryQuery(in Vector3 p, out TrackSurfaceSample sample)
    {
        sample = default;
        if (_triangles.Length == 0) return false;
        Span<int> stack = stackalloc int[64];
        int top = 0;
        int bestTriangle = int.MaxValue;
        float bestH = 0f, reach = p.Z + SurfaceReachMeters;
        stack[top++] = 0;
        while (top > 0)
        {
            Node node = _nodes[stack[--top]];
            if (p.X < node.Min.X || p.X > node.Max.X || p.Y < node.Min.Y || p.Y > node.Max.Y) continue;
            if (bestTriangle != int.MaxValue)
            {
                // A node whose heights cannot beat the best surface is not visited (single-level tracks stop early).
                if (bestH <= reach ? node.ZMax + HeightSlack < bestH - CoplanarToleranceMeters || node.ZMin - HeightSlack > reach
                                   : node.ZMin - HeightSlack > bestH + CoplanarToleranceMeters) continue;
            }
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
                if (!TrySampleTriangle(j, index, in p, out TrackSurfaceSample candidate)) continue;
                if (bestTriangle != int.MaxValue && !Better(candidate.HeightMeters, index, bestH, bestTriangle, reach)) continue;
                sample = candidate; bestH = candidate.HeightMeters; bestTriangle = index;
            }
        }
        return bestTriangle != int.MaxValue;
    }

    /// <summary>
    /// Same result as <see cref="TryQuery"/> for a point of the box given to <see cref="GatherRegion"/>, testing only the
    /// triangles it gathered, in the same order and with the same arithmetic.
    /// </summary>
    internal bool TryQueryRegion(ReadOnlySpan<int> slots, in Vector3 p, out TrackSurfaceSample sample)
    {
        sample = default;
        int bestTriangle = int.MaxValue;
        float bestH = 0f, reach = p.Z + SurfaceReachMeters;
        foreach (int j in slots)
        {
            Node leaf = _nodes[_slotLeaf[j]];
            if (p.X < leaf.Min.X || p.X > leaf.Max.X || p.Y < leaf.Min.Y || p.Y > leaf.Max.Y) continue;
            int index = _order[j];
            if (!TrySampleTriangle(j, index, in p, out TrackSurfaceSample candidate)) continue;
            if (bestTriangle != int.MaxValue && !Better(candidate.HeightMeters, index, bestH, bestTriangle, reach)) continue;
            sample = candidate; bestH = candidate.HeightMeters; bestTriangle = index;
        }
        return bestTriangle != int.MaxValue;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private bool TrySampleTriangle(int j, int index, in Vector3 p, out TrackSurfaceSample sample)
    {
        sample = default;
        Vector4 bounds = _leafBounds[j];
        if (p.X < bounds.X || p.Y < bounds.Y || p.X > bounds.Z || p.Y > bounds.W) return false;
        ref readonly TrackTriangle tri = ref _triangles[index];
        Vector2 a = new(tri.A.X, tri.A.Y), b = new(tri.B.X, tri.B.Y), c = new(tri.C.X, tri.C.Y), q = new(p.X, p.Y);
        float den = Cross(b - a, c - a);
        if (MathF.Abs(den) < 1e-7f) return false;
        float wb = Cross(q - a, c - a) / den, wc = Cross(b - a, q - a) / den, wa = 1f - wb - wc;
        if (wa < -1e-5f || wb < -1e-5f || wc < -1e-5f) return false;
        Vector3 n = Vector3.Cross(tri.B - tri.A, tri.C - tri.A);
        if (n.Z < 0) n = -n;
        float length = n.Length();
        if (length < 1e-7f) return false;
        sample = new TrackSurfaceSample
        {
            HeightMeters = wa * tri.A.Z + wb * tri.B.Z + wc * tri.C.Z,
            Normal = n / length, MaterialId = tri.MaterialId, GripScale = tri.GripScale,
            Surface = ToSurfaceType(tri.MaterialId), SurfaceRoughness = Roughness(tri.MaterialId)
        };
        return true;
    }

    /// <summary>
    /// Gathers, in traversal order, the triangles that can support a point of the horizontal box, for
    /// <see cref="TryQueryRegion"/>; returns -1 when they do not fit in <paramref name="slots"/>. <paramref name="maxHeight"/>
    /// bounds every height <see cref="TryQuery"/> can return in the box, with a centimetre of margin (negative infinity when
    /// no triangle can support such a point): a point above it cannot touch the terrain.
    /// </summary>
    internal int GatherRegion(Vector2 min, Vector2 max, Span<int> slots, out float maxHeight)
    {
        float bound = float.NegativeInfinity;
        int count = 0;
        maxHeight = bound;
        if (_triangles.Length == 0) return 0;
        Span<int> stack = stackalloc int[64];
        int top = 0;
        stack[top++] = 0;
        while (top > 0)
        {
            Node node = _nodes[stack[--top]];
            if (max.X < node.Min.X || min.X > node.Max.X || max.Y < node.Min.Y || min.Y > node.Max.Y) continue;
            if (node.Count == 0)
            {
                if (top + 2 > stack.Length) { maxHeight = float.PositiveInfinity; return -1; }
                stack[top++] = node.Left;
                stack[top++] = node.Right;
                continue;
            }
            for (int j = node.Start; j < node.Start + node.Count; j++)
            {
                Vector4 b = _leafBounds[j];
                if (max.X < b.X || max.Y < b.Y || min.X > b.Z || min.Y > b.W) continue;
                ref readonly TrackTriangle tri = ref _triangles[_order[j]];
                if (SeparatedByEdge(tri.A, tri.B, tri.C, min, max) || SeparatedByEdge(tri.B, tri.C, tri.A, min, max) ||
                    SeparatedByEdge(tri.C, tri.A, tri.B, min, max)) continue;
                if (count >= 0 && count < slots.Length) slots[count++] = j;
                else count = -1;
                float top3 = MathF.Max(tri.A.Z, MathF.Max(tri.B.Z, tri.C.Z));
                float low3 = MathF.Min(tri.A.Z, MathF.Min(tri.B.Z, tri.C.Z));
                // Barycentric weights down to -1e-5 extrapolate slightly above the highest vertex.
                float height = top3 + (top3 - low3) * 1e-4f;
                Vector3 n = Vector3.Cross(tri.B - tri.A, tri.C - tri.A);
                if (n.Z < 0) n = -n;
                if (n.Z > .5f * n.Length())
                {
                    // The supporting plane is linear: its maximum over the box is at a corner.
                    float gx = -n.X / n.Z, gy = -n.Y / n.Z;
                    float plane = tri.A.Z + gx * ((gx >= 0 ? max.X : min.X) - tri.A.X) + gy * ((gy >= 0 ? max.Y : min.Y) - tri.A.Y);
                    height = MathF.Min(height, plane);
                }
                bound = MathF.Max(bound, height);
            }
        }
        maxHeight = bound + .01f;
        return count;
    }

    // True when the box lies entirely outside edge (a, b) of the triangle, beyond a margin far wider than the
    // barycentric tolerance of TryQuery (1e-5 of an altitude, itself shorter than the longest edge).
    private static bool SeparatedByEdge(Vector3 a, Vector3 b, Vector3 opposite, Vector2 min, Vector2 max)
    {
        Vector2 edge = new(b.X - a.X, b.Y - a.Y);
        Vector2 normal = new(-edge.Y, edge.X);
        float inside = Vector2.Dot(normal, new Vector2(opposite.X - a.X, opposite.Y - a.Y));
        if (inside < 0) normal = -normal;
        float length = edge.Length();
        float margin = (1e-3f + 1e-4f * MathF.Max(length, Vector2.Distance(new(opposite.X, opposite.Y), new(a.X, a.Y)))) * length;
        float nearest = Vector2.Dot(normal, new Vector2(normal.X >= 0 ? max.X : min.X, normal.Y >= 0 ? max.Y : min.Y) - new Vector2(a.X, a.Y));
        return nearest < -margin;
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
        Bounds(start, count, out Vector2 min, out Vector2 max, out float zMin, out float zMax);
        _nodes[index] = new Node { Min = min, Max = max, ZMin = zMin, ZMax = zMax, Start = start, Count = count };
        if (count <= LeafSize) return index;
        bool splitX = max.X - min.X >= max.Y - min.Y;
        Array.Sort(_order, start, count, Comparer<int>.Create((a, b) => Center(a, splitX).CompareTo(Center(b, splitX))));
        int half = count / 2;
        int left = Build(start, half, ref next), right = Build(start + half, count - half, ref next);
        _nodes[index] = new Node { Min = min, Max = max, ZMin = zMin, ZMax = zMax, Left = left, Right = right };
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

    private void Bounds(int start, int count, out Vector2 min, out Vector2 max, out float zMin, out float zMax)
    {
        min = new Vector2(float.PositiveInfinity); max = new Vector2(float.NegativeInfinity);
        zMin = float.PositiveInfinity; zMax = float.NegativeInfinity;
        for (int i = start; i < start + count; i++)
        {
            TrackTriangle t = _triangles[_order[i]];
            zMin = MathF.Min(zMin, MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)));
            zMax = MathF.Max(zMax, MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)));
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
