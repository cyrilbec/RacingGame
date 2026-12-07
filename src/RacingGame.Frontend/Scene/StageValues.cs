using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Herbe (<c>ground</c>) : style (2 = nouvelle herbe), teinte (0 à 0,5), luminance maximale, rétroéclairage. Absents : 0.</summary>
public readonly record struct GrassLook(int Style, float Tint, float MaxLuma, float Backlight);

/// <summary>Valeurs nommées d'un matériau (<c>multilayer</c>) : chaque valeur est un tableau (scalaire = 1 élément, booléen = 0 ou 1).</summary>
public sealed record MaterialTuning(string Material, IReadOnlyDictionary<string, float[]> Values);

/// <summary>Jet de fontaine : position et inclinaison horizontale en ISO 8855 (mètres).</summary>
public readonly record struct FountainJet(Vector3 At, float Height, Vector3 Lean);

/// <summary>Luminaire d'ouvrage : position ISO (mètres), couleur RGB, portée, énergie (1 par défaut).</summary>
public readonly record struct StageLight(Vector3 Position, Vector3 Color, float Range, float Energy, bool CastsShadows = false);

/// <summary>Réglages des arbres du préréglage Haut : fin des niveaux LOD0, LOD1 et LOD2 (m) et dernier niveau qui projette une ombre (0 à 2) ; nuls : réglages du préréglage.</summary>
public sealed record VegetationHighValues(float[]? LodMeters, int? ShadowLod);

/// <summary>
/// Valeurs de contenu de la spéciale hors vocabulaire générique (<see cref="StageVocabulary"/>) : <c>multilayer</c> et <c>vegetation.haut</c>,
/// lus dans <c>materials_look.json</c>. Valeur absente : null ou liste vide.
/// </summary>
public sealed record StageValues
{
    public static StageValues Empty { get; } = new();

    public IReadOnlyList<MaterialTuning> Multilayer { get; init; } = [];
    /// <summary>Clé <c>vegetation.haut</c> (préréglage Haut seul) : niveaux de détail et ombres des arbres ; absente : réglages du préréglage.</summary>
    public VegetationHighValues? VegetationHigh { get; init; }

    internal static StageValues Read(IContentStore store, string stageId)
    {
        using JsonDocument? look = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (look is null || look.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = look.RootElement;
        return new StageValues
        {
            Multilayer = Safe(() => ReadTunings(root, "multilayer", MultilayerValue), []),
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
