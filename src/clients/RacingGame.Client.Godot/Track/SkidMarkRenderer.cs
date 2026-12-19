using System.Runtime.InteropServices;
using Godot;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Session-local, bounded skid ribbon meshes, updated on the scene thread. Each chunk (64 × 512 quads) owns one surface created once at full
/// capacity (fixed quad index pattern, unused quads degenerate); a chunk that changed rewrites only the blocks of vertices that moved, through
/// <see cref="ArrayMesh.SurfaceUpdateVertexRegion"/> and <see cref="ArrayMesh.SurfaceUpdateAttributeRegion"/> with reused byte arrays: no
/// managed allocation while a ribbon grows.
/// </summary>
public partial class SkidMarkRenderer : Node3D
{
    public const int ChunkCount = 64, QuadsPerChunk = 512;
    private const int ChunkVertices = QuadsPerChunk * 4;
    // Update granularity (16 quads): the byte arrays below have exactly this size, as the region calls take the whole array.
    private const int BlockVertices = 64;
    // Godot 4 surface layout (checked byte for byte against a full upload by VerifyAgainstFullUpload): the vertex buffer holds every position (3 floats)
    // then every normal and tangent (octahedral, 4 + 4 bytes); the attribute buffer interleaves colour (RGBA8) then UV (2 floats) per vertex.
    // The tangent is given (the engine would otherwise derive one from each normal, which a partial update cannot reproduce): constant, the skid shader
    // never reads it.
    private const int PositionStride = 12, NormalStride = 8, AttributeStride = 12;
    // Octahedral tangent (1, 0, 0) with positive sign, as the engine packs it.
    private const uint TangentWord = 0xBFFFFFFFu;
    private static readonly byte[] PositionBlock = new byte[BlockVertices * PositionStride], NormalBlock = new byte[BlockVertices * NormalStride],
        AttributeBlock = new byte[BlockVertices * AttributeStride];
    private sealed class Chunk
    {
        // Capacity of a full chunk reserved at construction: a ribbon growing while driving never reallocates a list.
        public readonly List<Vector3> Vertices = new(ChunkVertices);
        public readonly List<Vector3> Normals = new(ChunkVertices);
        public readonly List<Vector2> Uvs = new(ChunkVertices);
        public readonly List<Color> Colors = new(ChunkVertices);
        public MeshInstance3D Instance = null!;
        public ArrayMesh Mesh = null!;
        public int Generation;
        // Vertices touched since the last upload ([DirtyFrom, DirtyTo)); Rewrite: the chunk was cleared, every vertex is rewritten.
        public int DirtyFrom = int.MaxValue, DirtyTo;
        public bool Rewrite;
        public Vector3 Min = new(float.MaxValue, float.MaxValue, float.MaxValue), Max = new(float.MinValue, float.MinValue, float.MinValue);
        public int Count => Vertices.Count / 4;
        public void Touch(int from, int to) { DirtyFrom = Math.Min(DirtyFrom, from); DirtyTo = Math.Max(DirtyTo, to); }
        public void Clear()
        {
            Generation++;
            Vertices.Clear(); Normals.Clear(); Uvs.Clear(); Colors.Clear();
            Rewrite = true;
            Min = new(float.MaxValue, float.MaxValue, float.MaxValue);
            Max = new(float.MinValue, float.MinValue, float.MinValue);
        }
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
        global::Godot.Collections.Array arrays = EmptySurface();
        for (int i = 0; i < _chunks.Length; i++)
        {
            Chunk chunk = _chunks[i];
            chunk.Mesh = new ArrayMesh();
            chunk.Mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUseDynamicUpdate);
            // The surface holds degenerate quads only: its bounds are set from the quads actually written.
            chunk.Mesh.CustomAabb = new Aabb();
            // Chunk 0 stays visible: its surface (same format as every chunk) makes the skid shader compile at load, not at the first trace in a race.
            chunk.Instance = new MeshInstance3D { MaterialOverride = material, Mesh = chunk.Mesh, Visible = i == 0 };
            AddChild(chunk.Instance);
        }
    }

    /// <summary>
    /// Surface of a whole chunk, created once: every quad degenerate (all vertices equal, zero area) and the fixed index pattern of the quads.
    /// Vertex, normal, UV, colour and index arrays, like the surfaces the chunks have always had.
    /// </summary>
    private static global::Godot.Collections.Array EmptySurface()
    {
        Vector3[] normals = new Vector3[ChunkVertices];
        Array.Fill(normals, Vector3.Up);
        Color[] colors = new Color[ChunkVertices];
        Array.Fill(colors, new Color(1, 1, 1, 0));
        int[] indices = new int[QuadsPerChunk * 6];
        for (int quad = 0; quad < QuadsPerChunk; quad++)
        {
            int start = quad * 4, at = quad * 6;
            indices[at] = start; indices[at + 1] = start + 2; indices[at + 2] = start + 1;
            indices[at + 3] = start + 1; indices[at + 4] = start + 2; indices[at + 5] = start + 3;
        }
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[ChunkVertices];
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        float[] tangents = new float[ChunkVertices * 4];
        for (int v = 0; v < ChunkVertices; v++) { tangents[v * 4] = 1f; tangents[v * 4 + 3] = 1f; }
        arrays[(int)Mesh.ArrayType.Tangent] = tangents;
        arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[ChunkVertices];
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        return arrays;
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
                    tail.Chunk.Touch(tail.Vertex, tail.Vertex + 2);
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
        chunk.Touch(start, start + 4);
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
            Vector3 vertex = new(edge.X, edge.Y, edge.Z);
            chunk.Vertices.Add(vertex);
            chunk.Normals.Add(godotNormal);
            chunk.Uvs.Add(new(i, v));
            chunk.Colors.Add(new Color(1, 1, 1, v == 1 || startsStrip ? 0 : Math.Clamp(point.Intensity01, 0, 1)));
            chunk.Min = chunk.Min.Min(vertex);
            chunk.Max = chunk.Max.Max(vertex);
        }
    }

    /// <summary>
    /// Writes the blocks of vertices touched since the last upload (the whole chunk after a clear). A vertex past the last quad repeats vertex 0, so the
    /// unused quads stay degenerate and the bounds are the ones of the quads in use.
    /// </summary>
    private static void Upload(Chunk chunk)
    {
        int count = chunk.Vertices.Count;
        if (count == 0) return;
        int from = chunk.Rewrite ? 0 : chunk.DirtyFrom, to = chunk.Rewrite ? ChunkVertices : Math.Min(chunk.DirtyTo, count);
        chunk.Rewrite = false;
        chunk.DirtyFrom = int.MaxValue;
        chunk.DirtyTo = 0;
        if (to <= from) return;
        for (int block = from / BlockVertices; block <= (to - 1) / BlockVertices; block++)
        {
            WriteBlock(chunk, block * BlockVertices, count);
            chunk.Mesh.SurfaceUpdateVertexRegion(0, block * BlockVertices * PositionStride, PositionBlock);
            chunk.Mesh.SurfaceUpdateVertexRegion(0, ChunkVertices * PositionStride + block * BlockVertices * NormalStride, NormalBlock);
            chunk.Mesh.SurfaceUpdateAttributeRegion(0, block * BlockVertices * AttributeStride, AttributeBlock);
        }
        // A flat ribbon has no thickness: the engine pads a surface's own bounds by 1e-5, so does this.
        chunk.Mesh.CustomAabb = new Aabb(chunk.Min, (chunk.Max - chunk.Min).Max(new Vector3(1e-5f, 1e-5f, 1e-5f)));
        chunk.Instance.Visible = true;
    }

    /// <summary>Fills the three block arrays with the vertices [first, first + BlockVertices), in the buffer formats of the surface.</summary>
    private static void WriteBlock(Chunk chunk, int first, int count)
    {
        Span<float> positions = MemoryMarshal.Cast<byte, float>(PositionBlock.AsSpan());
        Span<uint> normals = MemoryMarshal.Cast<byte, uint>(NormalBlock.AsSpan());
        Span<byte> attributes = AttributeBlock;
        for (int i = 0; i < BlockVertices; i++)
        {
            int source = first + i < count ? first + i : 0;
            Vector3 vertex = chunk.Vertices[source];
            positions[i * 3] = vertex.X; positions[i * 3 + 1] = vertex.Y; positions[i * 3 + 2] = vertex.Z;
            normals[i * 2] = EncodeNormal(chunk.Normals[source]);
            normals[i * 2 + 1] = TangentWord;
            Color color = chunk.Colors[source];
            Span<byte> row = attributes.Slice(i * AttributeStride, AttributeStride);
            row[0] = ToByte(color.R); row[1] = ToByte(color.G); row[2] = ToByte(color.B); row[3] = ToByte(color.A);
            Vector2 uv = chunk.Uvs[source];
            MemoryMarshal.Write(row[4..], uv.X);
            MemoryMarshal.Write(row[8..], uv.Y);
        }
    }

    private static byte ToByte(float value) => (byte)Math.Clamp((int)(value * 255.0), 0, 255);

    /// <summary>Octahedral encoding of a normal on two 16-bit unsigned values, as the engine packs it in the vertex buffer.</summary>
    private static uint EncodeNormal(Vector3 normal)
    {
        float sum = Math.Abs(normal.X) + Math.Abs(normal.Y) + Math.Abs(normal.Z);
        Vector3 n = normal / sum;
        float x = n.X, y = n.Y;
        if (n.Z < 0f)
        {
            x = (1f - Math.Abs(n.Y)) * (n.X >= 0f ? 1f : -1f);
            y = (1f - Math.Abs(n.X)) * (n.Y >= 0f ? 1f : -1f);
        }
        x = x * 0.5f + 0.5f;
        y = y * 0.5f + 0.5f;
        ushort low = (ushort)Math.Clamp((int)(x * ushort.MaxValue), 0, ushort.MaxValue), high = (ushort)Math.Clamp((int)(y * ushort.MaxValue), 0, ushort.MaxValue);
        if (low == 0 && high == ushort.MaxValue) low = ushort.MaxValue; // (1, 0) and (0, 1) decode alike: the engine keeps the second
        return low | ((uint)high << 16);
    }

    /// <summary>
    /// For the check: compares every used chunk with a mesh made by a full upload (all arrays, one <c>AddSurfaceFromArrays</c>) from the same lists: formats,
    /// vertices, normals, UVs, colours, indices and bounds, and degenerate unused quads. Returns "" when identical, else the first difference.
    /// </summary>
    internal string VerifyAgainstFullUpload()
    {
        for (int index = 0; index < _chunks.Length; index++)
        {
            Chunk chunk = _chunks[index];
            int count = chunk.Vertices.Count;
            if (count == 0) continue;
            Vector3[] vertices = new Vector3[ChunkVertices], normals = new Vector3[ChunkVertices];
            Vector2[] uvs = new Vector2[ChunkVertices];
            Color[] colors = new Color[ChunkVertices];
            for (int v = 0; v < ChunkVertices; v++)
            {
                int source = v < count ? v : 0;
                vertices[v] = chunk.Vertices[source]; normals[v] = chunk.Normals[source]; uvs[v] = chunk.Uvs[source]; colors[v] = chunk.Colors[source];
            }
            global::Godot.Collections.Array arrays = EmptySurface();
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.TexUV] = uvs;
            arrays[(int)Mesh.ArrayType.Color] = colors;
            ArrayMesh reference = new();
            reference.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            Mesh.ArrayFormat dynamic = Mesh.ArrayFormat.FlagUseDynamicUpdate;
            if ((chunk.Mesh.SurfaceGetFormat(0) & ~dynamic) != (reference.SurfaceGetFormat(0) & ~dynamic))
                return $"chunk {index} : format {chunk.Mesh.SurfaceGetFormat(0)} au lieu de {reference.SurfaceGetFormat(0)}";
            global::Godot.Collections.Array actual = chunk.Mesh.SurfaceGetArrays(0), expected = reference.SurfaceGetArrays(0);
            Vector3[] actualVertices = (Vector3[])actual[(int)Mesh.ArrayType.Vertex], expectedVertices = (Vector3[])expected[(int)Mesh.ArrayType.Vertex];
            Vector3[] actualNormals = (Vector3[])actual[(int)Mesh.ArrayType.Normal], expectedNormals = (Vector3[])expected[(int)Mesh.ArrayType.Normal];
            Vector2[] actualUvs = (Vector2[])actual[(int)Mesh.ArrayType.TexUV], expectedUvs = (Vector2[])expected[(int)Mesh.ArrayType.TexUV];
            Color[] actualColors = (Color[])actual[(int)Mesh.ArrayType.Color], expectedColors = (Color[])expected[(int)Mesh.ArrayType.Color];
            int[] actualIndices = (int[])actual[(int)Mesh.ArrayType.Index], expectedIndices = (int[])expected[(int)Mesh.ArrayType.Index];
            if (!actualIndices.AsSpan().SequenceEqual(expectedIndices)) return $"chunk {index} : indices différents";
            // Buffers byte for byte, for the vertices in use: positions, then normals and tangents; attributes.
            global::Godot.Collections.Dictionary actualData = RenderingServer.MeshGetSurface(chunk.Mesh.GetRid(), 0), expectedData = RenderingServer.MeshGetSurface(reference.GetRid(), 0);
            byte[] actualVertexData = (byte[])actualData["vertex_data"], expectedVertexData = (byte[])expectedData["vertex_data"];
            byte[] actualAttributes = (byte[])actualData["attribute_data"], expectedAttributes = (byte[])expectedData["attribute_data"];
            if (actualVertexData.Length != expectedVertexData.Length || actualAttributes.Length != expectedAttributes.Length)
                return $"chunk {index} : tailles de tampons {actualVertexData.Length}/{actualAttributes.Length} au lieu de {expectedVertexData.Length}/{expectedAttributes.Length}";
            if (!actualVertexData.AsSpan(0, count * PositionStride).SequenceEqual(expectedVertexData.AsSpan(0, count * PositionStride)))
                return $"chunk {index} : octets des positions différents";
            if (!actualVertexData.AsSpan(ChunkVertices * PositionStride, count * NormalStride).SequenceEqual(expectedVertexData.AsSpan(ChunkVertices * PositionStride, count * NormalStride)))
                return $"chunk {index} : octets des normales différents";
            if (!actualAttributes.AsSpan(0, count * AttributeStride).SequenceEqual(expectedAttributes.AsSpan(0, count * AttributeStride)))
                return $"chunk {index} : octets des attributs différents";
            for (int v = 0; v < count; v++)
            {
                if (actualVertices[v] != expectedVertices[v]) return $"chunk {index} sommet {v} : {actualVertices[v]} au lieu de {expectedVertices[v]}";
                if (actualNormals[v] != expectedNormals[v]) return $"chunk {index} normale {v} : {actualNormals[v]} au lieu de {expectedNormals[v]}";
                if (actualUvs[v] != expectedUvs[v]) return $"chunk {index} UV {v} : {actualUvs[v]} au lieu de {expectedUvs[v]}";
                if (actualColors[v] != expectedColors[v]) return $"chunk {index} couleur {v} : {actualColors[v]} au lieu de {expectedColors[v]}";
            }
            for (int v = count; v < ChunkVertices; v++)
                if (actualVertices[v] != actualVertices[v & ~3]) return $"chunk {index} : quad {v / 4} inutilisé non dégénéré";
            Aabb bounds = chunk.Mesh.CustomAabb, wanted = reference.GetAabb();
            if (!bounds.Position.IsEqualApprox(wanted.Position) || !bounds.Size.IsEqualApprox(wanted.Size)) return $"chunk {index} : bornes {bounds} au lieu de {wanted}";
            if (!chunk.Instance.Visible) return $"chunk {index} : utilisé mais caché";
        }
        return "";
    }
}
