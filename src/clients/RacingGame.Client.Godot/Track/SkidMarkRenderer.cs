using System.Runtime.InteropServices;
using Godot;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Session-local, bounded skid ribbon meshes, updated on the scene thread. A chunk that changed is rebuilt whole: small chunks
/// (64 × 512 quads, same total as 16 × 2048) keep that rebuild and its allocations four times smaller while a ribbon grows.
/// </summary>
public partial class SkidMarkRenderer : Node3D
{
    public const int ChunkCount = 64, QuadsPerChunk = 512;
    private sealed class Chunk
    {
        // Capacity of a full chunk reserved at construction: a ribbon growing while driving never reallocates a list.
        public readonly List<Vector3> Vertices = new(QuadsPerChunk * 4);
        public readonly List<Vector3> Normals = new(QuadsPerChunk * 4);
        public readonly List<Vector2> Uvs = new(QuadsPerChunk * 4);
        public readonly List<Color> Colors = new(QuadsPerChunk * 4);
        public readonly List<int> Indices = new(QuadsPerChunk * 6);
        public MeshInstance3D Instance = null!;
        public ArrayMesh Mesh = null!;
        // Working arrays at full capacity, reused by every upload (surplus indices are degenerate).
        public readonly Vector3[] WorkVertices = new Vector3[QuadsPerChunk * 4], WorkNormals = new Vector3[QuadsPerChunk * 4];
        public readonly Vector2[] WorkUvs = new Vector2[QuadsPerChunk * 4];
        public readonly Color[] WorkColors = new Color[QuadsPerChunk * 4];
        public readonly int[] WorkIndices = new int[QuadsPerChunk * 6];
        public readonly global::Godot.Collections.Array Arrays = [];
        public int Generation;
        public int Count => Indices.Count / 6;
        public void Clear() { Generation++; Vertices.Clear(); Normals.Clear(); Uvs.Clear(); Colors.Clear(); Indices.Clear(); }
    }
    private readonly record struct Tail(Chunk Chunk, int Generation, int Vertex);
    private readonly Chunk[] _chunks = Enumerable.Range(0, ChunkCount).Select(_ => new Chunk()).ToArray();
    private readonly Tail?[] _tails = new Tail?[4];
    private readonly SkidPointView?[] _previousPoints = new SkidPointView?[4];
    private readonly bool[] _previousStartsStrip = new bool[4];
    private int _current;
    private readonly HashSet<Chunk> _dirty = [];
    public int QuadCount => _chunks.Sum(c => c.Count);

    public override void _Ready()
    {
        ShaderMaterial material = new() { Shader = GD.Load<Shader>("res://Track/SkidMark.gdshader") };
        foreach (Chunk chunk in _chunks)
        {
            chunk.Mesh = new ArrayMesh();
            chunk.Arrays.Resize((int)Mesh.ArrayType.Max);
            chunk.Instance = new MeshInstance3D { MaterialOverride = material, Mesh = chunk.Mesh };
            AddChild(chunk.Instance);
        }
        WarmUp(_chunks[0]);
    }

