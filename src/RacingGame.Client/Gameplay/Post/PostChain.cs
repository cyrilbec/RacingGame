using Godot;

namespace RacingGame.Client;

/// <summary>
/// Chaîne de post-traitement (plan 37, contrat-post.md) : un <see cref="Compositor"/> posé sur la caméra de jeu seule (jamais sur les
/// rétroviseurs ni l'environnement), dont les effets sont ajoutés selon <see cref="RenderQualitySettings.Has"/>. Ordre fixe :
/// 1. <see cref="CloudShadowEffect"/> ; 2. mirage (prompt 14) ; 3. flou de mouvement (prompt 13).
/// </summary>
internal sealed class PostChain
{
    private readonly Camera3D _camera;
    private readonly CloudField _field;
    private CloudShadowEffect? _cloudShadows;

    internal PostChain(Camera3D camera, CloudField field)
    {
        _camera = camera;
        _field = field;
        Install();
    }

    /// <summary>Compositeur actuel (nul tant qu'aucun effet n'est actif), pour le partager avec une caméra de vérification.</summary>
    internal Compositor? Compositor => _camera.Compositor;

    /// <summary>(Re)crée la chaîne selon la qualité courante ; un effet désactivé n'est pas ajouté.</summary>
    internal void Install()
    {
        Godot.Collections.Array<CompositorEffect> effects = [];
        _cloudShadows = null;
        if (RenderQualitySettings.Has(RenderFeature.CloudShadows))
        {
            _cloudShadows = new CloudShadowEffect(_field);
            effects.Add(_cloudShadows);
        }
        // Le flou de mouvement lit la vitesse de FSR2 : sans FSR2 (Bas), l'effet est absent.
        if (RenderQualitySettings.Has(RenderFeature.MotionBlur)) effects.Add(new MotionBlurEffect(RenderQualitySettings.MotionBlurSamples));
        _camera.Compositor = effects.Count == 0 ? null : new Compositor { CompositorEffects = effects };
    }

    /// <summary>À appeler à chaque image présentée, après <see cref="CloudField.Present"/>.</summary>
    internal void Present(float rain01) => _cloudShadows?.Present(_field.SunDirection, _field.Offset, _field.Coverage, rain01);
}
