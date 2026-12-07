using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Rôles hors vocabulaire de <c>materials_look.json</c> (listes de noms du GLB) : <c>road</c>, <c>soil.match</c> et <c>hiddenNodes</c>.
/// Les autres rôles sont dans le vocabulaire générique (<see cref="StageVocabulary"/>).
/// </summary>
public sealed record StageRoles
{
    public static StageRoles Empty { get; } = new();

    public IReadOnlyList<string> Road { get; init; } = [];
    public IReadOnlyList<string> SoilLook { get; init; } = [];
    public IReadOnlyList<string> HiddenNodes { get; init; } = [];

    internal static StageRoles Read(IContentStore store, string stageId, GlbInfo glb)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || look.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = look.RootElement;
        string[] materials = [.. glb.MaterialNames().Distinct()];
        string[] nodes = [.. glb.MeshNodeNames()];
        return new StageRoles
        {
            Road = Select(Text(root, "road"), materials),
            SoilLook = Select(Text(root, "soil", "match"), materials),
            HiddenNodes = Select(Text(root, "hiddenNodes"), nodes),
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
