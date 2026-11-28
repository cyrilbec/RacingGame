namespace RacingGame.Physics.Contracts;

/// <summary>Per-wheel emission rates of the last step, kg/s. All zero without contact. The flash temperature is
/// the tread surface temperature under the slip power, °C.</summary>
public readonly record struct TireEmissionRates(
    float RubberSmokeKgPerS, float SteamKgPerS, float WaterSprayKgPerS,
    float SoilDustKgPerS, float SoilDebrisKgPerS, float FlashTemperatureC);
