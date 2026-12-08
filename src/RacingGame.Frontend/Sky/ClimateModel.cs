using RacingGame.Physics.Weather;

namespace RacingGame.Frontend.Sky;

/// <summary>Climat du lieu (contrat-climat.md). Signatures seulement : le corps vient avec le prompt suivant du plan 91.</summary>
public static class ClimateModel
{
    /// <summary>Valeur mensuelle (au 15 du mois), interpolation linéaire en jour de l'année, circulaire. <paramref name="dayOfYear"/> de 1 à 365.</summary>
    public static double Monthly(double[] monthlyValues, double dayOfYear) => throw new NotImplementedException();

    /// <summary>Température à l'heure locale décimale <paramref name="hour"/>, <paramref name="sunriseHour"/> = lever du soleil.</summary>
    public static double Temperature(double tMaxC, double tMinC, double hour, double sunriseHour) => throw new NotImplementedException();

    /// <summary>Deux réels de [0, 1[ issus de FNV-1a 64 bits de (stageId, dayNumber, weatherSeed).</summary>
    public static (double U1, double U2) Draw(string stageId, int dayNumber, uint weatherSeed) => throw new NotImplementedException();

    /// <summary>Préréglage proposé à partir de <paramref name="pRain"/> (rainDays / jours du mois) et du tirage <paramref name="u1"/>.</summary>
    public static WeatherPreset ProposePreset(double pRain, double u1) => throw new NotImplementedException();

    /// <summary>Préréglage proposé pour un circuit, un jour et une graine météo.</summary>
    public static WeatherPreset ProposePreset(double pRain, string stageId, int dayNumber, uint weatherSeed) => throw new NotImplementedException();

    /// <summary>Facteur F de la brume matinale (1 de hr−1 à hr+1, linéaire jusqu'à 0 à hr+3, 0 ailleurs).</summary>
    public static double MorningFogFactor(double hour, double sunriseHour) => throw new NotImplementedException();

    /// <summary>heat_haze01 = clamp((T − 18)/17, 0, 1) · SunDisc · clamp(sin e / 0,5, 0, 1).</summary>
    public static double HeatHaze01(double temperatureC, double sunDisc, double sunElevationDeg) => throw new NotImplementedException();
}