    /// <summary>
    /// Un maillage sans surface ne déclare aucun pipeline : le shader des traces ne se compilerait qu'à la première trace en course (à-coup).
    /// Une surface de même format (sommet, normale, UV, couleur, index), réduite à un triangle d'aire nulle, le fait compiler au chargement ;
    /// elle ne dessine rien et le premier <see cref="Upload"/> la remplace.
    /// </summary>
    private static void WarmUp(Chunk chunk)
    {
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[3];
        arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up };
        arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[3];
        arrays[(int)Mesh.ArrayType.Color] = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0), new Color(1, 1, 1, 0) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2 };
        chunk.Mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    /// <summary>
    /// Rubans de traces à partir des points de <see cref="IHostBuffers"/> (repère moteur). Une bande est
    /// une suite de points de même <see cref="SkidPointView.RibbonId"/> ; la direction de la bande est
    /// celle du segment entre deux points (cap horizontal), et le décalage au-dessus de la route est toujours celui de la route (1 cm).
    /// </summary>
    public void Drain(ReadOnlySpan<SkidPointView> points)
    {
        HashSet<Chunk> dirty = _dirty;
        dirty.Clear();
        foreach (SkidPointView point in points)
        {
            int wheel = (int)(point.RibbonId % 4u);
            if (_previousPoints[wheel] is { } p && p.RibbonId == point.RibbonId)
            {
                if (!_previousStartsStrip[wheel] && _tails[wheel] is { } tail && tail.Generation == tail.Chunk.Generation)
                {
                    Color color = new(1, 1, 1, Math.Clamp(p.Intensity01, 0, 1));
                    tail.Chunk.Colors[tail.Vertex] = color;
                    tail.Chunk.Colors[tail.Vertex + 1] = color;
                    dirty.Add(tail.Chunk);
                }
                if (_chunks[_current].Count == QuadsPerChunk)
                {
                    _current = (_current + 1) % ChunkCount;
                    dirty.Remove(_chunks[_current]);
                    _chunks[_current].Clear();
                }
                Chunk chunk = _chunks[_current];
                int vertex = AddQuad(chunk, p, point, _previousStartsStrip[wheel]);
                _tails[wheel] = new Tail(chunk, chunk.Generation, vertex + 2);
                _previousStartsStrip[wheel] = false;
                dirty.Add(chunk);
            }
            else
            {
                _tails[wheel] = null;
                _previousStartsStrip[wheel] = true;
            }
            _previousPoints[wheel] = point;
        }
        foreach (Chunk chunk in dirty) Upload(chunk);
    }

    private static int AddQuad(Chunk chunk, SkidPointView a, SkidPointView b, bool aStartsStrip)
    {
        int start = chunk.Vertices.Count;
        NVector3 heading = new(b.Position.X - a.Position.X, 0f, b.Position.Z - a.Position.Z);
        AddEnd(chunk, a, heading, 0, aStartsStrip); AddEnd(chunk, b, heading, 1, false);
        chunk.Indices.Add(start);
        chunk.Indices.Add(start + 2);
        chunk.Indices.Add(start + 1);
        chunk.Indices.Add(start + 1);
        chunk.Indices.Add(start + 2);
        chunk.Indices.Add(start + 3);
        return start;
    }

    private static void AddEnd(Chunk chunk, SkidPointView point, NVector3 heading, float v, bool startsStrip)
    {
        NVector3 normal = point.Normal.LengthSquared() > 1e-8f ? NVector3.Normalize(point.Normal) : NVector3.UnitY;
        NVector3 side = NVector3.Cross(normal, heading);
        side = side.LengthSquared() > 1e-8f ? NVector3.Normalize(side) : -NVector3.UnitX;
        NVector3 center = point.Position + normal * .01f;
        Vector3 godotNormal = new(normal.X, normal.Y, normal.Z);
        for (int i = 0; i < 2; i++)
        {
            NVector3 edge = center + side * (point.Width * (i == 0 ? -.5f : .5f));
            chunk.Vertices.Add(new Vector3(edge.X, edge.Y, edge.Z));
            chunk.Normals.Add(godotNormal);
            chunk.Uvs.Add(new(i, v));
            chunk.Colors.Add(new Color(1, 1, 1, v == 1 || startsStrip ? 0 : Math.Clamp(point.Intensity01, 0, 1)));
        }
    }

    private static void Upload(Chunk chunk)
    {
        int count = chunk.Vertices.Count;
        if (count == 0) return;
        Fill(chunk.Vertices, chunk.WorkVertices, count);
        Fill(chunk.Normals, chunk.WorkNormals, count);
        Fill(chunk.Uvs, chunk.WorkUvs, count);
        Fill(chunk.Colors, chunk.WorkColors, count);
        Span<int> indices = chunk.WorkIndices;
        CollectionsMarshal.AsSpan(chunk.Indices).CopyTo(indices);
        indices[chunk.Indices.Count..].Clear(); // all equal to vertex 0: zero-area triangles
        global::Godot.Collections.Array arrays = chunk.Arrays;
        arrays[(int)Mesh.ArrayType.Vertex] = chunk.WorkVertices;
        arrays[(int)Mesh.ArrayType.Normal] = chunk.WorkNormals;
        arrays[(int)Mesh.ArrayType.TexUV] = chunk.WorkUvs;
        arrays[(int)Mesh.ArrayType.Color] = chunk.WorkColors;
        arrays[(int)Mesh.ArrayType.Index] = chunk.WorkIndices;
        chunk.Mesh.ClearSurfaces();
        chunk.Mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    /// <summary>Copies the list into the work array; the surplus repeats element 0 so the bounds are unchanged.</summary>
    private static void Fill<T>(List<T> source, T[] work, int count)
    {
        CollectionsMarshal.AsSpan(source).CopyTo(work);
        work.AsSpan(count).Fill(work[0]);
    }
}
