namespace RacingGame.Frontend.Sky;

internal static class SkyTime
{
    public const double DeltaTSeconds = 69.0;

    /// <summary>Jour julien (Meeus 7.1) du calendrier lu tel quel (UTC ou TT selon l'appelant).</summary>
    public static double JulianDay(DateTime date)
    {
        int y = date.Year, m = date.Month;
        if (m <= 2) { y--; m += 12; }
        int a = y / 100, b = 2 - a + a / 4;
        double day = date.Day + date.TimeOfDay.TotalDays;
        return Math.Floor(365.25 * (y + 4716)) + Math.Floor(30.6001 * (m + 1)) + day + b - 1524.5;
    }

    /// <summary>Temps sidéral moyen de Greenwich en degrés (Meeus 12.4), jd en UT.</summary>
    public static double GmstDegrees(double jdUt)
    {
        double t = (jdUt - 2451545.0) / 36525.0;
        double theta = 280.46061837 + 360.98564736629 * (jdUt - 2451545.0) + 0.000387933 * t * t - t * t * t / 38710000.0;
        return Normalize360(theta);
    }

    public static double Normalize360(double deg)
    {
        deg %= 360.0;
        return deg < 0 ? deg + 360.0 : deg;
    }

    /// <summary>Coordonnées équatoriales vers azimut (0 N, 90 E) et élévation apparente (Meeus 13.5, 13.6, 16.4).</summary>
    public static (double AzimuthDeg, double ElevationDeg) Horizontal(double raDeg, double decDeg, double jdUt, double latDeg, double lonDeg)
    {
        const double R = Math.PI / 180.0;
        double h = (GmstDegrees(jdUt) + lonDeg - raDeg) * R, phi = latDeg * R, dec = decDeg * R;
        double az = Math.Atan2(Math.Sin(h), Math.Cos(h) * Math.Sin(phi) - Math.Tan(dec) * Math.Cos(phi)) / R + 180.0;
        double alt = Math.Asin(Math.Sin(phi) * Math.Sin(dec) + Math.Cos(phi) * Math.Cos(dec) * Math.Cos(h)) / R;
        return (Normalize360(az), alt);
    }

    /// <summary>Réfraction de Sæmundsson (Meeus 16.4), appliquée pour une élévation vraie &gt; −1°.</summary>
    public static double Refracted(double trueElevationDeg)
    {
        if (trueElevationDeg <= -1.0) return trueElevationDeg;
        double r = 1.02 / Math.Tan((trueElevationDeg + 10.3 / (trueElevationDeg + 5.11)) * Math.PI / 180.0);
        return trueElevationDeg + r / 60.0;
    }
}
