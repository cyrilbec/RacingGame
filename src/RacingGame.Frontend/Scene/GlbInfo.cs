using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Partie JSON d'un GLB : nœuds nommés (avec maillage, extras) et noms de matériaux. Absent ou illisible : null.</summary>
internal sealed class GlbInfo
{
    private readonly Dictionary<string, JsonElement> _nodes = [];
    private readonly JsonDocument _document;

    private GlbInfo(JsonDocument document)
    {
        _document = document;
        if (document.RootElement.TryGetProperty("nodes", out JsonElement nodes))
            foreach (JsonElement node in nodes.EnumerateArray())
                if (node.TryGetProperty("name", out JsonElement name) && name.GetString() is { } n) _nodes.TryAdd(n, node);
    }

    public static GlbInfo? Read(IContentStore store, string path)
    {
        if (!store.FileExists(path)) return null;
        try
        {
            using Stream stream = store.OpenRead(path);
            Span<byte> header = stackalloc byte[20];
            stream.ReadExactly(header);
            int length = BitConverter.ToInt32(header[12..16]);
            byte[] json = new byte[length];
            stream.ReadExactly(json);
            return new GlbInfo(JsonDocument.Parse(json));
        }
        catch (Exception ex) when (ex is JsonException or EndOfStreamException or IOException)
        {
            return null;
        }
    }

    /// <summary>Le nœud porte un maillage (comme <c>FindChild(nom)</c> sur un <c>MeshInstance3D</c> en Godot).</summary>
    public bool HasMesh(string node) => _nodes.TryGetValue(node, out JsonElement e) && e.TryGetProperty("mesh", out _);

    /// <summary>Noms des nœuds qui portent un maillage : premier nom en cas de doublon, ordre du fichier.</summary>
    public IEnumerable<string> MeshNodeNames() => _nodes.Where(p => p.Value.TryGetProperty("mesh", out _)).Select(p => p.Key);

    public float Extra(string node, string key) =>
        _nodes.TryGetValue(node, out JsonElement e) && e.TryGetProperty("extras", out JsonElement x) && x.TryGetProperty(key, out JsonElement v) ? v.GetSingle() : 0f;

    public IEnumerable<string> MaterialNames()
    {
        if (_document.RootElement.TryGetProperty("materials", out JsonElement materials))
            foreach (JsonElement m in materials.EnumerateArray())
                if (m.TryGetProperty("name", out JsonElement n) && n.GetString() is { } s) yield return s;
    }
}
