using System.Text.Json;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/TracksideChecks.cs (plan 126).</summary>
public sealed class TracksideTests
{
    [Fact(DisplayName = "bordpiste : mobiles racines à clé replace résoluble")]
    public void TracksideBinding_RootsResolvable() => RootsResolvable();

    /// <summary>Chaque mobile racine de chaque circuit à manifeste a au moins une clé <c>replace</c> résoluble (fichier présent, index ou nœud existant).</summary>
    private static void RootsResolvable()
    {
        string stages = Path.Combine(TestPaths.Content, "stages");
        foreach (string manifest in Directory.GetFiles(stages, "trackside_physics.json", SearchOption.AllDirectories))
        {
            string dir = Path.GetDirectoryName(manifest)!;
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifest));
            foreach (JsonElement obj in doc.RootElement.GetProperty("objects").EnumerateArray())
            {
                if (obj.TryGetProperty("parentId", out JsonElement parent) && parent.ValueKind == JsonValueKind.String) continue;
                if (obj.GetProperty("family").GetString() != "mobile") continue;
                string id = obj.GetProperty("id").GetString()!;
                bool ok = obj.TryGetProperty("visuals", out JsonElement visuals) && visuals.EnumerateArray()
                    .Any(v => v.GetProperty("mode").GetString() == "replace" && Resolves(dir, v));
                if (!ok) throw new InvalidOperationException($"{Path.GetFileName(dir)}/{id} : aucune clé replace résoluble");
            }
        }
    }

    private static bool Resolves(string dir, JsonElement visual)
    {
        string path = Path.Combine(dir, visual.GetProperty("file").GetString()!);
        if (!File.Exists(path)) return false;
        if (visual.TryGetProperty("indices", out JsonElement indices)) return indices.GetArrayLength() > 0;
        if (!visual.TryGetProperty("nodeName", out JsonElement name)) return false;
        using FileStream stream = File.OpenRead(path);
        Span<byte> head = stackalloc byte[20];
        if (stream.Read(head) != 20) return false;
        int length = BitConverter.ToInt32(head[12..16]);
        byte[] json = new byte[length];
        if (stream.Read(json) != length) return false;
        using JsonDocument gltf = JsonDocument.Parse(json);
        return gltf.RootElement.GetProperty("nodes").EnumerateArray()
            .Any(n => n.TryGetProperty("name", out JsonElement nn) && nn.GetString() == name.GetString());
    }
}
