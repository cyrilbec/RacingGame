namespace RacingGame.AI;

/// <summary>Niveau d'une IA (0 à 100) converti en écart de tour visé, puis en rythme (plan 141).</summary>
public static class AiLevel
{
    public const float MaxGap = .10f;

    /// <summary>Sensibilité du temps au tour au rythme : T(f)/T(1) ≈ 1 + S·(1 − f). Mesurée à Sebring avec la Cup, physique révision 22 : 0,55 (0,722 à la mesure du plan 141).</summary>
    public const float LapTimeSensitivity = .55f;

    /// <summary>Écart de tour visé : 0 au niveau 100, <see cref="MaxGap"/> au niveau 0.</summary>
    public static float GapOf(int level) => (100 - Math.Clamp(level, 0, 100)) / 100f * MaxGap;

    /// <summary>Rythme qui produit l'écart <paramref name="gap"/> de temps au tour, de 0,5 à 1.</summary>
    public static float PaceFactorFor(float gap, float sensitivity = LapTimeSensitivity) =>
        Math.Clamp(1f - Math.Max(gap, 0f) / sensitivity, .5f, 1f);
}
