namespace RacingGame.Host;

/// <summary>Bornes des options aujourd'hui littérales dans les écrans (contrat-options.md), jamais plus larges que les magasins.</summary>
public static class OptionBounds
{
    public const double DriverMassMinKg = 40, DriverMassMaxKg = 150;
    public const double WeatherIntensityMin = 1, WeatherIntensityMax = 100;
    public const double WeatherSeedMin = 0, WeatherSeedMax = 999_999;
}
