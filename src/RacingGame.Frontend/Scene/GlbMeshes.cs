using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Maillages d'un GLB lus à la demande : partie JSON entière, puis seuls les accesseurs des primitives retenues dans la partie binaire (le GLB d'un circuit
/// pèse jusqu'à 1 Go, ses textures n'en sont pas lues). Nœuds parcourus depuis la scène par défaut, matrices composées (repère de la scène glTF).
/// </summary>
internal sealed class GlbMeshes : IDisposable
{
    private const uint BinChunk = 0x004E4942;
    private readonly Stream _stream;
    private readonly JsonDocument _document;
    private readonly long _binary;
    private readonly Dictionary<int, float[]> _floats = [];
    private readonly Dictionary<int, int[]> _indices = [];

    /// <summary>Primitive en triangles d'un nœud : matériau, nom du nœud, matrice monde, positions, UV (nulles sans <c>TEXCOORD_0</c>), indices (nuls : non indexée).</summary>
    public readonly record struct Primitive(int Material, string Node, Matrix4x4 World, float[] Positions, float[]? Uvs, int[]? Indices);

    private GlbMeshes(Stream stream, JsonDocument document, long binary)
    {
        _stream = stream;
        _document = document;
        _binary = binary;
    }

    /// <summary>Ouvre le GLB ; absent : null. Illisible : <see cref="InvalidDataException"/>.</summary>
    public static GlbMeshes? Open(IContentStore store, string path)
    {
        if (!store.FileExists(path)) return null;
        Stream stream = store.OpenRead(path);
        try
        {
            Span<byte> header = stackalloc byte[20];
            stream.ReadExactly(header);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header) != 0x46546C67) throw new InvalidDataException($"{path} : en-tête GLB absent.");
            int length = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
            byte[] json = new byte[length];
            stream.ReadExactly(json);
            JsonDocument document = JsonDocument.Parse(json);
            stream.ReadExactly(header[..8]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) != BinChunk)
            {
                document.Dispose();
                throw new InvalidDataException($"{path} : partie binaire absente.");
            }
            return new GlbMeshes(stream, document, 20L + length + 8);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public JsonElement Root => _document.RootElement;

    /// <summary>Nom et mode alpha (<c>OPAQUE</c> par défaut) de chaque matériau, dans l'ordre de leurs indices.</summary>
    public (string Name, string AlphaMode)[] Materials()
    {
        if (!Root.TryGetProperty("materials", out JsonElement materials)) return [];
        return [.. materials.EnumerateArray().Select(m => (m.TryGetProperty("name", out JsonElement n) ? n.GetString() ?? "" : "",
            m.TryGetProperty("alphaMode", out JsonElement a) ? a.GetString() ?? "OPAQUE" : "OPAQUE"))];
    }

    /// <summary>
    /// Primitives en triangles des nœuds de la scène par défaut (préordre, enfants dans l'ordre du fichier) dont <paramref name="wanted"/> retient le
    /// matériau et le nom du nœud ; un accesseur partagé n'est lu qu'une fois.
    /// </summary>
    public IEnumerable<Primitive> Primitives(Func<int, string, bool> wanted)
    {
        if (!Root.TryGetProperty("nodes", out JsonElement nodes) || !Root.TryGetProperty("meshes", out JsonElement meshes)) yield break;
        int count = nodes.GetArrayLength();
        Stack<(int Node, Matrix4x4 Parent)> stack = [];
        foreach (int root in Roots(nodes).Reverse()) stack.Push((root, Matrix4x4.Identity));
        HashSet<int> seen = [];
        while (stack.Count > 0)
        {
            (int index, Matrix4x4 parent) = stack.Pop();
            if ((uint)index >= (uint)count || !seen.Add(index)) continue;
            JsonElement node = nodes[index];
            Matrix4x4 world = Local(node) * parent;
            if (node.TryGetProperty("children", out JsonElement children))
                for (int c = children.GetArrayLength() - 1; c >= 0; c--) stack.Push((children[c].GetInt32(), world));
            if (!node.TryGetProperty("mesh", out JsonElement meshIndex)) continue;
            string name = node.TryGetProperty("name", out JsonElement n) ? n.GetString() ?? "" : "";
            foreach (JsonElement primitive in meshes[meshIndex.GetInt32()].GetProperty("primitives").EnumerateArray())
            {
                if (primitive.TryGetProperty("mode", out JsonElement mode) && mode.GetInt32() != 4) continue;
                if (!primitive.TryGetProperty("material", out JsonElement material) || !wanted(material.GetInt32(), name)) continue;
                JsonElement attributes = primitive.GetProperty("attributes");
                if (!attributes.TryGetProperty("POSITION", out JsonElement position)) continue;
                float[]? uvs = attributes.TryGetProperty("TEXCOORD_0", out JsonElement uv) ? Floats(uv.GetInt32()) : null;
                int[]? indices = primitive.TryGetProperty("indices", out JsonElement ids) ? Indices(ids.GetInt32()) : null;
                yield return new Primitive(material.GetInt32(), name, world, Floats(position.GetInt32()), uvs, indices);
            }
        }
    }

    private IEnumerable<int> Roots(JsonElement nodes)
    {
        if (Root.TryGetProperty("scenes", out JsonElement scenes) && scenes.GetArrayLength() > 0)
        {
            int scene = Root.TryGetProperty("scene", out JsonElement s) ? s.GetInt32() : 0;
            if (scenes[scene].TryGetProperty("nodes", out JsonElement roots)) return [.. roots.EnumerateArray().Select(r => r.GetInt32())];
            return [];
        }
        HashSet<int> children = [];
        foreach (JsonElement node in nodes.EnumerateArray())
            if (node.TryGetProperty("children", out JsonElement c)) children.UnionWith(c.EnumerateArray().Select(x => x.GetInt32()));
        return Enumerable.Range(0, nodes.GetArrayLength()).Where(i => !children.Contains(i));
    }

    /// <summary>Matrice locale du nœud (convention vecteur ligne de System.Numerics : <c>p' = p × M</c>).</summary>
    private static Matrix4x4 Local(JsonElement node)
    {
        if (node.TryGetProperty("matrix", out JsonElement m))
        {
            float[] v = [.. m.EnumerateArray().Select(e => e.GetSingle())];
            // glTF : colonnes successives ; transposée, elle devient la matrice en vecteur ligne.
            return new Matrix4x4(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10], v[11], v[12], v[13], v[14], v[15]);
        }
        Vector3 scale = node.TryGetProperty("scale", out JsonElement s) ? new(s[0].GetSingle(), s[1].GetSingle(), s[2].GetSingle()) : Vector3.One;
        Quaternion rotation = node.TryGetProperty("rotation", out JsonElement r)
            ? new(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle()) : Quaternion.Identity;
        Vector3 translation = node.TryGetProperty("translation", out JsonElement t) ? new(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : Vector3.Zero;
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(translation);
    }

    /// <summary>Valeurs d'un accesseur VEC2 ou VEC3 en flottants (entiers normalisés ramenés à [0, 1] ou [-1, 1]).</summary>
    private float[] Floats(int accessor)
    {
        if (_floats.TryGetValue(accessor, out float[]? cached)) return cached;
        (byte[] data, int count, int width, int component, int stride, bool normalized) = Read(accessor);
        float[] values = new float[count * width];
        int size = ComponentSize(component);
        for (int i = 0; i < count; i++)
            for (int w = 0; w < width; w++)
            {
                ReadOnlySpan<byte> at = data.AsSpan(i * stride + w * size, size);
                values[i * width + w] = component switch
                {
                    5126 => BinaryPrimitives.ReadSingleLittleEndian(at),
                    5121 => normalized ? at[0] / 255f : at[0],
                    5120 => normalized ? MathF.Max((sbyte)at[0] / 127f, -1f) : (sbyte)at[0],
                    5123 => normalized ? BinaryPrimitives.ReadUInt16LittleEndian(at) / 65535f : BinaryPrimitives.ReadUInt16LittleEndian(at),
                    5122 => normalized ? MathF.Max(BinaryPrimitives.ReadInt16LittleEndian(at) / 32767f, -1f) : BinaryPrimitives.ReadInt16LittleEndian(at),
                    _ => throw new InvalidDataException($"accesseur {accessor} : composante {component} non prise en charge."),
                };
            }
        return _floats[accessor] = values;
    }

    private int[] Indices(int accessor)
    {
        if (_indices.TryGetValue(accessor, out int[]? cached)) return cached;
        (byte[] data, int count, _, int component, int stride, _) = Read(accessor);
        int[] values = new int[count];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> at = data.AsSpan(i * stride);
            values[i] = component switch
            {
                5121 => at[0],
                5123 => BinaryPrimitives.ReadUInt16LittleEndian(at),
                5125 => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(at)),
                _ => throw new InvalidDataException($"indices {accessor} : composante {component} non prise en charge."),
            };
        }
        return _indices[accessor] = values;
    }

    private (byte[] Data, int Count, int Width, int Component, int Stride, bool Normalized) Read(int index)
    {
        JsonElement accessor = Root.GetProperty("accessors")[index];
        if (accessor.TryGetProperty("sparse", out _) || !accessor.TryGetProperty("bufferView", out JsonElement viewIndex))
            throw new InvalidDataException($"accesseur {index} : creux ou sans vue, non pris en charge.");
        JsonElement view = Root.GetProperty("bufferViews")[viewIndex.GetInt32()];
        if (view.TryGetProperty("buffer", out JsonElement buffer) && buffer.GetInt32() != 0)
            throw new InvalidDataException($"accesseur {index} : tampon externe, non pris en charge.");
        int component = accessor.GetProperty("componentType").GetInt32(), count = accessor.GetProperty("count").GetInt32();
        int width = accessor.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, var t => throw new InvalidDataException($"accesseur {index} : type {t}.") };
        int element = ComponentSize(component) * width;
        int stride = view.TryGetProperty("byteStride", out JsonElement s) ? s.GetInt32() : element;
        long start = _binary + (view.TryGetProperty("byteOffset", out JsonElement vo) ? vo.GetInt64() : 0)
            + (accessor.TryGetProperty("byteOffset", out JsonElement ao) ? ao.GetInt64() : 0);
        byte[] data = new byte[count == 0 ? 0 : (long)stride * (count - 1) + element];
        _stream.Seek(start, SeekOrigin.Begin);
        _stream.ReadExactly(data);
        bool normalized = accessor.TryGetProperty("normalized", out JsonElement n) && n.GetBoolean();
        return (data, count, width, component, stride, normalized);
    }

    private static int ComponentSize(int component) => component switch
    {
        5120 or 5121 => 1,
        5122 or 5123 => 2,
        5125 or 5126 => 4,
        _ => throw new InvalidDataException($"composante {component} inconnue."),
    };

    public void Dispose()
    {
        _document.Dispose();
        _stream.Dispose();
    }
}
