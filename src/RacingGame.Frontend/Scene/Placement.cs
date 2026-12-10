using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Un arbre posé (Godot <c>VegetationField</c>), position ISO en mètres. <c>YawRad</c> : rotation autour de l'axe vertical, comme <c>yawDeg</c> du fichier.</summary>
public readonly record struct PlantInstance(string Species, int Variant, Vector3 PositionMeters, float YawRad, float Scale);

/// <summary>Clés de <c>species.json</c> hors texture de feuillage.</summary>
public readonly record struct SpeciesLook(string? Normal, bool FixedCardNormals, float? AlphaMipScale, string? BloomTexture = null, float[]? BloomColor = null);

/// <summary>Modèle d'un objet de bord de piste : fichier relatif au contenu (clé <c>file</c> de <c>trackside/assets.json</c>) et distances de changement de niveau (<c>lodMeters</c> : fin du LOD0, fin du LOD1).</summary>
public readonly record struct TracksideModel(string File, float? Lod0EndMeters, float? Lod1EndMeters, string? Behavior = null);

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

    /// <summary>Autres clés de <c>vegetation/species.json</c> par essence (carte de normales du feuillage, normales fixes, gain d'alpha par mipmap) ; vide si le registre manque.</summary>
    public static IReadOnlyDictionary<string, SpeciesLook> ReadSpeciesLooks(IContentStore store)
    {
        const string path = Library + "/species.json";
        if (!store.FileExists(path)) return new Dictionary<string, SpeciesLook>();
        try
        {
            using Stream stream = store.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            Dictionary<string, SpeciesLook> result = [];
            Dictionary<string, (string? Texture, float[]? Color)> bloom = ReadBloom(store);
            if (document.RootElement.TryGetProperty("species", out JsonElement species))
                foreach (JsonElement s in species.EnumerateArray())
                    if (s.TryGetProperty("id", out JsonElement id) && id.GetString() is { } name)
                        result[name] = new SpeciesLook(
                            s.TryGetProperty("foliageNormal", out JsonElement n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null,
                            s.TryGetProperty("fixedCardNormals", out JsonElement fix) && fix.ValueKind == JsonValueKind.True,
                            s.TryGetProperty("alphaMipScale", out JsonElement gain) && gain.ValueKind == JsonValueKind.Number ? gain.GetSingle() : null,
                            bloom.TryGetValue(name, out var flower) ? flower.Texture : null,
                            bloom.TryGetValue(name, out flower) ? flower.Color : null);
            return result;
        }
        catch (JsonException) { return new Dictionary<string, SpeciesLook>(); }
    }

    /// <summary>Floraison par essence de <c>vegetation/phenology.json</c> (plan 92) : texture de feuillage fleuri (<c>bloomTexture</c>, relative à <c>vegetation/</c>) et <c>bloomColor</c> ; absent ou illisible : vide.</summary>
    private static Dictionary<string, (string? Texture, float[]? Color)> ReadBloom(IContentStore store)
    {
        Dictionary<string, (string? Texture, float[]? Color)> result = [];
        const string path = Library + "/phenology.json";
        if (!store.FileExists(path)) return result;
        try
        {
            using Stream stream = store.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            if (!document.RootElement.TryGetProperty("species", out JsonElement species) || species.ValueKind != JsonValueKind.Object) return result;
            foreach (JsonProperty s in species.EnumerateObject())
            {
                string? texture = s.Value.TryGetProperty("bloomTexture", out JsonElement t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                float[]? color = s.Value.TryGetProperty("bloomColor", out JsonElement c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() == 3
                    ? [.. c.EnumerateArray().Select(v => v.GetSingle())] : null;
                if (texture is not null || color is not null) result[s.Name] = (texture, color);
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { result.Clear(); }
        return result;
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
    public string SourceFile { get; init; } = "";
    public int SourceIndex { get; init; }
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
        foreach (string name in new[] { "trackside.json", "dressing.json", "horizon.json", "wallfoot.json" })
        {
            using JsonDocument? document = SceneJson.Open(store, stageId, name);
            if (document is null || !document.RootElement.TryGetProperty("instances", out JsonElement items)) continue;
            int sourceIndex = 0;
            foreach (JsonElement item in items.EnumerateArray())
            {
                int currentSourceIndex = sourceIndex++;
                string asset = item.GetProperty("asset").GetString() ?? "";
                if (!models.TryGetValue(asset, out bool exists)) models[asset] = exists = ModelExists(store, asset);
                if (!exists) continue;
                Vector3 at = new(item.GetProperty("x").GetSingle(), item.GetProperty("y").GetSingle(), item.GetProperty("z").GetSingle());
                JsonElement s = item.GetProperty("scale"), t = item.GetProperty("tint");
                int cell = ((int)MathF.Floor(at.X / CellMeters) << 16) | ((int)MathF.Floor(at.Z / CellMeters) & 0xFFFF);
                result.Add(new TracksideInstance(asset, SceneJson.ToIso(at), item.GetProperty("yawDeg").GetSingle() * (MathF.PI / 180f), s[0].GetSingle(), cell)
                {
                    SourceFile = name,
                    SourceIndex = currentSourceIndex,
                    ScaleXyz = new Vector3(s[0].GetSingle(), s[1].GetSingle(), s[2].GetSingle()),
                    Tint = new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()),
                });
            }
        }
        return result.ToArray();
    }

    /// <summary>Modèle de chaque objet de <paramref name="assets"/> d'après <c>trackside/assets.json</c> (fichier, distances de niveau) ; sans entrée : <c>&lt;objet&gt;/&lt;objet&gt;.glb</c>, distances par défaut.</summary>
    public static IReadOnlyDictionary<string, TracksideModel> ReadModels(IContentStore store, IEnumerable<string> assets)
    {
        Dictionary<string, TracksideModel> listed = [];
        const string path = Library + "/assets.json";
        if (store.FileExists(path))
            try
            {
                using Stream stream = store.OpenRead(path);
                using JsonDocument document = JsonDocument.Parse(stream);
                if (document.RootElement.TryGetProperty("assets", out JsonElement items))
                    foreach (JsonElement item in items.EnumerateArray())
                    {
                        if (!item.TryGetProperty("id", out JsonElement id) || id.GetString() is not { } name) continue;
                        string file = item.TryGetProperty("file", out JsonElement f) && f.GetString() is { } declared ? declared : $"{name}/{name}.glb";
                        bool lod = item.TryGetProperty("lodMeters", out JsonElement l) && l.ValueKind == JsonValueKind.Array && l.GetArrayLength() == 2;
                        string? behavior = item.TryGetProperty("behavior", out JsonElement b) ? b.GetString() : null;
                        listed[name] = new TracksideModel($"{Library}/{file}", lod ? item.GetProperty("lodMeters")[0].GetSingle() : null, lod ? item.GetProperty("lodMeters")[1].GetSingle() : null, behavior);
                    }
            }
            catch (JsonException) { listed.Clear(); }
        return assets.Distinct(StringComparer.Ordinal).ToDictionary(a => a, a => listed.TryGetValue(a, out TracksideModel m) ? m : new TracksideModel($"{Library}/{a}/{a}.glb", null, null));
    }

    private static bool ModelExists(IContentStore store, string asset) =>
        GlbInfo.Read(store, $"{Library}/{asset}/{asset}.glb") is { } glb && glb.HasMesh("LOD0") && glb.HasMesh("LOD1") && glb.HasMesh("LOD2");
}
