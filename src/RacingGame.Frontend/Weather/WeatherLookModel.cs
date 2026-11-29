using System.Numerics;

namespace RacingGame.Frontend.Weather;

/// <summary>Dry look of the scene captured at start (sun, ambient, sky, fog), linear colours and neutral units.</summary>
public readonly record struct WeatherLookBase(float SunEnergy, float AmbientEnergy, float BackgroundEnergy, float SkyAffect,
    Vector4 AmbientColor, Vector4 FogColor);

/// <summary>Weather state (cloud excess 0..1, rain 0..1, ground wetness 0..1).</summary>
public readonly record struct WeatherInputs(float Clouds, float Rain, float Ground);

/// <summary>Values written to the environment, the sun and the off-road wetness uniform.</summary>
public readonly record struct WeatherLookState(float SunEnergy, Vector4 AmbientColor, float AmbientEnergy, float BackgroundEnergy,
    Vector4 FogColor, float FogSkyAffect, float FogDensity, bool AdjustmentEnabled, float AdjustmentSaturation, float OffRoadWetness);

/// <summary>Pure weather look computation (clouds, rain, visibility, smoothing), without engine types.</summary>
public static class WeatherLookModel
{
    public const double SmoothingSeconds = 2.0;
    // Cloud cover of the dry preset: the look of the dry scene (sun, sky) is the reference, only clouds above it darken.
    public const float DryCloudCover = 0.2f, DryVisibilityMeters = 2000f, RainVisibilityMeters = 300f, FogDensityPerVisibility = 1.06f;
    public const float OffRoadFullWetnessMeters = 0.001f;
    public static readonly Vector4 CloudAmbientColor = new(0.62f, 0.69f, 0.78f, 1f);
    public static readonly Vector4 CloudFogColor = new(0.50f, 0.53f, 0.57f, 1f);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    private static Vector4 Lerp(Vector4 a, Vector4 b, float t) => new(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t), Lerp(a.Z, b.Z, t), Lerp(a.W, b.W, t));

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

    public static WeatherLookState Compute(in WeatherLookBase dry, in WeatherInputs weather)
    {
        float grey = weather.Clouds;
        float visibility = Lerp(DryVisibilityMeters, RainVisibilityMeters, weather.Rain);
        return new(dry.SunEnergy * (1f - 0.8f * weather.Clouds),
            Lerp(dry.AmbientColor, CloudAmbientColor, 0.55f * grey),
            dry.AmbientEnergy * (1f - 0.12f * grey),
            dry.BackgroundEnergy * (1f - 0.45f * grey),
            Lerp(dry.FogColor, CloudFogColor, grey),
            Lerp(dry.SkyAffect, 0.9f, grey),
            FogDensityPerVisibility / visibility,
            grey > 0.001f,
            1f - 0.35f * grey,
            weather.Ground);
    }
}
