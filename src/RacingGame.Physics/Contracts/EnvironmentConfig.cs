using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>SI environment settings, supplied by the host application.</summary>
public struct EnvironmentConfig
{
    public Vector3 GravityMps2;
    public float AirDensityKgPerM3;
    public float AmbientTemperatureC;

    public static EnvironmentConfig Default => new()
    {
        GravityMps2 = new Vector3(0f, 0f, -9.80665f),
        AirDensityKgPerM3 = 1.225f,
        AmbientTemperatureC = 20f
    };
}
