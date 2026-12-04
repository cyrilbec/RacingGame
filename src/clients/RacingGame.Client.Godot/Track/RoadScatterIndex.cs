using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Index des triangles de la surcouche dans l'espace (station, décalage), en cases de 2 m × 1 m (rangées contiguës, sans allocation à la
/// recherche). Les triangles qui enjambent le raccord de la boucle sont ignorés.
/// </summary>
internal sealed class RoadIndex
{
    private const float StationCase = 2f, OffsetCase = 1f, MaxSpan = 100f;

    private readonly OverlayMeshInfo _mesh;
    private readonly int[] _start, _triangles;
    private readonly int _sBase, _oBase, _sCases, _oCases;

    public int TriangleCount { get; }
    public int CellCount => _sCases * _oCases;

    private RoadIndex(OverlayMeshInfo mesh, int[] start, int[] triangles, int sBase, int oBase, int sCases, int oCases, int triangleCount)
    {
        _mesh = mesh; _start = start; _triangles = triangles;
        _sBase = sBase; _oBase = oBase; _sCases = sCases; _oCases = oCases; TriangleCount = triangleCount;
    }

    public static RoadIndex Build(OverlayMeshInfo mesh)
    {
        int[] indices = mesh.Indices;
        int count = indices.Length / 3;
        float minS = float.MaxValue, maxS = float.MinValue, minO = float.MaxValue, maxO = float.MinValue;
        int valid = 0;
        for (int t = 0; t < count; t++)
        {
            if (!Bounds(mesh, indices, t, out float s0, out float s1, out float o0, out float o1)) continue;
            valid++;
            minS = MathF.Min(minS, s0); maxS = MathF.Max(maxS, s1); minO = MathF.Min(minO, o0); maxO = MathF.Max(maxO, o1);
        }
        if (valid == 0) return new RoadIndex(mesh, [0, 0], [], 0, 0, 1, 1, 0);
        int sBase = (int)MathF.Floor(minS / StationCase), oBase = (int)MathF.Floor(minO / OffsetCase);
        int sCases = (int)MathF.Floor(maxS / StationCase) - sBase + 1, oCases = (int)MathF.Floor(maxO / OffsetCase) - oBase + 1;
        int[] start = new int[sCases * oCases + 1];
        for (int pass = 0; pass < 2; pass++)
        {
            int[] fill = pass == 0 ? start : (int[])start.Clone();
            int[] list = pass == 0 ? [] : new int[start[^1]];
            for (int t = 0; t < count; t++)
            {
                if (!Bounds(mesh, indices, t, out float s0, out float s1, out float o0, out float o1)) continue;
                int i0 = (int)MathF.Floor(s0 / StationCase) - sBase, i1 = (int)MathF.Floor(s1 / StationCase) - sBase;
                int j0 = (int)MathF.Floor(o0 / OffsetCase) - oBase, j1 = (int)MathF.Floor(o1 / OffsetCase) - oBase;
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int cell = j * sCases + i;
                    if (pass == 0) start[cell + 1]++;
                    else list[fill[cell]++] = t;
                }
            }
            if (pass == 0)
            {
                for (int c = 0; c < sCases * oCases; c++) start[c + 1] += start[c];
            }
            else return new RoadIndex(mesh, start, list, sBase, oBase, sCases, oCases, valid);
        }
        throw new InvalidOperationException();
    }

    private static bool Bounds(OverlayMeshInfo mesh, int[] indices, int t, out float s0, out float s1, out float o0, out float o1)
    {
        var a = mesh.Uvs[indices[3 * t]]; var b = mesh.Uvs[indices[3 * t + 1]]; var c = mesh.Uvs[indices[3 * t + 2]];
        s0 = MathF.Min(a.X, MathF.Min(b.X, c.X)); s1 = MathF.Max(a.X, MathF.Max(b.X, c.X));
        o0 = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)); o1 = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));
        return s1 - s0 <= MaxSpan && o1 - o0 <= MaxSpan && MathF.Abs(o0) < 500f && MathF.Abs(o1) < 500f && s0 > -MaxSpan && s1 < 1e6f;
    }

    /// <summary>Point de la route à (station, décalage), relevé de 3 mm le long de la normale, et sa normale.</summary>
    public bool TryPoint(float s, float o, out Vector3 point, out Vector3 normal)
    {
        point = normal = default;
        int i = (int)MathF.Floor(s / StationCase) - _sBase, j = (int)MathF.Floor(o / OffsetCase) - _oBase;
        if (i < 0 || i >= _sCases || j < 0 || j >= _oCases) return false;
        int cell = j * _sCases + i;
        for (int n = _start[cell]; n < _start[cell + 1]; n++)
        {
            int t = _triangles[n], ia = _mesh.Indices[3 * t], ib = _mesh.Indices[3 * t + 1], ic = _mesh.Indices[3 * t + 2];
            var a = _mesh.Uvs[ia]; var b = _mesh.Uvs[ib]; var c = _mesh.Uvs[ic];
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(d) < 1e-9f) continue;
            float w0 = ((b.Y - c.Y) * (s - c.X) + (c.X - b.X) * (o - c.Y)) / d;
            float w1 = ((c.Y - a.Y) * (s - c.X) + (a.X - c.X) * (o - c.Y)) / d;
            float w2 = 1f - w0 - w1;
            if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
            var pa = _mesh.Positions[ia]; var pb = _mesh.Positions[ib]; var pc = _mesh.Positions[ic];
            var na = _mesh.Normals[ia]; var nb = _mesh.Normals[ib]; var nc = _mesh.Normals[ic];
            Vector3 n3 = new(na.X * w0 + nb.X * w1 + nc.X * w2, na.Y * w0 + nb.Y * w1 + nc.Y * w2, na.Z * w0 + nb.Z * w1 + nc.Z * w2);
            if (n3.LengthSquared() < 1e-8f) continue;
            normal = n3.Normalized();
            point = new Vector3(pa.X * w0 + pb.X * w1 + pc.X * w2, pa.Y * w0 + pb.Y * w1 + pc.Y * w2, pa.Z * w0 + pb.Z * w1 + pc.Z * w2);
            return true;
        }
        return false;
    }
}
