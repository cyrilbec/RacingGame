using Godot;
using RacingGame.Host;
using RacingGame.Session;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Track;

/// <summary>Session-local, bounded skid ribbon meshes, updated on the scene thread.</summary>
public partial class SkidMarkRenderer : Node3D
{
    public const int ChunkCount = 16, QuadsPerChunk = 2048;
    private sealed class Chunk
    {
        public readonly List<Vector3> Vertices = [];
        public readonly List<Vector3> Normals = [];
        public readonly List<Vector2> Uvs = [];
        public readonly List<Color> Colors = [];
        public readonly List<int> Indices = [];
        public MeshInstance3D Instance = null!;
        public int Generation;
        public int Count => Indices.Count / 6;
        public void Clear() { Generation++; Vertices.Clear(); Normals.Clear(); Uvs.Clear(); Colors.Clear(); Indices.Clear(); }
    }
    private readonly record struct Tail(Chunk Chunk, int Generation, int Vertex);
    private readonly Chunk[] _chunks = Enumerable.Range(0, ChunkCount).Select(_ => new Chunk()).ToArray();
    private readonly SkidMarkSample?[] _previous = new SkidMarkSample?[4];
    private readonly Tail?[] _tails = new Tail?[4];
    private readonly SkidPointView?[] _previousPoints = new SkidPointView?[4];
    private readonly bool[] _previousStartsStrip = new bool[4];
    private int _current;
    public int QuadCount => _chunks.Sum(c => c.Count);

    public override void _Ready()
    {
        ShaderMaterial material = new() { Shader = GD.Load<Shader>("res://Track/SkidMark.gdshader") };
        foreach (Chunk chunk in _chunks)
        {
            chunk.Instance = new MeshInstance3D { MaterialOverride = material };
            AddChild(chunk.Instance);
        }
    }

    public void Drain(SkidMarkQueue queue)
    {
        HashSet<Chunk> dirty = [];
        while (queue.TryDequeue(out SkidMarkSample sample))
        {
            if ((uint)sample.Wheel >= _previous.Length) continue;
            SkidMarkSample? previous = _previous[sample.Wheel];
            if (!sample.StartsStrip && previous is { } p && p.Attempt == sample.Attempt)
            {
                if (!p.StartsStrip && _tails[sample.Wheel] is { } tail && tail.Generation == tail.Chunk.Generation)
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
                int vertex = AddQuad(chunk, p, sample);
                _tails[sample.Wheel] = new Tail(chunk, chunk.Generation, vertex + 2);
                dirty.Add(chunk);
            }
            else _tails[sample.Wheel] = null;
            _previous[sample.Wheel] = sample;
        }
        foreach (Chunk chunk in dirty) Upload(chunk);
    }

    /// <summary>
    /// Même rendu que <see cref="Drain(SkidMarkQueue)"/> à partir des points de <see cref="HostBuffers"/> (repère moteur). Une bande est
    /// une suite de points de même <see cref="SkidPointView.RibbonId"/> ; la direction de la bande, que la file portait en cap, est
    /// celle du segment entre deux points (cap horizontal), et le décalage au-dessus de la route est toujours celui de la route (1 cm).
    /// </summary>
    public void Drain(ReadOnlySpan<SkidPointView> points)
    {
        HashSet<Chunk> dirty = [];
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
        chunk.Indices.AddRange([start, start + 2, start + 1, start + 1, start + 2, start + 3]);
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

    private static int AddQuad(Chunk chunk, SkidMarkSample a, SkidMarkSample b)
    {
        int start = chunk.Vertices.Count;
        AddEnd(chunk, a, 0); AddEnd(chunk, b, 1);
        chunk.Indices.AddRange([start, start + 2, start + 1, start + 1, start + 2, start + 3]);
        return start;
    }

    private static void AddEnd(Chunk chunk, SkidMarkSample sample, float v)
    {
        NVector3 normal = sample.NormalUp.LengthSquared() > 1e-8f ? NVector3.Normalize(sample.NormalUp) : NVector3.UnitZ;
        NVector3 heading = new(sample.HeadingXY.X, sample.HeadingXY.Y, 0);
        NVector3 side = NVector3.Cross(normal, heading);
        side = side.LengthSquared() > 1e-8f ? NVector3.Normalize(side) : NVector3.UnitY;
        NVector3 center = sample.PositionMeters + normal * (sample.OnCurb ? .02f : .01f);
        Vector3 godotNormal = CoordinateConverter.ToGodotPosition(normal);
        for (int i = 0; i < 2; i++)
        {
            chunk.Vertices.Add(CoordinateConverter.ToGodotPosition(center + side * (sample.WidthMeters * (i == 0 ? -.5f : .5f))));
            chunk.Normals.Add(godotNormal);
            chunk.Uvs.Add(new(i, v));
            chunk.Colors.Add(new Color(1, 1, 1, v == 1 || sample.StartsStrip ? 0 : Math.Clamp(sample.Intensity01, 0, 1)));
        }
    }

    private static void Upload(Chunk chunk)
    {
        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = chunk.Vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = chunk.Normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = chunk.Uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = chunk.Colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = chunk.Indices.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        chunk.Instance.Mesh = mesh;
    }
}
