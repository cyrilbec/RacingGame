using RacingGame.Physics.Weather;

namespace RacingGame.Frontend.Sky;

/// <summary>Climat du lieu (contrat-climat.md). Sans allocation par appel.</summary>
public static class ClimateModel
{
    // Jour de l'année du 15 de chaque mois (année de 365 jours).
    private static readonly int[] MidMonthDoy = { 15, 46, 74, 105, 135, 166, 196, 227, 258, 288, 319, 349 };

    /// <summary>Valeur mensuelle (au 15 du mois), interpolation linéaire en jour de l'année, circulaire. <paramref name="dayOfYear"/> de 1 à 365.</summary>
    public static double Monthly(double[] monthlyValues, double dayOfYear)
    {
        double d = Math.Clamp(dayOfYear, 1, 365);
        if (d < MidMonthDoy[0]) d += 365;
        int m = 11;
        while (m > 0 && MidMonthDoy[m] > d) m--;
        int next = (m + 1) % 12;
        double start = MidMonthDoy[m];
        double end = next == 0 ? MidMonthDoy[0] + 365 : MidMonthDoy[next];
        double t = (d - start) / (end - start);
        return monthlyValues[m] + (monthlyValues[next] - monthlyValues[m]) * t;
    }

    /// <summary>Température à l'heure locale décimale <paramref name="hour"/>, <paramref name="sunriseHour"/> = lever du soleil.</summary>
    public static double Temperature(double tMaxC, double tMinC, double hour, double sunriseHour)
    {
        double g;
        if (hour >= sunriseHour && hour <= 15)
            g = 0.5 - 0.5 * Math.Cos(Math.PI * (hour - sunriseHour) / (15 - sunriseHour));
        else
        {
            double h = hour > 15 ? hour : hour + 24;
            g = 0.5 + 0.5 * Math.Cos(Math.PI * (h - 15) / (24 + sunriseHour - 15));
        }
        return tMinC + (tMaxC - tMinC) * g;
    }

    private const ulong FnvOffset = 14695981039346656037UL, FnvPrime = 1099511628211UL;

    private static ulong Mix(ulong hash, uint value)
    {
        for (int i = 0; i < 4; i++)
        {
            hash ^= (byte)(value >> (8 * i));
            hash *= FnvPrime;
        }
        return hash;
    }

    /// <summary>Deux réels de [0, 1[ issus de FNV-1a 64 bits de (stageId, dayNumber, weatherSeed).</summary>
    public static (double U1, double U2) Draw(string stageId, int dayNumber, uint weatherSeed)
    {
        ulong hash = FnvOffset;
        foreach (char c in stageId)
        {
            hash ^= (byte)c;
            hash *= FnvPrime;
            hash ^= (byte)(c >> 8);
            hash *= FnvPrime;
        }
        hash = Mix(Mix(hash, (uint)dayNumber), weatherSeed);
        // Second tirage : finaliseur splitmix64 de la même empreinte.
        ulong z = hash + 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        const double Scale = 1.0 / (1UL << 53);
        return ((hash >> 11) * Scale, (z >> 11) * Scale);
    }

    /// <summary>Préréglage proposé à partir de <paramref name="pRain"/> (rainDays / jours du mois) et du tirage <paramref name="u1"/>.</summary>
    public static WeatherPreset ProposePreset(double pRain, double u1)
    {
        if (u1 < 0.25 * pRain) return WeatherPreset.Constant;
        if (u1 < 0.6 * pRain) return WeatherPreset.SettlingRain;
        if (u1 < pRain) return WeatherPreset.PassingShower;
        return WeatherPreset.Dry;
    }

    /// <summary>Préréglage proposé pour un circuit, un jour et une graine météo.</summary>
    public static WeatherPreset ProposePreset(double pRain, string stageId, int dayNumber, uint weatherSeed)
        => ProposePreset(pRain, Draw(stageId, dayNumber, weatherSeed).U1);

    /// <summary>Facteur F de la brume matinale (1 de hr−1 à hr+1, linéaire jusqu'à 0 à hr+3, 0 ailleurs).</summary>
    public static double MorningFogFactor(double hour, double sunriseHour)
    {
        double d = hour - sunriseHour;
        if (d < -1 || d >= 3) return 0;
        return d <= 1 ? 1 : (3 - d) / 2;
    }

    /// <summary>Jour de brume : u2 &lt; fogDays / jours du mois (contrat-climat.md).</summary>
    public static bool IsFogDay(double fogDaysOfMonth, int daysInMonth, double u2) => u2 < fogDaysOfMonth / daysInMonth;

    /// <summary>Multiplicateur de densité du brouillard : sqrt(β / 0,08) · (1 + 9F).</summary>
    public static double FogScale(double turbidityBeta, double morningFogFactor)
        => Math.Sqrt(turbidityBeta / SkyLightModel.DefaultTurbidity) * (1 + 9 * morningFogFactor);

    /// <summary>heat_haze01 = clamp((T − 18)/17, 0, 1) · SunDisc · clamp(sin e / 0,5, 0, 1).</summary>
    public static double HeatHaze01(double temperatureC, double sunDisc, double sunElevationDeg)
    {
        double heat = Math.Clamp((temperatureC - 18) / 17, 0, 1);
        double sun = Math.Clamp(Math.Sin(sunElevationDeg * Math.PI / 180) / 0.5, 0, 1);
        return heat * sunDisc * sun;
    }
}
