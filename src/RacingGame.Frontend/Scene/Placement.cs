using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Un arbre posé (Godot <c>VegetationField</c>), position ISO en mètres. <c>YawRad</c> : rotation autour de l'axe vertical, comme <c>yawDeg</c> du fichier.</summary>
public readonly record struct PlantInstance(string Species, int Variant, Vector3 PositionMeters, float YawRad, float Scale);

public static class VegetationLayout
{
    private const string Library = "vegetation";
    private const float MinScale = 0.5f, MaxScale = 1.5f, MinHardScale = 0.3f;

    /// <summary>
    /// Arbres de <c>vegetation.json</c> dont le modèle (<c>vegetation/&lt;essence&gt;/&lt;essence&gt;_v&lt;variante&gt;.glb</c>, niveaux LOD0 à LOD2,
    /// extras <c>heightM</c>, <c>crownRadiusM</c>, <c>impostorSizeM</c>) existe. Échelle : <c>VegetationField.Build</c>, plancher compris.
    /// </summary>
    public static PlantInstance[] Read(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "vegetation.json");
        if (document is null || !document.RootElement.TryGetProperty("trees", out JsonElement trees)) return [];
        Dictionary<(string, int), (float Height, float Crown)?> models = [];
        List<PlantInstance> plants = [];
        foreach (JsonElement tree in trees.EnumerateArray())
        {
            string species = tree.GetProperty("species").GetString() ?? "";
            int variant = tree.GetProperty("variant").GetInt32();
            if (!models.TryGetValue((species, variant), out (float Height, float Crown)? model))
                models[(species, variant)] = model = LoadModel(store, species, variant);
            if (model is null) continue;
            float height = tree.GetProperty("heightM").GetSingle(), rMax = tree.GetProperty("rMaxM").GetSingle();
            float scale = Math.Clamp(MathF.Min(height / model.Value.Height, rMax / model.Value.Crown), MinScale, MaxScale);
            if (model.Value.Crown * scale > rMax) scale = rMax / model.Value.Crown >= MinHardScale ? rMax / model.Value.Crown : 0f;
            Vector3 foot = SceneJson.ToIso(new Vector3(tree.GetProperty("x").GetSingle(), tree.GetProperty("y").GetSingle(), tree.GetProperty("z").GetSingle()));
            plants.Add(new PlantInstance(species, variant, foot, tree.GetProperty("yawDeg").GetSingle() * (MathF.PI / 180f), scale));
        }
        return plants.ToArray();
    }

    /// <summary>Clé <c>replacesMaterials</c> de <c>vegetation.json</c> : noms des matériaux de carte retirés du décor (vide si le fichier ou la clé manque).</summary>
    public static string[] ReadReplacedMaterials(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "vegetation.json");
        if (document is null || !document.RootElement.TryGetProperty("replacesMaterials", out JsonElement names)) return [];
        return [.. names.EnumerateArray().Select(e => e.GetString() ?? "")];
    }

    /// <summary>Registre commun <c>vegetation/species.json</c> : texture de feuillage de chaque essence (<c>leaves.png</c> par défaut) ; vide si le registre manque.</summary>
    public static IReadOnlyDictionary<string, string> ReadSpeciesFoliage(IContentStore store)
    {
        const string path = Library + "/species.json";
        if (!store.FileExists(path)) return new Dictionary<string, string>();
        try
        {
            using Stream stream = store.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            Dictionary<string, string> result = [];
            if (document.RootElement.TryGetProperty("species", out JsonElement species))
                foreach (JsonElement s in species.EnumerateArray())
                    if (s.TryGetProperty("id", out JsonElement id) && id.GetString() is { } name)
                        result[name] = s.TryGetProperty("foliage", out JsonElement f) && f.GetString() is { } file ? file : "leaves.png";
            return result;
        }
        catch (JsonException) { return new Dictionary<string, string>(); }
    }

    private static (float, float)? LoadModel(IContentStore store, string species, int variant)
    {
        GlbInfo? glb = GlbInfo.Read(store, $"{Library}/{species}/{species}_v{variant}.glb");
        if (glb is null) return null;
        float height = glb.Extra("LOD0", "heightM"), crown = glb.Extra("LOD0", "crownRadiusM");
        if (height <= 0f || crown <= 0f || glb.Extra("LOD0", "impostorSizeM") <= 0f) return null;
        return glb.HasMesh("LOD0") && glb.HasMesh("LOD1") && glb.HasMesh("LOD2") ? (height, crown) : null;
    }
}

/// <summary>
/// Un objet de bord de piste (Godot <c>TracksideField</c>), position ISO en mètres. <c>Scale</c> : échelle horizontale (première composante) ;
/// <c>ScaleXyz</c> : les trois composantes du fichier (axes du modèle). <c>Cell</c> : cellule de 25 m, (X Godot &lt;&lt; 16) | (Z Godot &amp; 0xFFFF).
/// </summary>
public readonly record struct TracksideInstance(string Asset, Vector3 PositionMeters, float YawRad, float Scale, int Cell)
{
    public Vector3 ScaleXyz { get; init; }

    /// <summary>Teinte RGB multipliée à l'albédo.</summary>
    public Vector3 Tint { get; init; }
}

public static class TracksideLayout
{
    private const string Library = "trackside";
    public const float CellMeters = 25f;

    /// <summary>Fin du LOD0 par défaut (m).</summary>
    public static float NearLodMeters => 30f;

    /// <summary>Fin du LOD1 par défaut (m).</summary>
    public static float FarLodMeters => 90f;

    /// <summary>Instances de <c>trackside.json</c>, <c>dressing.json</c> et <c>horizon.json</c> dont le modèle existe.</summary>
    public static TracksideInstance[] Read(IContentStore store, string stageId)
    {
        Dictionary<string, bool> models = [];
        List<TracksideInstance> result = [];
        foreach (string name in new[] { "trackside.json", "dressing.json", "horizon.json" })
        {
            using JsonDocument? document = SceneJson.Open(store, stageId, name);
            if (document is null || !document.RootElement.TryGetProperty("instances", out JsonElement items)) continue;
            foreach (JsonElement item in items.EnumerateArray())
            {
                string asset = item.GetProperty("asset").GetString() ?? "";
                if (!models.TryGetValue(asset, out bool exists)) models[asset] = exists = ModelExists(store, asset);
                if (!exists) continue;
                Vector3 at = new(item.GetProperty("x").GetSingle(), item.GetProperty("y").GetSingle(), item.GetProperty("z").GetSingle());
                JsonElement s = item.GetProperty("scale"), t = item.GetProperty("tint");
                int cell = ((int)MathF.Floor(at.X / CellMeters) << 16) | ((int)MathF.Floor(at.Z / CellMeters) & 0xFFFF);
                result.Add(new TracksideInstance(asset, SceneJson.ToIso(at), item.GetProperty("yawDeg").GetSingle() * (MathF.PI / 180f), s[0].GetSingle(), cell)
                {
                    ScaleXyz = new Vector3(s[0].GetSingle(), s[1].GetSingle(), s[2].GetSingle()),
                    Tint = new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()),
                });
            }
        }
        return result.ToArray();
    }

    private static bool ModelExists(IContentStore store, string asset) =>
        GlbInfo.Read(store, $"{Library}/{asset}/{asset}.glb") is { } glb && glb.HasMesh("LOD0") && glb.HasMesh("LOD1") && glb.HasMesh("LOD2");
}
