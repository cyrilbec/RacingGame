using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Clé facultative <c>look</c> de <c>materials_look.json</c> : <c>{"exposure":1.1,"ssaoIntensity":1.4,"contactShadows":0.6,"shadowAtlasHaut":4096}</c>.
/// Fournie par la description du cœur (<c>SessionInfo.StageScene</c>), posée au chargement du circuit (<see cref="Load"/>), appliquée à l'environnement par <see cref="Apply"/>. Absente : rien ne change.
/// <c>contactShadows</c> (0 à 1) resserre le rayon de l'occlusion ambiante et la rend plus nette (ombres de contact sous objets, véhicules, pneus).
/// <c>shadowAtlasHaut</c> (4096 à 8192) : atlas des ombres du soleil en préréglage Haut seul, pour un circuit trop coûteux.
/// </summary>
internal sealed record StageLook(float? Exposure, float? SsaoIntensity, float ContactShadows, int? ShadowAtlasHigh, RenderLookInfo Render = default)
{
    /// <summary>Identifiant de ce moteur dans <c>look.render</c> (valeurs dans l'unité de Godot).</summary>
    private const string EngineId = "godot";

    /// <summary>Valeurs de l'environnement avant tout réglage de circuit : une nouvelle application en repart, sans composer les gains.</summary>
    private sealed record Base(global::Godot.Environment Environment, float Exposure, float SsaoIntensity, float SsaoRadius, float SsaoPower, float SsaoDetail,
        float SsaoLightAffect, float GlowIntensity);

    private static Base? _base;

    internal static StageLook? Current { get; private set; }

    internal static void Load(StageSceneInfo? scene, bool shared) =>
        Current = shared || scene is null ? null
            : new StageLook(scene.Exposure, scene.SsaoIntensity, scene.ContactShadows, scene.ShadowAtlasHaut,
                scene.RenderLooks.TryGetValue(EngineId, out RenderLookInfo render) ? render : default);

    /// <summary>Facteur de l'éclat du ciel (1 : inchangé).</summary>
    internal static float SkyLuminance => Current?.Render.SkyLuminance ?? 1f;

    /// <summary>Facteurs du soleil, de l'ambiance et de la brume (1 : inchangés), lus par <see cref="WeatherLook"/>.</summary>
    internal static float SunIntensity => Current?.Render.SunIntensity ?? 1f;
    internal static float AmbientIntensity => Current?.Render.AmbientIntensity ?? 1f;
    internal static float FogDensity => Current?.Render.FogDensity ?? 1f;

    /// <summary>Vignettage de la finition ; nul : valeur par défaut du shader.</summary>
    internal static float? Vignette => Current?.Render.Vignette;

    /// <summary>Paramètres de l'étalonnage : contraste par pente de courbe, pied et contraste des ombres du circuit.</summary>
    internal static ColorGrade.Parameters Grade()
    {
        ColorGrade.Parameters retained = ColorGrade.Retained;
        if (Current is not { } look) return retained;
        return retained with
        {
            Contrast = (look.Render.Contrast ?? retained.Contrast) * (look.Render.ToneSlope ?? 1f),
            Toe = look.Render.ToneToe ?? retained.Toe,
            ShadowContrast = look.Render.ShadowContrast ?? retained.ShadowContrast,
            Saturation = retained.Saturation * (look.Render.Saturation ?? 1f),
            Warmth = look.Render.Warmth ?? retained.Warmth,
        };
    }

    /// <summary>
    /// Écart de tons demandé par le circuit, appliqué avant la LUT commune (<see cref="LookGrade"/>) : <see cref="ColorGrade.Neutral"/> aux valeurs par défaut,
    /// contraste rapporté au réglage retenu (1,06).
    /// </summary>
    internal static ColorGrade.Parameters ToneShift()
    {
        ColorGrade.Parameters grade = Grade(), retained = ColorGrade.Retained;
        return ColorGrade.Neutral with
        {
            Contrast = grade.Contrast / retained.Contrast, Saturation = grade.Saturation / retained.Saturation,
            Toe = grade.Toe, ShadowContrast = grade.ShadowContrast, Warmth = grade.Warmth,
        };
    }

    /// <summary>Règle l'environnement du circuit chargé ; à appeler après <see cref="RenderQualitySettings.Apply"/>.</summary>
    internal static void Apply(global::Godot.Environment env)
    {
        if (Current is not { } look) return;
        if (_base is null || !ReferenceEquals(_base.Environment, env))
            _base = new Base(env, env.TonemapExposure, env.SsaoIntensity, env.SsaoRadius, env.SsaoPower, env.SsaoDetail, env.SsaoLightAffect, env.GlowIntensity);
        float gain = look.Render.ExposureEv is { } ev ? MathF.Pow(2f, ev) : 1f;
        env.TonemapExposure = (look.Exposure ?? _base.Exposure) * gain;
        env.SsaoIntensity = look.SsaoIntensity ?? _base.SsaoIntensity;
        bool contact = look.ContactShadows > 0f;
        env.SsaoRadius = contact ? Mathf.Lerp(1f, 0.45f, look.ContactShadows) : _base.SsaoRadius;
        env.SsaoPower = contact ? Mathf.Lerp(1f, 1.6f, look.ContactShadows) : _base.SsaoPower;
        env.SsaoDetail = contact ? Mathf.Lerp(0.5f, 1f, look.ContactShadows) : _base.SsaoDetail;
        env.SsaoLightAffect = contact ? Mathf.Lerp(0.08f, 0.02f, look.ContactShadows) : _base.SsaoLightAffect;
        env.GlowIntensity = _base.GlowIntensity * (look.Render.Glow ?? 1f);
        if (RenderQualitySettings.Current == RenderQuality.Ultra)
            env.SsrMaxSteps = 192;
        if (RenderQualitySettings.Current == RenderQuality.Haut && look.ShadowAtlasHigh is { } atlas)
            RenderingServer.DirectionalShadowAtlasSetSize(atlas, false);
    }
}
