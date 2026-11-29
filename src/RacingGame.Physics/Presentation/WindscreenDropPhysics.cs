using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Pure functions and constants of the drop model (contracts impacts and forces). Skeleton: the functions are filled by the later prompts.</summary>
public static class WindscreenDropPhysics
{
    public const float WaterDensity = 1000f;
    public const float SurfaceTension = .072f;
    public const float WaterViscosity = 1.0e-3f;
    public const float AirDensity = 1.2f;
    public const float SkinFriction = .005f;
    public const float Gravity = 9.80665f;

    /// <summary>Terminal velocity (m/s) of a drop of diameter D (mm), Atlas 1973.</summary>
    public static float TerminalVelocityMps(float diameterMm) => MathF.Max(0f, 9.65f - 10.3f * MathF.Exp(-0.6f * diameterMm));
    /// <summary>Spherical cap factor k = π(2 − 3cosθ + cos³θ) / (3 sin³θ).</summary>
    public static float CapFactor(float contactAngleRad)
    {
        float c = MathF.Cos(contactAngleRad), s = MathF.Sin(contactAngleRad);
        return MathF.PI * (2f - 3f * c + c * c * c) / (3f * s * s * s);
    }
    /// <summary>Contact radius (m) of a spherical cap of the given volume (m³).</summary>
    public static float ContactRadiusMeters(float volume, float contactAngleRad) => MathF.Cbrt(volume / CapFactor(contactAngleRad));
    /// <summary>We = ρ u² D / σ.</summary>
    public static float WeberNumber(float normalSpeedMps, float diameterMeters) => WaterDensity * normalSpeedMps * normalSpeedMps * diameterMeters / SurfaceTension;
    /// <summary>Bai-Gosman splash threshold We_c = a · La^−0,18.</summary>
    public static float SplashWeberThreshold(float diameterMeters, float a)
    {
        float laplace = WaterDensity * SurfaceTension * diameterMeters / (WaterViscosity * WaterViscosity);
        return a * MathF.Pow(laplace, -0.18f);
    }
    /// <summary>Furmidge retention force (N).</summary>
    public static float AdhesionForceN(float contactRadius, float advancingRad, float recedingRad, float wetFactor) =>
        SurfaceTension * 2f * contactRadius * (MathF.Cos(recedingRad) - MathF.Cos(advancingRad)) * wetFactor;
    /// <summary>Hysteresis reduction on an already wet glass.</summary>
    public static float WetFactor(float filmMeters) => 1f - .5f * (filmMeters > 0f ? MathF.Min(1f, filmMeters / 10e-6f) : 0f);
    /// <summary>Frontal area factor k_f = (θ − sinθ cosθ) / sin²θ.</summary>
    public static float FrontalAreaFactor(float contactAngleRad)
    {
        float s = MathF.Sin(contactAngleRad), c = MathF.Cos(contactAngleRad);
        if (!(s * s > 1e-12f)) return 0f;
        return (contactAngleRad - s * c) / (s * s);
    }
    /// <summary>Air drag (N, glass vector) on a drop: ½ ρ_air C_d k_f a² |U| U.</summary>
    public static Vector2 DragForceN(float contactRadius, Vector2 relativeAirMps, float dragCoefficient, float frontalFactor) =>
        (.5f * AirDensity * dragCoefficient * frontalFactor * contactRadius * contactRadius * relativeAirMps.Length()) * relativeAirMps;
    /// <summary>Airflow map factors (m_x, m_y) of the glass (contract forces).</summary>
    public static Vector2 AirflowFactors(float x, float y, float width, float height, float parkLine)
    {
        float xi = 2f * x / width - 1f, eta = y / height;
        float mx = .4f * xi * eta;
        float d = (y - parkLine) / .04f;
        float my = (1f - MathF.Exp(-y / .15f)) * (1f + .15f * (1f - xi * xi)) * (1f + .3f * eta * eta)
            * (1f - .5f * MathF.Exp(-d * d));
        return new Vector2(mx, my);
    }
}
