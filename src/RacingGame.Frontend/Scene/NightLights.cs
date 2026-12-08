using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Source réelle de nuit (contrat-eclairage-circuits.md), repère ISO de la spéciale, mètres.</summary>
public readonly record struct NightLightSource(string Group, string Kind, Vector3 PositionMeters, Vector3 Direction, float Candela, float OuterConeDeg,
    float ColorK, float RangeMeters, bool CastsShadows);

/// <summary>Appareil visible (émissif seul).</summary>
public readonly record struct NightFixture(string Group, Vector3 PositionMeters, float SizeXMeters, float SizeYMeters, float LuminanceNits, float ColorK);

/// <summary>Matériau émissif de la scène : expression de nom, luminance, part de fenêtres allumées.</summary>
public readonly record struct NightEmissiveMaterial(string Match, float LuminanceNits, float ColorK, float LitFraction);

/// <summary><c>night_lights.json</c> d'une spéciale ; absent ou illisible : vide.</summary>
public sealed record NightLights(IReadOnlyList<NightLightSource> Lights, IReadOnlyList<NightFixture> Fixtures, IReadOnlyList<NightEmissiveMaterial> EmissiveMaterials)
{
    public const string FileName = "night_lights.json";

    public static NightLights Empty { get; } = new([], [], []);

    public static NightLights Read(IContentStore store, string stageId)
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
                    materials.Add(new(Str(e, "match"), Num(e, "luminanceNits", 0), Num(e, "colorK", 3500), Num(e, "litFraction", 1)));
            return new(lights, fixtures, materials);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return Empty;
        }
    }
}
