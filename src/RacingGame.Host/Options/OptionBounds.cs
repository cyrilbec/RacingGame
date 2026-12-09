namespace RacingGame.Host;

/// <summary>Bornes des options aujourd'hui littérales dans les écrans, jamais plus larges que les magasins.</summary>
public static class OptionBounds
{
    public const double DriverMassMinKg = 40, DriverMassMaxKg = 150;
    public const double WeatherIntensityMin = 1, WeatherIntensityMax = 100;
    public const int FfbGainMin = 0, FfbGainMax = 100;
    public const double WheelRangeMinDegrees = 180, WheelRangeMaxDegrees = 2880, WheelRangeStepDegrees = 10;
    public const double WeatherSeedMin = 0, WeatherSeedMax = 999_999;
    public const double TireBlanketMin = 0, TireBlanketMax = 100;
    public const double WeatherTemperatureMin = -5, WeatherTemperatureMax = 45;
}
