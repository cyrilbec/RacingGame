using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Matériau d'eau d'une spéciale : <paramref name="Kind"/> vaut <c>sea</c>, <c>pool</c> ou <c>fountain</c>.</summary>
public readonly record struct WaterMaterial(string Material, string Kind);

/// <summary>
/// Rôles par nom de la spéciale, en listes de noms du GLB. <c>road</c>, <c>soil.match</c> et <c>hiddenNodes</c> viennent de
/// <c>materials_look.json</c> ; les autres sont dérivés du vocabulaire générique (<see cref="StageVocabulary"/>).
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

    internal static StageRoles Read(IContentStore store, string stageId, GlbInfo glb, StageVocabulary vocabulary)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || look.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = look.RootElement;
        string[] materials = [.. glb.MaterialNames().Distinct()];
        string[] nodes = [.. glb.MeshNodeNames()];

        // Noms du GLB, dans son ordre, retenus par au moins une entrée.
        static string[] Among(string[] names, IEnumerable<IReadOnlyList<string>> matches)
        {
            HashSet<string> kept = [.. matches.SelectMany(m => m)];
            return [.. names.Where(kept.Contains)];
        }
        string[] Where(Func<LookMaterial, bool> test) => Among(materials, vocabulary.Materials.Where(test).Select(m => m.Match));
        string[] Layer(string kind) => Among(materials, vocabulary.Layers.Where(l => l.Kind == kind).Select(l => l.Match));
        string[] Behavior(string[] names, string kind) => Among(names, vocabulary.Nodes.Where(n => n.Kind == kind).Select(n => n.Nodes));

        List<WaterMaterial> water = [];
        foreach (string name in materials)
            if (vocabulary.Water.FirstOrDefault(w => w.Match.Contains(name)) is { } entry)
                water.Add(new WaterMaterial(name, entry.Kind.ToLowerInvariant()));

        return new StageRoles
        {
            Opaque = Where(m => m.AlphaMode == "Opaque"),
            Road = Select(Text(root, "road"), materials),
            FullDetail = Behavior(materials, "KeepFullDetail"),
            SoilLook = Select(Text(root, "soil", "match"), materials),
            Matte = Where(m => m.RoughnessFactor == 1f && m.SpecularFactor == 0f),
            Water = water,
            Walls = Layer("WallBlocks"),
            Posters = Where(m => m.Anisotropic == true),
            Streaks = Layer("Streaks"),
            UnderpassCasters = Where(m => m.Shadows == "TwoSided"),
            HiddenNodes = Select(Text(root, "hiddenNodes"), nodes),
            FlagNodes = Behavior(nodes, "WindSway"),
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
}
