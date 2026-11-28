using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Contracts;

/// <summary>Per-wheel emission rates of the last step, kg/s. All zero without contact. The flash temperature is
/// the tread surface temperature under the slip power, °C.</summary>
public readonly record struct TireEmissionRates(
    float RubberSmokeKgPerS, float SteamKgPerS, float WaterSprayKgPerS,
    float SoilDustKgPerS, float SoilDebrisKgPerS, float FlashTemperatureC);

/// <summary>Published emission state of one wheel. Masses are cumulative since the last reset, kg; the client emits
/// the difference between two images. The ejection velocity (world ISO, m/s) and the contact are those of the last step.</summary>
public readonly record struct TireEmission(
    double RubberSmokeKg, double SteamKg, double WaterSprayKg, double SoilDustKg, double SoilDebrisKg,
    Vector3 EjectionVelocityMps, SurfaceType Surface, bool HasContact);

/// <summary>One emission per wheel.</summary>
public readonly record struct TireEmissionSet(
    TireEmission FrontLeft, TireEmission FrontRight, TireEmission RearLeft, TireEmission RearRight);
