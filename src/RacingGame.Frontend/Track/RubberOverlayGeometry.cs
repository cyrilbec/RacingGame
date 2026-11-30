using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Frontend.Track;

/// <summary>Deduplicated overlay mesh in ISO coordinates: positions, normals, UV (station, offset) and triangle indices.</summary>
public sealed record RubberOverlayMesh(Vector3[] Positions, Vector3[] Normals, Vector2[] Uvs, int[] Indices);

/// <summary>Pure geometry and pixel folding of the road overlay (station/offset projection, vertex dedup, texture folding).</summary>
public static class RubberOverlayGeometry
{
    public const int MaxTextureWidth = 16384;
    private readonly record struct Vertex(Vector3 Position, Vector3 Normal, float Station, float Offset);

    public static RubberOverlayMesh Build(IReadOnlyList<TrackTriangle> triangles, RoadAlignment road)
    {
        List<Vertex> vertices = [];
        Dictionary<Vector3, RoadProjection> projections = [];
        RoadProjection Project(Vector3 p)
        {
            if (!projections.TryGetValue(p, out RoadProjection projection))
                projections.Add(p, projection = road.Project(new(p.X, p.Y)));
            return projection;
        }
        foreach (TrackTriangle triangle in triangles)
        {
            if (triangle.MaterialId is not (SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb)) continue;
            Vector3 normal = Vector3.Normalize(Vector3.Cross(triangle.B - triangle.A, triangle.C - triangle.A));
            if (normal.Z < 0) normal = -normal;
            RoadProjection a = Project(triangle.A), b = Project(triangle.B), c = Project(triangle.C);
            float max = Math.Max(a.Station, Math.Max(b.Station, c.Station));
            float min = Math.Min(a.Station, Math.Min(b.Station, c.Station));
            bool seam = max - min > road.Length * .5f;
            void Add(Vector3 p, RoadProjection projection) => vertices.Add(new(p + normal * .01f, normal,
                seam && projection.Station < road.Length * .5f ? projection.Station + road.Length : projection.Station,
                projection.Offset));
            Add(triangle.A, a); Add(triangle.B, b); Add(triangle.C, c);
        }
        return Deduplicate(vertices);
    }

    private static RubberOverlayMesh Deduplicate(List<Vertex> soup)
    {
        Dictionary<Vertex, int> map = [];
        List<Vertex> unique = [];
        int[] indices = new int[soup.Count];
        for (int i = 0; i < soup.Count; i++)
        {
            if (!map.TryGetValue(soup[i], out int index))
            {
                index = unique.Count;
                map.Add(soup[i], index);
                unique.Add(soup[i]);
            }
            indices[i] = index;
        }
        Vector3[] positions = new Vector3[unique.Count], normals = new Vector3[unique.Count];
        Vector2[] uvs = new Vector2[unique.Count];
        for (int i = 0; i < unique.Count; i++)
        {
            positions[i] = unique[i].Position;
            normals[i] = unique[i].Normal;
            uvs[i] = new(unique[i].Station, unique[i].Offset);
        }
        return new(positions, normals, uvs, indices);
    }

    /// <summary>Texture size when stations are folded in blocks of at most <see cref="MaxTextureWidth"/>.</summary>
    public static (int Width, int Height) FoldedSize(int stationCells, int lateralCells)
    {
        int width = Math.Min(stationCells, MaxTextureWidth);
        int blocks = (stationCells + width - 1) / width;
        return (width, checked(lateralCells * blocks));
    }

    /// <summary>RGB8 rubber map (rubber RG, debris B), folded in pixels.</summary>
    public static byte[] FoldRubber(int stationCells, int lateralCells, ReadOnlySpan<byte> rg8, ReadOnlySpan<byte> debris8, out int width, out int height)
    {
        (width, height) = FoldedSize(stationCells, lateralCells);
        byte[] pixels = new byte[checked(width * height * 3)];
        FoldRubberInto(stationCells, lateralCells, rg8, debris8, pixels);
        return pixels;
    }

    /// <summary>Same as <see cref="FoldRubber"/> into a preallocated, zeroed-or-not buffer of at least width x height x 3 bytes (no allocation).</summary>
    public static void FoldRubberInto(int stationCells, int lateralCells, ReadOnlySpan<byte> rg8, ReadOnlySpan<byte> debris8, Span<byte> pixels)
    {
        (int width, int height) = FoldedSize(stationCells, lateralCells);
        pixels[..(width * height * 3)].Clear();
        bool hasDebris = debris8.Length == stationCells * lateralCells;
        for (int s = 0; s < stationCells; s++)
            for (int l = 0; l < lateralCells; l++)
            {
                int cell = s * lateralCells + l;
                int source = cell * 2;
                int target = ((s / width * lateralCells + l) * width + s % width) * 3;
                pixels[target] = rg8[source];
                pixels[target + 1] = rg8[source + 1];
                pixels[target + 2] = hasDebris ? debris8[cell] : (byte)0;
            }
    }

    /// <summary>R8 water map, folded in blocks of at most 16 384 stations like the rubber map.</summary>
    public static byte[] FoldWater(int stationCells, int lateralCells, ReadOnlySpan<byte> r8, out int width, out int height)
    {
        (width, height) = FoldedSize(stationCells, lateralCells);
        byte[] pixels = new byte[checked(width * height)];
        FoldWaterInto(stationCells, lateralCells, r8, pixels);
        return pixels;
    }

    /// <summary>Same as <see cref="FoldWater"/> into a preallocated buffer of at least width x height bytes (no allocation).</summary>
    public static void FoldWaterInto(int stationCells, int lateralCells, ReadOnlySpan<byte> r8, Span<byte> pixels)
    {
        (int width, int height) = FoldedSize(stationCells, lateralCells);
        pixels[..(width * height)].Clear();
        for (int s = 0; s < stationCells; s++)
            for (int l = 0; l < lateralCells; l++)
                pixels[((s / width * lateralCells) + l) * width + s % width] = r8[s * lateralCells + l];
    }
}
