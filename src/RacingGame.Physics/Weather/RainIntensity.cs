namespace RacingGame.Physics.Weather;

/// <summary>Échelle d'intensité de pluie 0 à 100 et débit équivalent.</summary>
public static class RainIntensity
{
    /// <summary>0 donne 0 ; I dans ]0, 100] donne 0,2 + 79,8 · (I / 100)² mm/h.</summary>
    public static float ToMillimetersPerHour(float intensity)
    {
        if (!(intensity > 0f)) return 0f;
        float ratio = MathF.Min(intensity, 100f) / 100f;
        return 0.2f + 79.8f * ratio * ratio;
    }
}
