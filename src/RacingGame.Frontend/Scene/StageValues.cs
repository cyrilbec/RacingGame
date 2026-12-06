using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Clé <c>grass</c> de <c>materials_look.json</c> : style (2 = nouvelle herbe), teinte (0 à 0,5), luminance maximale, rétroéclairage. Absents : 0.</summary>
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
public readonly record struct StageLight(Vector3 Position, Vector3 Color, float Range, float Energy);

/// <summary>
/// Valeurs de contenu de <c>materials_look.json</c> utiles aux deux moteurs, avec les bornes et défauts du client Godot d'avant ce plan.
/// Clé absente ou illisible : valeur par défaut (null, 0 ou liste vide).
/// </summary>
/// <summary>Réglages des arbres du préréglage Haut : fin des niveaux LOD0, LOD1 et LOD2 (m) et dernier niveau qui projette une ombre (0 à 2) ; nuls : réglages du préréglage.</summary>
public sealed record VegetationHighValues(float[]? LodMeters, int? ShadowLod);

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

    internal static StageValues Read(IContentStore store, string stageId)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || look.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = look.RootElement;
        return new StageValues
        {
            Grass = Safe(() => ReadGrass(root), default),
            SoilOverrides = Safe(() => ReadSoilOverrides(root), []),
            Walls = Safe(() => ReadWalls(root), null),
            StreakStrength = Safe(() => ReadStreakStrength(root), null),
            FamiliesMinQuality = root.TryGetProperty("familiesMinQuality", out JsonElement q) && q.ValueKind == JsonValueKind.String ? q.GetString() : null,
            RoadLook = Safe(() => ReadTunings(root, "roadLook", RoadLookValue), []),
            Multilayer = Safe(() => ReadTunings(root, "multilayer", MultilayerValue), []),
            Slabs = Safe(() => ReadSlabs(root), null),
            FountainJets = Safe(() => ReadFountainJets(root), []),
            Lights = Safe(() => ReadLights(root), []),
            VegetationAlphaFloor = Safe(() => ReadAlphaFloor(root), null),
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

    private static float Number(JsonElement e, string name, float fallback) =>
        e.TryGetProperty(name, out JsonElement v) && v.TryGetSingle(out float n) ? n : fallback;

    private static GrassLook ReadGrass(JsonElement root)
    {
        if (!root.TryGetProperty("grass", out JsonElement grass) || grass.ValueKind != JsonValueKind.Object) return default;
        float Plain(string key) => grass.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : 0f;
        float tint = Safe(() => grass.TryGetProperty("tint", out JsonElement t) ? Math.Clamp(t.GetSingle(), 0f, 0.5f) : 0f, 0f);
        int style = Safe(() => grass.TryGetProperty("style", out JsonElement s) ? s.GetInt32() : 0, 0);
        return new GrassLook(style, tint, Plain("maxLuma"), Plain("backlight"));
    }

    private static SoilOverride[] ReadSoilOverrides(JsonElement root)
    {
        if (!root.TryGetProperty("soil", out JsonElement soil) || soil.ValueKind != JsonValueKind.Object
            || !soil.TryGetProperty("overrides", out JsonElement overrides) || overrides.ValueKind != JsonValueKind.Object) return [];
        float? Bounded(JsonElement e, string key, float min, float max) => e.TryGetProperty(key, out JsonElement v) ? Math.Clamp(v.GetSingle(), min, max) : null;
        return [.. overrides.EnumerateObject().Select(p => new SoilOverride(p.Name, Bounded(p.Value, "tile", 0.05f, 8f), Bounded(p.Value, "relief", 0f, 0.15f),
            Bounded(p.Value, "pebble", 0f, 0.08f), Bounded(p.Value, "tintScale", 0.2f, 2f)))];
    }

    private static WallValues? ReadWalls(JsonElement root)
    {
        if (!root.TryGetProperty("walls", out JsonElement walls) || !walls.TryGetProperty("match", out JsonElement match)
            || match.GetString() is not { Length: > 0 }) return null;
        float Read(string name, float fallback) => walls.TryGetProperty(name, out JsonElement v) ? v.GetSingle() : fallback;
        return new WallValues(Read("albedoMax", 0f), Read("jointSpacing", 3f), Read("top", 1.05f), Read("wear", 1f));
    }

    private static float? ReadStreakStrength(JsonElement root) =>
        root.TryGetProperty("streaks", out JsonElement s) && s.TryGetProperty("match", out JsonElement match) && match.GetString() is { Length: > 0 }
            && s.TryGetProperty("strength", out JsonElement strength) ? strength.GetSingle() : null;

    private static VegetationHighValues? ReadVegetationHigh(JsonElement root)
    {
        if (!root.TryGetProperty("vegetation", out JsonElement v) || !v.TryGetProperty("haut", out JsonElement tuning)) return null;
        float[]? meters = tuning.TryGetProperty("lodMeters", out JsonElement m) ? [m[0].GetSingle(), m[1].GetSingle(), m[2].GetSingle()] : null;
        int? shadow = tuning.TryGetProperty("shadowLod", out JsonElement s) ? Math.Clamp(s.GetInt32(), 0, 2) : null;
        return meters is null && shadow is null ? null : new VegetationHighValues(meters, shadow);
    }

    private static float? ReadAlphaFloor(JsonElement root) =>
        root.TryGetProperty("vegetation", out JsonElement v) && v.TryGetProperty("alphaFloor", out JsonElement f) ? Math.Clamp(f.GetSingle(), 0f, 0.45f) : null;

    private static float[]? RoadLookValue(string key, JsonElement value) => key switch
    {
        "albedo" => [Math.Clamp(value.TryGetSingle(out float a) ? a : 1f, 0.3f, 1.5f)],
        "roughness" => [Math.Clamp(value.TryGetSingle(out float r) ? r : 0f, 0f, 1f)],
        _ => null,
    };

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

    private static SlabValues? ReadSlabs(JsonElement root)
    {
        if (!root.TryGetProperty("slabs", out JsonElement slabs)) return null;
        Dictionary<string, float[]> cells = [];
        if (slabs.TryGetProperty("cells", out JsonElement c))
            foreach (JsonProperty entry in c.EnumerateObject()) cells[entry.Name] = [entry.Value[0].GetSingle(), entry.Value[1].GetSingle()];
        return new SlabValues(slabs.TryGetProperty("tint", out JsonElement t) ? t.GetSingle() : 0f, cells);
    }

    private static Vector3 Triple(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    private static FountainJet[] ReadFountainJets(JsonElement root)
    {
        if (!root.TryGetProperty("fountainJets", out JsonElement entries)) return [];
        List<FountainJet> jets = [];
        foreach (JsonElement entry in entries.EnumerateArray())
        {
            JsonElement at = entry.GetProperty("at");
            Vector3 lean = entry.TryGetProperty("lean", out JsonElement l) ? new Vector3(l[0].GetSingle(), 0f, l[1].GetSingle()) : Vector3.Zero;
            float height = entry.GetProperty("height").GetSingle();
            if (!(height > 0f)) return [];
            jets.Add(new FountainJet(SceneJson.ToIso(Triple(at)), height, SceneJson.ToIso(lean)));
        }
        return [.. jets];
    }

    private static StageLight[] ReadLights(JsonElement root)
    {
        if (!root.TryGetProperty("lights", out JsonElement lamps)) return [];
        List<StageLight> lights = [];
        foreach (JsonElement e in lamps.EnumerateArray())
            lights.Add(new StageLight(SceneJson.ToIso(Triple(e.GetProperty("position"))), Triple(e.GetProperty("color")),
                e.GetProperty("range").GetSingle(), Number(e, "energy", 1f)));
        return [.. lights];
    }
}
