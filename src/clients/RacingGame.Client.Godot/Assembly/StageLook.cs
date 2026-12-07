using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Clé facultative <c>look</c> de <c>materials_look.json</c> : <c>{"exposure":1.1,"ssaoIntensity":1.4,"contactShadows":0.6,"shadowAtlasHaut":4096}</c>.
/// Fournie par la description du cœur (<c>SessionInfo.StageScene</c>), posée au chargement du circuit (<see cref="Load"/>), appliquée à l'environnement par <see cref="Apply"/>. Absente : rien ne change.
/// <c>contactShadows</c> (0 à 1) resserre le rayon de l'occlusion ambiante et la rend plus nette (ombres de contact sous objets, véhicules, pneus).
/// <c>shadowAtlasHaut</c> (4096 à 8192) : atlas des ombres du soleil en préréglage Haut seul, pour un circuit trop coûteux.
/// </summary>
internal sealed record StageLook(float? Exposure, float? SsaoIntensity, float ContactShadows, int? ShadowAtlasHigh)
{
    internal static StageLook? Current { get; private set; }

    internal static void Load(StageSceneInfo? scene, bool shared) =>
        Current = shared || scene is null ? null
            : new StageLook(scene.Exposure, scene.SsaoIntensity, scene.ContactShadows, scene.ShadowAtlasHaut);

    /// <summary>Règle l'environnement du circuit chargé ; à appeler après <see cref="RenderQualitySettings.Apply"/>.</summary>
    internal static void Apply(global::Godot.Environment env)
    {
        if (Current is not { } look) return;
        if (look.Exposure is { } exposure) env.TonemapExposure = exposure;
        if (look.SsaoIntensity is { } intensity) env.SsaoIntensity = intensity;
        if (look.ContactShadows > 0f)
        {
            env.SsaoRadius = Mathf.Lerp(1f, 0.45f, look.ContactShadows);
            env.SsaoPower = Mathf.Lerp(1f, 1.6f, look.ContactShadows);
            env.SsaoDetail = Mathf.Lerp(0.5f, 1f, look.ContactShadows);
            env.SsaoLightAffect = Mathf.Lerp(0.08f, 0.02f, look.ContactShadows);
        }
        if (RenderQualitySettings.Current == RenderQuality.Ultra)
            env.SsrMaxSteps = 192;
        if (RenderQualitySettings.Current == RenderQuality.Haut && look.ShadowAtlasHigh is { } atlas)
            RenderingServer.DirectionalShadowAtlasSetSize(atlas, false);
    }
}
