using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Herbe (<c>ground</c>) : style (2 = nouvelle herbe), teinte (0 à 0,5), luminance maximale, rétroéclairage. Absents : 0.</summary>
public readonly record struct GrassLook(int Style, float Tint, float MaxLuma, float Backlight);

/// <summary>Réglage de la terre d'un matériau (<c>soil.overrides</c>) : champ absent null, bornes de Godot appliquées.</summary>
public readonly record struct SoilOverride(string Material, float? Tile, float? Relief, float? Pebble, float? TintScale);

/// <summary>Réglages des murs (<c>walls</c>) : défauts 0, 3, 1,05 et 1.</summary>
public readonly record struct WallValues(float AlbedoMax, float JointSpacing, float Top, float Wear);

/// <summary>Valeurs nommées d'un matériau (<c>roadLook</c>, <c>multilayer</c>) : chaque valeur est un tableau (scalaire = 1 élément, booléen = 0 ou 1).</summary>
public sealed record MaterialTuning(string Material, IReadOnlyDictionary<string, float[]> Values);

/// <summary>Dalles de béton (<c>slabs</c>) : teinte et nombre de dalles (u, v) par matériau multicouche.</summary>
public sealed record SlabValues(float Tint, IReadOnlyDictionary<string, float[]> Cells);

/// <summary>Jet de fontaine : position et inclinaison horizontale en ISO 8855 (mètres).</summary>
public readonly record struct FountainJet(Vector3 At, float Height, Vector3 Lean);

/// <summary>Luminaire d'ouvrage : position ISO (mètres), couleur RGB, portée, énergie (1 par défaut).</summary>
public readonly record struct StageLight(Vector3 Position, Vector3 Color, float Range, float Energy, bool CastsShadows = false);

/// <summary>Réglages des arbres du préréglage Haut : fin des niveaux LOD0, LOD1 et LOD2 (m) et dernier niveau qui projette une ombre (0 à 2) ; nuls : réglages du préréglage.</summary>
public sealed record VegetationHighValues(float[]? LodMeters, int? ShadowLod);

/// <summary>
/// Valeurs de contenu de la spéciale, dérivées du vocabulaire générique (<see cref="StageVocabulary"/>) sauf <c>multilayer</c> et
/// <c>vegetation.haut</c>, lus dans <c>materials_look.json</c>. Valeur absente : null, 0 ou liste vide.
/// </summary>
public sealed record StageValues
{
    public static StageValues Empty { get; } = new();

    public GrassLook Grass { get; init; }
    public IReadOnlyList<SoilOverride> SoilOverrides { get; init; } = [];
    public WallValues? Walls { get; init; }
    public float? StreakStrength { get; init; }
    public string? FamiliesMinQuality { get; init; }
    public IReadOnlyList<MaterialTuning> RoadLook { get; init; } = [];
    public IReadOnlyList<MaterialTuning> Multilayer { get; init; } = [];
    public SlabValues? Slabs { get; init; }
    public IReadOnlyList<FountainJet> FountainJets { get; init; } = [];
    public IReadOnlyList<StageLight> Lights { get; init; } = [];
    public float? VegetationAlphaFloor { get; init; }
    /// <summary>Clé <c>vegetation.haut</c> (préréglage Haut seul) : niveaux de détail et ombres des arbres ; absente : réglages du préréglage.</summary>
    public VegetationHighValues? VegetationHigh { get; init; }

