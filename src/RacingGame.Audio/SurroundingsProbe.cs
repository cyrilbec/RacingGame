using System.Numerics;

namespace RacingGame.Audio;

/// <summary>
/// Cherche dans le champ acoustique du circuit les murs à gauche et à droite de la voiture, et le pont ou le tunnel au-dessus.
/// Plusieurs rayons parallèles et un lissage dans le temps effacent les marches de la grille. Sans allocation.
/// </summary>
public sealed class SurroundingsProbe
{
    private const float ReachMeters = 22f, StepMeters = 1f, SmoothingSeconds = .12f;
    private const float MaxApproachMps = 8f, ElsewhereMeters = 3f;
    private const int Rays = 5;
    private AudioSurroundings _now;

    public void Reset() => _now = default;

    public AudioSurroundings Update(AcousticField? field, Vector3 car, Vector3 forward, float deltaSeconds)
    {
        if (field is null || !float.IsFinite(car.X + car.Y + car.Z)) return _now = default;
        Vector3 ahead = new(forward.X, forward.Y, 0f);
        float length = ahead.Length();
        if (!(length > 1e-3f)) return _now;
        ahead /= length;
        Vector3 left = new(-ahead.Y, ahead.X, 0f);
        AcousticSample here = field.Sample(car);
        float height = Math.Clamp(here.MeanHeightMeters / 2.5f, .25f, 1f);
        var (leftMeters, left01) = Wall(field, car, ahead, left);
        var (rightMeters, right01) = Wall(field, car, ahead, -left);
        // Un toit renvoie le son s'il couvre la voiture, pas s'il la borde ; plus il est bas, plus l'écho est fort.
        float roof = Math.Clamp(2f * here.Cover01 - 1f, 0f, 1f) * Math.Clamp(1.3f - here.CoverHeightMeters / 16f, .2f, 1f);
        float k = deltaSeconds > 0f && float.IsFinite(deltaSeconds) ? 1f - MathF.Exp(-deltaSeconds / SmoothingSeconds) : 1f;
        float slide = MaxApproachMps * Math.Clamp(deltaSeconds, 0f, .1f);
        (leftMeters, left01) = Follow(_now.LeftMeters, _now.Left01, leftMeters, left01 * height, k, slide);
        (rightMeters, right01) = Follow(_now.RightMeters, _now.Right01, rightMeters, right01 * height, k, slide);
        (float roofMeters, roof) = Follow(_now.RoofMeters, _now.Roof01, Math.Max(2.5f, here.CoverHeightMeters), roof, k, slide);
        return _now = new AudioSurroundings(leftMeters, left01, rightMeters, right01, roofMeters, roof);
    }

    /// <summary>Distance moyenne et force du mur trouvé de ce côté ; la part de rayons sans mur l'affaiblit.</summary>
    private static (float Meters, float Strength) Wall(AcousticField field, Vector3 car, Vector3 ahead, Vector3 side)
    {
        float meters = 0f, strength = 0f;
        int hits = 0;
        for (int ray = 0; ray < Rays; ray++)
        {
            Vector3 from = car + ahead * (2.3f * (ray - Rays / 2));
            for (float d = 1.5f; d <= ReachMeters; d += StepMeters)
            {
                float reflects = Reflection(field.SolidAt(from + side * d));
                if (reflects <= 0f) continue;
                meters += d;
                strength += reflects;
                hits++;
                break;
            }
        }
        return hits == 0 ? (0f, 0f) : (meters / hits, strength / Rays);
    }

    private static float Reflection(ImpactMaterial material) => material switch
    {
        ImpactMaterial.Concrete or ImpactMaterial.Building => 1f,
        ImpactMaterial.Armco => .7f,
        ImpactMaterial.Grandstand => .5f,
        ImpactMaterial.Tyres => .2f,
        ImpactMaterial.Fence => .1f,
        _ => 0f
    };

    /// <summary>
    /// Suit un mur sans faire glisser la hauteur de l'écho : la distance change lentement. Si le nouveau mur est ailleurs, l'écho
    /// s'éteint à l'ancienne place puis reprend à la nouvelle.
    /// </summary>
    private static (float Meters, float Strength) Follow(float meters, float strength, float wantedMeters, float wantedStrength, float k, float slide)
    {
        if (wantedMeters <= 0f || !float.IsFinite(wantedMeters)) return (meters, strength * (1f - k));
        if (strength < .02f) return (wantedMeters, k * wantedStrength);
        if (Math.Abs(wantedMeters - meters) > ElsewhereMeters) return (meters, strength * (1f - k));
        return (meters + Math.Clamp(k * (wantedMeters - meters), -slide, slide), strength + (wantedStrength - strength) * k);
    }
}
