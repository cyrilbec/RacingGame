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
}
