using System.Text.Json;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Réglages d'image d'un moteur (<c>look.render.&lt;moteur&gt;</c> de <c>materials_look.json</c>), dans l'unité de ce moteur.
/// Clé absente : null (le client garde sa valeur par défaut). Valeur hors bornes ramenée aux bornes.
/// </summary>
public readonly record struct RenderLookSettings(float? ExposureEv, float? SkyLuminance, float? ToneSlope, float? ToneToe, float? Contrast,
    float? ShadowContrast, float? Vignette, float? Saturation = null, float? Warmth = null, float? SunIntensity = null,
    float? AmbientIntensity = null, float? FogDensity = null, float? Glow = null)
{
    internal static RenderLookSettings Read(JsonElement block)
    {
        float? Value(string name, float min, float max) =>
            block.TryGetProperty(name, out JsonElement v) ? Math.Clamp(v.GetSingle(), min, max) : null;
        return new RenderLookSettings(Value("exposureEv", -3f, 3f), Value("skyLuminance", 0.1f, 10f), Value("toneSlope", 0.3f, 1.5f),
            Value("toneToe", 0f, 1f), Value("contrast", 0.5f, 2f), Value("shadowContrast", 0.3f, 1.5f), Value("vignette", 0f, 1f),
            Value("saturation", 0f, 2f), Value("warmth", -1f, 1f), Value("sunIntensity", 0f, 4f), Value("ambientIntensity", 0f, 4f),
            Value("fogDensity", 0f, 10f), Value("glow", 0f, 4f));
    }
}
