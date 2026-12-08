namespace RacingGame.Frontend.Weather;

/// <summary>Weather state (cloud excess 0..1, rain 0..1, ground wetness 0..1).</summary>
public readonly record struct WeatherInputs(float Clouds, float Rain, float Ground);

/// <summary>Factors an engine applies to its own dry base (contrat-meteo-telemetrie.md): sun, ambient, background, colour weights, fog, saturation.</summary>
public readonly record struct WeatherLookState(float SunFactor, float AmbientEnergyFactor, float BackgroundFactor, float AmbientColorWeight,
    float CloudWeight, float FogDensity, bool AdjustmentEnabled, float AdjustmentSaturation, float OffRoadWetness);

/// <summary>Pure weather look computation (clouds, rain, visibility, smoothing), without engine types.</summary>
public static class WeatherLookModel
{
    public const double SmoothingSeconds = 2.0;
    // Cloud cover of the dry preset: the look of the dry scene (sun, sky) is the reference, only clouds above it darken.
    public const float DryCloudCover = 0.2f, DryVisibilityMeters = 2000f, RainVisibilityMeters = 300f, FogDensityPerVisibility = 1.06f;
    public const float OffRoadFullWetnessMeters = 0.001f;

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

    /// <summary>Target weather from the water snapshot values; no snapshot gives the dry state.</summary>
    public static WeatherInputs Target(bool hasSnapshot, float cloudCover01, float intensity, float offRoadDepthMeters)
    {
        if (!hasSnapshot) return default;
        return new(Clamp01((cloudCover01 - DryCloudCover) / (1f - DryCloudCover)), Clamp01(intensity / 100f),
            Clamp01(offRoadDepthMeters / OffRoadFullWetnessMeters));
    }

    /// <summary>Exponential smoothing factor for a frame of <paramref name="delta"/> seconds.</summary>
    public static float SmoothingFactor(double delta) => 1f - MathF.Exp((float)(-delta / (SmoothingSeconds / 3.0)));

    /// <summary>One smoothing step from the current state toward the target.</summary>
    public static WeatherInputs Smooth(WeatherInputs current, WeatherInputs target, double delta)
    {
        float k = SmoothingFactor(delta);
        return new(Lerp(current.Clouds, target.Clouds, k), Lerp(current.Rain, target.Rain, k), Lerp(current.Ground, target.Ground, k));
    }

    /// <param name="fogScale">Multiplicateur de la densité du brouillard (climat : trouble et brume matinale) ; 1 = valeur d'aujourd'hui.</param>
    public static WeatherLookState Compute(in WeatherInputs weather, float fogScale = 1f)
    {
        float grey = weather.Clouds;
        float visibility = Lerp(DryVisibilityMeters, RainVisibilityMeters, weather.Rain);
        return new(1f - 0.8f * grey, 1f - 0.12f * grey, 1f - 0.45f * grey, 0.55f * grey, grey, FogDensityPerVisibility / visibility * fogScale,
            grey > 0.001f, 1f - 0.35f * grey, weather.Ground);
    }
}
