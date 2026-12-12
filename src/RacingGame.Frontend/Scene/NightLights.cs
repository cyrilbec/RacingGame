using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Source réelle de nuit (contrat-eclairage-circuits.md), repère ISO de la spéciale, mètres.</summary>
public readonly record struct NightLightSource(string Group, string Kind, Vector3 PositionMeters, Vector3 Direction, float Candela, float OuterConeDeg,
    float ColorK, float RangeMeters, bool CastsShadows)
{
    /// <summary>Couleur RVB linéaire (0 à 1) de <see cref="ColorK"/>.</summary>
    public Vector3 Color => ColorTemperature.ToLinear(ColorK);
}

/// <summary>Appareil visible (émissif seul).</summary>
public readonly record struct NightFixture(string Group, Vector3 PositionMeters, float SizeXMeters, float SizeYMeters, float LuminanceNits, float ColorK)
{
    /// <summary>Couleur RVB linéaire (0 à 1) de <see cref="ColorK"/>.</summary>
    public Vector3 Color => ColorTemperature.ToLinear(ColorK);
}

/// <summary>
/// Matériau émissif de la scène : expression de nom, luminance, part de fenêtres allumées, et noms d'asset (noms du modèle passés à
/// <see cref="NightLights.AssetName"/>) des matériaux du GLB que l'expression retient : un client dont les noms sont ceux d'asset n'applique aucune expression.
/// </summary>
public readonly record struct NightEmissiveMaterial(string Match, float LuminanceNits, float ColorK, float LitFraction, IReadOnlyList<string> Assets)
{
    /// <summary>Couleur RVB linéaire (0 à 1) de <see cref="ColorK"/>.</summary>
    public Vector3 Color => ColorTemperature.ToLinear(ColorK);
}

/// <summary><c>night_lights.json</c> d'une spéciale ; absent ou illisible : vide.</summary>
public sealed record NightLights(IReadOnlyList<NightLightSource> Lights, IReadOnlyList<NightFixture> Fixtures, IReadOnlyList<NightEmissiveMaterial> EmissiveMaterials)
{
    public const string FileName = "night_lights.json";

    public static NightLights Empty { get; } = new([], [], []);

    /// <summary>Nom d'asset d'un matériau du modèle : tout caractère hors <c>[A-Za-z0-9_-]</c> devient <c>_</c> (nom donné par l'import d'Unreal, Interchange).</summary>
    public static string AssetName(string name)
    {
        char[] chars = name.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (!(chars[i] is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')) chars[i] = '_';
        return new string(chars);
    }

    /// <param name="materialNames">Noms des matériaux du GLB de la spéciale, pour résoudre les expressions des matériaux émissifs en noms d'asset.</param>
    public static NightLights Read(IContentStore store, string stageId, IReadOnlyList<string> materialNames)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, FileName);
        if (document is null) return Empty;
        try
        {
            JsonElement root = document.RootElement;
            static float Num(JsonElement e, string key, float fallback) => e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;
            static string Str(JsonElement e, string key) => e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            static Vector3 Vec(JsonElement e, string key) => e.TryGetProperty(key, out JsonElement v) && v.GetArrayLength() == 3
                ? new Vector3(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle()) : Vector3.Zero;
            List<NightLightSource> lights = [];
            if (root.TryGetProperty("lights", out JsonElement l))
                foreach (JsonElement e in l.EnumerateArray())
                    lights.Add(new(Str(e, "group"), Str(e, "kind"), Vec(e, "position"), Vec(e, "direction"), Num(e, "candela", 0), Num(e, "outerConeDeg", 60),
                        Num(e, "colorK", 4000), Num(e, "rangeM", 60), e.TryGetProperty("castsShadows", out JsonElement s) && s.ValueKind == JsonValueKind.True));
            List<NightFixture> fixtures = [];
            if (root.TryGetProperty("fixtures", out JsonElement f))
                foreach (JsonElement e in f.EnumerateArray())
                {
                    float sx = 0, sy = 0;
                    if (e.TryGetProperty("sizeM", out JsonElement size) && size.GetArrayLength() == 2) { sx = size[0].GetSingle(); sy = size[1].GetSingle(); }
                    fixtures.Add(new(Str(e, "group"), Vec(e, "position"), sx, sy, Num(e, "luminanceNits", 0), Num(e, "colorK", 4000)));
                }
            List<NightEmissiveMaterial> materials = [];
            if (root.TryGetProperty("emissiveMaterials", out JsonElement m))
                foreach (JsonElement e in m.EnumerateArray())
                {
                    string match = Str(e, "match");
                    List<string> assets = [];
                    try
                    {
                        System.Text.RegularExpressions.Regex pattern = new(match, System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
                        foreach (string name in materialNames)
                            if (name.Length > 0 && pattern.IsMatch(name) && AssetName(name) is { } asset && !assets.Contains(asset)) assets.Add(asset);
                    }
                    catch (Exception ex) when (ex is ArgumentException or System.Text.RegularExpressions.RegexMatchTimeoutException) { }
                    assets.Sort(StringComparer.Ordinal);
                    materials.Add(new(match, Num(e, "luminanceNits", 0), Num(e, "colorK", 3500), Num(e, "litFraction", 1), assets));
                }
            return new(lights, fixtures, materials);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return Empty;
        }
    }
}
