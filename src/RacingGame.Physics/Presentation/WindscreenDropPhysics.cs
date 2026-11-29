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
    public static float TerminalVelocityMps(float diameterMm) => throw new NotImplementedException();
    /// <summary>Spherical cap factor k = π(2 − 3cosθ + cos³θ) / (3 sin³θ).</summary>
    public static float CapFactor(float contactAngleRad) => throw new NotImplementedException();
    /// <summary>Contact radius (m) of a spherical cap of the given volume (m³).</summary>
    public static float ContactRadiusMeters(float volume, float contactAngleRad) => throw new NotImplementedException();
    /// <summary>We = ρ u² D / σ.</summary>
    public static float WeberNumber(float normalSpeedMps, float diameterMeters) => throw new NotImplementedException();
    /// <summary>Bai-Gosman splash threshold We_c = a · La^−0,18.</summary>
    public static float SplashWeberThreshold(float diameterMeters, float a) => throw new NotImplementedException();
    /// <summary>Furmidge retention force (N).</summary>
    public static float AdhesionForceN(float contactRadius, float advancingRad, float recedingRad, float wetFactor) => throw new NotImplementedException();
    /// <summary>Hysteresis reduction on an already wet glass.</summary>
    public static float WetFactor(float filmMeters) => throw new NotImplementedException();
    /// <summary>Frontal area factor k_f = (θ − sinθ cosθ) / sin²θ.</summary>
    public static float FrontalAreaFactor(float contactAngleRad) => throw new NotImplementedException();
    /// <summary>Air drag (N, glass vector) on a drop.</summary>
    public static Vector2 DragForceN(float contactRadius, Vector2 relativeAirMps, float dragCoefficient, float frontalFactor) => throw new NotImplementedException();
    /// <summary>Airflow map factors (m_x, m_y).</summary>
    public static Vector2 AirflowFactors(float x, float y, float width, float height, float parkLine) => throw new NotImplementedException();
}
