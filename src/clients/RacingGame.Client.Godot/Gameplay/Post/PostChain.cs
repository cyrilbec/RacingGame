using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Chaîne de post-traitement : un <see cref="Compositor"/> posé sur la caméra de jeu seule (jamais sur les
/// rétroviseurs ni l'environnement), dont les effets sont ajoutés selon <see cref="RenderQualitySettings.Has"/>. Ordre fixe :
/// 1. <see cref="CloudShadowEffect"/> (ombres de nuages et ombres lointaines) ; 2. mirage ; 3. flou de mouvement. Chaque effet est appelé
/// par un relais GDScript (<see cref="RenderCallbackRelay"/>), qui évite une enveloppe C# par image des données de rendu.
/// </summary>
internal sealed class PostChain
{
    private readonly Camera3D _camera;
    private readonly CloudField _field;
    private readonly DirectionalLight3D _sun;
    private CloudShadowEffect? _cloudShadows;
    private HeatHazeEffect? _heatHaze;

    internal PostChain(Camera3D camera, CloudField field, DirectionalLight3D sun)
    {
        _camera = camera;
        _field = field;
        _sun = sun;
        Install();
    }

    /// <summary>Compositeur actuel (nul tant qu'aucun effet n'est actif), pour le partager avec une caméra de vérification.</summary>
    internal Compositor? Compositor => _camera.Compositor;

    /// <summary>(Re)crée la chaîne selon la qualité courante ; un effet désactivé n'est pas ajouté.</summary>
    internal void Install()
    {
        global::Godot.Collections.Array<CompositorEffect> effects = [];
        _cloudShadows = null;
        _heatHaze = null;
        // Les effets de calcul écrivent la couleur en image de stockage (TEXTURE_USAGE_STORAGE_BIT), absent de la cible MSAA (Bas) : pas d'effet.
        if (_camera.GetViewport() is { Msaa3D: not Viewport.Msaa.Disabled })
        {
            _camera.Compositor = null;
            return;
        }
        // Ombres de nuages et ombres lointaines partagent un seul effet (une reconstruction de position, pas de double assombrissement).
        bool far = RenderQualitySettings.Has(RenderFeature.FarShadows) && Track.FarHeightField.Current is not null;
        if (RenderQualitySettings.Has(RenderFeature.CloudShadows) || far)
        {
            _cloudShadows = new CloudShadowEffect(_field, RenderQualitySettings.Has(RenderFeature.CloudShadows), far ? Track.FarHeightField.Current : null,
                RenderQualitySettings.FarShadowSteps);
            _cloudShadows.SetFarDebug(_farDebug);
            effects.Add(RenderCallbackRelay.Create(_cloudShadows));
        }
        if (RenderQualitySettings.Has(RenderFeature.HeatHaze))
        {
            _heatHaze = new HeatHazeEffect();
            effects.Add(RenderCallbackRelay.Create(_heatHaze));
        }
        // Le flou de mouvement lit la vitesse de FSR2 : sans FSR2 (Bas), l'effet est absent.
        if (RenderQualitySettings.Has(RenderFeature.MotionBlur)) effects.Add(RenderCallbackRelay.Create(new MotionBlurEffect(RenderQualitySettings.MotionBlurSamples)));
        _camera.Compositor = effects.Count == 0 ? null : new Compositor { CompositorEffects = effects };
    }

    private bool _farDebug;

    /// <summary>Diagnostic « lointain » : affiche occlusion x fondu en niveaux de gris.</summary>
    internal void SetFarDebug(bool on)
    {
        _farDebug = on;
        _cloudShadows?.SetFarDebug(on);
    }

    /// <summary>À appeler à chaque image présentée, après <see cref="CloudField.Present"/> ; <paramref name="heat01"/> : chaleur du mirage (0 à 1).</summary>
    internal void Present(float rain01, float heat01)
    {
        _cloudShadows?.Present(_field.SunDirection, _field.Offset, _field.Coverage, rain01, _sun.DirectionalShadowMaxDistance, _sun.DirectionalShadowFadeStart);
        _heatHaze?.Present(heat01);
    }
}
