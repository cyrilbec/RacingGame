using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Classement par nom des matériaux du GLB d'une spéciale en sol (sable, gravier), herbe et feuillage : mêmes expressions que Godot
/// (<c>StageMaterials.SoilName</c>, <c>GrassName</c>, <c>PanelName</c>, <c>grass.names</c> de <c>materials_look.json</c>, <c>FoliageName</c>,
/// <c>FoliageExcluded</c>). Herbe : nom, ou, pour un multicouche, nom du fichier de sa première couche active (<c>materials.json</c>).
/// Le feuillage ne retient que le nom : transparence et texture restent lues dans le GLB par le client.
/// </summary>
public sealed record MaterialClasses(IReadOnlyList<string> Soil, IReadOnlyList<string> Grass, IReadOnlyList<string> Foliage)
{
    public static MaterialClasses Empty { get; } = new([], [], []);

    private static readonly Regex SoilName = new("sand|sabbia|gravel|ghiaia|kies", RegexOptions.IgnoreCase);
    private static readonly Regex GrassName = new("grass|(?<![a-z])erba", RegexOptions.IgnoreCase);
    private static readonly Regex PanelName = new("board|banner|sponsor", RegexOptions.IgnoreCase);
    private static readonly Regex FoliageName = new("tree|leaf|leaves|foliage|bush|hedge|arbre|pine|palm|oak|veg", RegexOptions.IgnoreCase);
    private static readonly Regex FoliageExcluded = new("fence|wire|grill|mesh|barrier", RegexOptions.IgnoreCase);

    internal static MaterialClasses Read(IContentStore store, string stageId, IEnumerable<string> materialNames)
    {
        Regex? grassNames = ReadGrassNames(store, stageId);
        Dictionary<string, string> firstLayer = ReadFirstLayers(store, stageId);
        List<string> soil = [], grass = [], foliage = [];
        foreach (string name in materialNames.Distinct())
        {
            if (SoilName.IsMatch(name)) soil.Add(name);
            if (!PanelName.IsMatch(name) && (GrassName.IsMatch(name) || grassNames?.IsMatch(name) == true
                || firstLayer.TryGetValue(name, out string? layer) && GrassName.IsMatch(layer))) grass.Add(name);
            if (FoliageName.IsMatch(name) && !FoliageExcluded.IsMatch(name)) foliage.Add(name);
        }
        return new MaterialClasses(soil, grass, foliage);
    }

    private static Regex? ReadGrassNames(IContentStore store, string stageId)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || !look.RootElement.TryGetProperty("grass", out JsonElement grass) || grass.ValueKind != JsonValueKind.Object
            || !grass.TryGetProperty("names", out JsonElement n) || n.ValueKind != JsonValueKind.String || n.GetString() is not { Length: > 0 } pattern) return null;
        try { return new Regex(pattern); }
        catch (ArgumentException) { return null; }
    }

    /// <summary>Multicouches de <c>materials.json</c> : nom du fichier de la première couche active.</summary>
    private static Dictionary<string, string> ReadFirstLayers(IContentStore store, string stageId)
    {
        Dictionary<string, string> result = [];
        using JsonDocument? document = SceneJson.Open(store, stageId, "materials.json");
        if (document is null || !document.RootElement.TryGetProperty("materials", out JsonElement materials) || materials.ValueKind != JsonValueKind.Object) return result;
        foreach (JsonProperty material in materials.EnumerateObject())
        {
            JsonElement entry = material.Value;
            if (!entry.TryGetProperty("shader", out JsonElement shader) || shader.GetString() != "multilayer" || !entry.TryGetProperty("layers", out JsonElement layers)) continue;
            JsonElement[] files = [.. layers.EnumerateArray()];
            double[] enabled = entry.TryGetProperty("layerEnabled", out JsonElement e) ? [.. e.EnumerateArray().Select(v => v.GetDouble())] : [1, 1, 1, 1];
            for (int i = 0; i < enabled.Length && i < files.Length; i++)
                if (enabled[i] > 0.5)
                {
                    result[material.Name] = Path.GetFileName((files[i].GetString() ?? "").Replace('\\', '/'));
                    break;
                }
        }
        return result;
    }
}
