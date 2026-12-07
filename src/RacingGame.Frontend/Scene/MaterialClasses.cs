using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Entrée multicouche de <c>materials.json</c> : <paramref name="EntryJson"/> est l'objet JSON du fichier, tel quel.</summary>
public readonly record struct MultilayerMaterial(string Name, string EntryJson);

/// <summary>Matériau de route de <c>road_materials.json</c> : <paramref name="Kind"/> vaut <c>road</c> ou <c>kerb</c> (ou une autre espèce du fichier).</summary>
public readonly record struct RoadMaterial(string Name, string Kind);

/// <summary>
/// Classement par nom des matériaux du GLB d'une spéciale en sol (sable, gravier), herbe et feuillage : seule source des règles, lue par les clients
/// (expressions de nom, panneaux exclus, <c>ground.names</c> de <c>materials_look.json</c>). Herbe : nom, ou, pour un multicouche, nom du fichier de sa
/// première couche active (<c>materials.json</c>).
/// Le feuillage ne retient que le nom : transparence et texture restent lues dans le GLB par le client.
/// </summary>
public sealed record MaterialClasses(IReadOnlyList<string> Soil, IReadOnlyList<string> Grass, IReadOnlyList<string> Foliage)
{
    public static MaterialClasses Empty { get; } = new([], [], []);

    /// <summary>Entrées multicouches de <c>materials.json</c> (nom, entrée JSON brute) : les clients n'ouvrent plus ce fichier.</summary>
    public IReadOnlyList<MultilayerMaterial> Multilayer { get; init; } = [];

    /// <summary>Matériaux de route et de vibreur de <c>road_materials.json</c> (nom, espèce <c>road</c> ou <c>kerb</c>).</summary>
    public IReadOnlyList<RoadMaterial> Road { get; init; } = [];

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
        return new MaterialClasses(soil, grass, foliage) { Multilayer = ReadMultilayer(store, stageId), Road = ReadRoad(store, stageId) };
    }

    private static MultilayerMaterial[] ReadMultilayer(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "materials.json");
        if (document is null || !document.RootElement.TryGetProperty("materials", out JsonElement materials) || materials.ValueKind != JsonValueKind.Object) return [];
        return [.. materials.EnumerateObject()
            .Where(m => m.Value.ValueKind == JsonValueKind.Object && m.Value.TryGetProperty("shader", out JsonElement shader) && shader.GetString() == "multilayer")
            .Select(m => new MultilayerMaterial(m.Name, m.Value.GetRawText()))];
    }

    private static RoadMaterial[] ReadRoad(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "road_materials.json");
        if (document is null || !document.RootElement.TryGetProperty("materials", out JsonElement materials) || materials.ValueKind != JsonValueKind.Array) return [];
        List<RoadMaterial> result = [];
        foreach (JsonElement entry in materials.EnumerateArray())
            if (entry.TryGetProperty("name", out JsonElement name) && entry.TryGetProperty("kind", out JsonElement kind) && name.GetString() is { } n && kind.GetString() is { } k)
                result.Add(new RoadMaterial(n, k));
        return [.. result];
    }

    private static Regex? ReadGrassNames(IContentStore store, string stageId)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || !look.RootElement.TryGetProperty("ground", out JsonElement grass) || grass.ValueKind != JsonValueKind.Object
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
