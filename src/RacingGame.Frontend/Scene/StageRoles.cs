using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Matériau d'eau d'une spéciale : <paramref name="Kind"/> vaut <c>sea</c>, <c>pool</c> ou <c>fountain</c>.</summary>
public readonly record struct WaterMaterial(string Material, string Kind);

/// <summary>
/// Rôles par nom des clés de <c>materials_look.json</c> : les expressions sont appliquées ici, une fois, aux noms de matériaux et de nœuds du GLB
/// de la spéciale (mêmes expressions et mêmes options que le client Godot avant ce plan). Les clients ne reçoivent que des listes de noms.
/// Clé absente, vide ou expression invalide : liste vide (aucun effet).
/// </summary>
public sealed record StageRoles
{
    public static StageRoles Empty { get; } = new();

    public IReadOnlyList<string> Opaque { get; init; } = [];
    public IReadOnlyList<string> Road { get; init; } = [];
    public IReadOnlyList<string> FullDetail { get; init; } = [];
    public IReadOnlyList<string> SoilLook { get; init; } = [];
    public IReadOnlyList<string> Matte { get; init; } = [];
    public IReadOnlyList<WaterMaterial> Water { get; init; } = [];
    public IReadOnlyList<string> Walls { get; init; } = [];
    public IReadOnlyList<string> Posters { get; init; } = [];
    public IReadOnlyList<string> Streaks { get; init; } = [];
    public IReadOnlyList<string> UnderpassCasters { get; init; } = [];
    public IReadOnlyList<string> HiddenNodes { get; init; } = [];
    public IReadOnlyList<string> FlagNodes { get; init; } = [];

    private static readonly HashSet<string> WaterKinds = ["sea", "pool", "fountain"];

    internal static StageRoles Read(IContentStore store, string stageId, GlbInfo glb)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || look.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = look.RootElement;
        string[] materials = [.. glb.MaterialNames().Distinct()];
        string[] nodes = [.. glb.MeshNodeNames()];
        return new StageRoles
        {
            Opaque = Select(Text(root, "opaque"), materials),
            Road = Select(Text(root, "road"), materials),
            FullDetail = Select(Text(root, "fullDetail"), materials),
            SoilLook = Select(Text(root, "soil", "match"), materials),
            Matte = Select(Text(root, "grass", "matte"), materials),
            Water = ReadWater(root, materials),
            Walls = Select(Text(root, "walls", "match"), materials),
            Posters = Select(Text(root, "walls", "posters"), materials),
            Streaks = Select(Text(root, "streaks", "match"), materials),
            UnderpassCasters = Select(Text(root, "underpassCasters"), materials),
            HiddenNodes = Select(Text(root, "hiddenNodes"), nodes),
            FlagNodes = Select(Text(root, "flagNodes"), nodes),
        };
    }

    /// <summary>Chaîne non vide à <paramref name="path"/> (objets imbriqués), sinon null.</summary>
    private static string? Text(JsonElement root, params string[] path)
    {
        JsonElement e = root;
        foreach (string key in path)
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out e)) return null;
        return e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } text ? text : null;
    }

    private static string[] Select(string? pattern, string[] names)
    {
        if (pattern is null) return [];
        try
        {
            Regex match = new(pattern, RegexOptions.CultureInvariant);
            return [.. names.Where(n => match.IsMatch(n))];
        }
        catch (ArgumentException)
        {
            return [];
        }
    }

    /// <summary>Entrées <c>{match, kind}</c> : un nom reçoit le genre de la première entrée qui le retient ; une entrée illisible annule toute la clé.</summary>
    private static WaterMaterial[] ReadWater(JsonElement root, string[] materials)
    {
        if (!root.TryGetProperty("water", out JsonElement entries) || entries.ValueKind != JsonValueKind.Array) return [];
        try
        {
            List<(Regex Match, string Kind)> rules = [];
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                string kind = entry.GetProperty("kind").GetString() ?? "";
                if (!WaterKinds.Contains(kind)) return [];
                rules.Add((new Regex(entry.GetProperty("match").GetString()!, RegexOptions.CultureInvariant), kind));
            }
            List<WaterMaterial> result = [];
            foreach (string name in materials)
                foreach ((Regex match, string kind) in rules)
                    if (match.IsMatch(name))
                    {
                        result.Add(new WaterMaterial(name, kind));
                        break;
                    }
            return [.. result];
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return [];
        }
    }
}
