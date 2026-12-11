using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Profondeur de champ (plan 85) sur les attributs de caméra actifs : arrière-plan flou au ralenti (netteté jusqu'à la voiture suivie),
/// premier plan flou en vue intérieure (tableau de bord et volant restent nets, le pare-brise proche s'adoucit).
/// </summary>
internal sealed partial class DepthOfFieldView : RefCounted
{
    private (bool Far, bool Near, float Distance) _last = (false, false, -1f);

    /// <summary>`value` : 0 coupée, 1 ralentis, 2 ralentis et vue intérieure.</summary>
    public void Configure(CameraAttributesPractical attributes, int value, bool replay, bool interior, float distanceToCar)
    {
        bool far = replay && value >= 1;
        bool near = !far && interior && value == 2;
        float distance = far ? distanceToCar + 5f : 0f;
        if (_last.Far == far && _last.Near == near && Math.Abs(_last.Distance - distance) < 0.25f) return;
        _last = (far, near, distance);

        attributes.DofBlurFarEnabled = far;
        attributes.DofBlurNearEnabled = near;
        if (far)
        {
            attributes.DofBlurFarDistance = distance;
            attributes.DofBlurFarTransition = 20f;
            attributes.DofBlurAmount = 0.08f;
        }
        else if (near)
        {
            attributes.DofBlurNearDistance = 0.9f;
            attributes.DofBlurNearTransition = 0.4f;
            attributes.DofBlurAmount = 0.05f;
        }
    }

    /// <summary>Mode photo : netteté entre `near` et `far` mètres (far 0 = infini), flou proportionnel à 1/ouverture. Remplace la profondeur de champ de jeu. `focus` : distance de mise au point, toujours dans la zone nette.</summary>
    public void ConfigurePhoto(CameraAttributesPractical attributes, float fNumber, float focus, float near, float far)
    {
        _last = (true, true, -99f); // force la prochaine configuration de jeu
        if (focus > 0f)
        {
            if (near > 0f) near = Math.Min(near, focus);
            if (far > 0f) far = Math.Max(far, focus);
        }
        bool farBlur = far > 0f, nearBlur = near > 0.5f;
        attributes.DofBlurFarEnabled = farBlur;
        attributes.DofBlurNearEnabled = nearBlur;
        attributes.DofBlurAmount = Math.Clamp(1.6f / Math.Max(fNumber, 0.5f), 0.01f, 0.3f);
        if (farBlur) { attributes.DofBlurFarDistance = far; attributes.DofBlurFarTransition = Math.Max(far * 0.5f, 1f); }
        if (nearBlur) { attributes.DofBlurNearDistance = near; attributes.DofBlurNearTransition = Math.Max(near * 0.5f, 0.2f); }
    }
}
