using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Clé <c>look</c> de <c>materials_look.json</c> (Godot <c>Assembly/StageLook.cs</c>, bornes comprises). Clé absente : null, sauf ContactShadows (0).</summary>
public readonly record struct StageLookSettings(float? Exposure, float? SsaoIntensity, float ContactShadows, int? ShadowAtlasHaut,
    IReadOnlyDictionary<string, RenderLookSettings>? Render = null)
{
    /// <summary>Réglages d'image par identifiant de moteur (<c>look.render</c>) ; vide si la clé est absente.</summary>
    public IReadOnlyDictionary<string, RenderLookSettings> RenderByEngine => Render ?? EmptyRender;

    private static readonly Dictionary<string, RenderLookSettings> EmptyRender = [];

    public static StageLookSettings Read(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (document is null) return default;
        try
        {
            if (!document.RootElement.TryGetProperty("look", out JsonElement look) || look.ValueKind != JsonValueKind.Object) return default;
            float? Value(string name, float min, float max) =>
                look.TryGetProperty(name, out JsonElement v) ? Math.Clamp(v.GetSingle(), min, max) : null;
            return new StageLookSettings(Value("exposure", 0.5f, 3f), Value("ssaoIntensity", 0f, 4f), Value("contactShadows", 0f, 1f) ?? 0f,
                (int?)Value("shadowAtlasHaut", 4096f, 8192f), ReadRender(look));
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return default;
        }
    }

    private static Dictionary<string, RenderLookSettings> ReadRender(JsonElement look)
    {
        Dictionary<string, RenderLookSettings> result = [];
        if (!look.TryGetProperty("render", out JsonElement render) || render.ValueKind != JsonValueKind.Object) return result;
        foreach (JsonProperty engine in render.EnumerateObject())
            if (engine.Value.ValueKind == JsonValueKind.Object) result[engine.Name] = RenderLookSettings.Read(engine.Value);
        return result;
    }
}
