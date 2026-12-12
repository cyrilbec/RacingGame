namespace RacingGame.Physics.Weather;

/// <summary>Température de la route pour la thermique du pneu (estimation de simulation) : l'air plus un gain solaire que les nuages et la pluie suppriment.</summary>
public static class RoadTemperature
{
    /// <summary>Gain solaire maximal de l'asphalte par ciel dégagé (°C).</summary>
    public const float SolarGainC = 12f;

    public static float Of(in WeatherSample sample)
    {
        float wet = Math.Clamp(sample.Intensity / 100f, 0f, 1f);
        return sample.AirTemperatureC + SolarGainC * (1f - Math.Clamp(sample.CloudCover01, 0f, 1f)) * (1f - wet) - 2f * wet;
    }
}