    internal static StageValues Read(IContentStore store, string stageId, StageVocabulary vocabulary)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || look.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = look.RootElement;
        LookLayer[] Layers(string kind) => [.. vocabulary.Layers.Where(l => l.Kind == kind)];
        static MaterialTuning Tone(string material, LookLayer layer)
        {
            Dictionary<string, float[]> values = [];
            if (layer.Albedo is { } albedo) values["albedo"] = [albedo];
            if (layer.Roughness is { } roughness) values["roughness"] = [roughness];
            return new MaterialTuning(material, values);
        }
        LookLayer? wall = Layers("WallBlocks").FirstOrDefault();
        LookLayer[] slabs = Layers("SlabTint");
        Dictionary<string, float[]> cells = [];
        foreach (LookLayer slab in slabs)
            foreach (string material in slab.Match) cells[material] = [slab.Cells!.Value.X, slab.Cells!.Value.Y];
        return new StageValues
        {
            Grass = vocabulary.Ground ?? default,
            SoilOverrides = [.. Layers("SoilDetail").SelectMany(l => l.Match.Select(m => new SoilOverride(m, l.Tile, l.Relief, l.Pebble, l.TintScale)))],
            Walls = wall is null ? null : new WallValues(wall.AlbedoMax!.Value, wall.JointSpacing!.Value, wall.Top!.Value, wall.Wear!.Value),
            StreakStrength = Layers("Streaks").FirstOrDefault()?.Strength,
            // Préréglage des familles : porté par les calques issus des familles (coulures, murs) ; absent : Ultra seul.
            FamiliesMinQuality = vocabulary.Layers.Any(l => l.Kind is "Streaks" or "WallBlocks" && l.MinQuality != "Ultra") ? "Haut" : null,
            RoadLook = [.. Layers("RoadTone").SelectMany(l => l.Match.Select(m => Tone(m, l)))],
            Multilayer = Safe(() => ReadTunings(root, "multilayer", MultilayerValue), []),
            Slabs = slabs.Length == 0 ? null : new SlabValues(slabs[0].Tint!.Value, cells),
            FountainJets = vocabulary.Emitters,
            Lights = vocabulary.Lights,
            VegetationAlphaFloor = vocabulary.AlphaCutoffFloor,
            VegetationHigh = Safe(() => ReadVegetationHigh(root), null),
        };
    }

    private static T Safe<T>(Func<T> read, T fallback)
    {
        try { return read(); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return fallback;
        }
    }

    private static VegetationHighValues? ReadVegetationHigh(JsonElement root)
    {
        if (!root.TryGetProperty("vegetation", out JsonElement v) || !v.TryGetProperty("haut", out JsonElement tuning)) return null;
        float[]? meters = tuning.TryGetProperty("lodMeters", out JsonElement m) ? [m[0].GetSingle(), m[1].GetSingle(), m[2].GetSingle()] : null;
        int? shadow = tuning.TryGetProperty("shadowLod", out JsonElement s) ? Math.Clamp(s.GetInt32(), 0, 2) : null;
        return meters is null && shadow is null ? null : new VegetationHighValues(meters, shadow);
    }

    private static float[]? MultilayerValue(string key, JsonElement value) => key switch
    {
        "replaceBase" => [value.ValueKind is JsonValueKind.True or JsonValueKind.False ? (value.GetBoolean() ? 1f : 0f) : 1f],
        "layerTile" => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 4 ? [.. value.EnumerateArray().Select(v => v.GetSingle())] : [1f, 1f, 1f, 1f],
        "detailStrength" => [value.TryGetSingle(out float n) ? n : 0.8f],
        "roughness" => [value.TryGetSingle(out float r) ? r : 0.9f],
        _ => null,
    };

    private static MaterialTuning[] ReadTunings(JsonElement root, string key, Func<string, JsonElement, float[]?> convert)
    {
        if (!root.TryGetProperty(key, out JsonElement entries) || entries.ValueKind != JsonValueKind.Object) return [];
        List<MaterialTuning> result = [];
        foreach (JsonProperty material in entries.EnumerateObject())
        {
            Dictionary<string, float[]> values = [];
            foreach (JsonProperty p in material.Value.EnumerateObject())
                if (convert(p.Name, p.Value) is { } numbers) values[p.Name] = numbers;
            result.Add(new MaterialTuning(material.Name, values));
        }
        return [.. result];
    }
}
