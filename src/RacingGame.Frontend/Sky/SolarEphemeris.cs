namespace RacingGame.Frontend.Sky;

public static class SolarEphemeris
{
    private const double Rad = Math.PI / 180.0;

    /// <summary>Azimut (0 N, 90 E) et élévation apparente, en degrés.</summary>
    public static (double AzimuthDeg, double ElevationDeg) Position(DateTime utc, double latDeg, double lonDeg)
    {
        double jdUt = SkyTime.JulianDay(utc);
        (double ra, double dec) = EquatorialTT(jdUt + SkyTime.DeltaTSeconds / 86400.0);
        (double az, double alt) = SkyTime.Horizontal(ra, dec, jdUt, latDeg, lonDeg);
        return (az, SkyTime.Refracted(alt));
    }

    /// <summary>Ascension droite et déclinaison apparentes (Meeus ch. 25), jd en temps dynamique.</summary>
    internal static (double RaDeg, double DecDeg) EquatorialTT(double jdTt)
    {
        (_, double lambdaApp, double eps, _) = Elements(jdTt);
        double l = lambdaApp * Rad, e = eps * Rad;
        double ra = SkyTime.Normalize360(Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l)) / Rad);
        return (ra, Math.Asin(Math.Sin(e) * Math.Sin(l)) / Rad);
    }

    /// <summary>Longitude vraie, longitude apparente, obliquité corrigée (degrés) et distance (UA), Meeus ch. 25 (faible précision).</summary>
    internal static (double TrueLongitudeDeg, double ApparentLongitudeDeg, double ObliquityDeg, double DistanceAu) Elements(double jdTt)
    {
        double t = (jdTt - 2451545.0) / 36525.0;
        double l0 = 280.46646 + 36000.76983 * t + 0.0003032 * t * t;
        double m = 357.52911 + 35999.05029 * t - 0.0001537 * t * t;
        double mr = m * Rad;
        double c = (1.914602 - 0.004817 * t - 0.000014 * t * t) * Math.Sin(mr) + (0.019993 - 0.000101 * t) * Math.Sin(2 * mr) + 0.000289 * Math.Sin(3 * mr);
        double sun = l0 + c, nu = mr + c * Rad;
        double e = 0.016708634 - 0.000042037 * t - 0.0000001267 * t * t;
        double dist = 1.000001018 * (1 - e * e) / (1 + e * Math.Cos(nu));
        double omega = (125.04 - 1934.136 * t) * Rad;
        double app = sun - 0.00569 - 0.00478 * Math.Sin(omega);
        double eps0 = 23.0 + 26.0 / 60.0 + 21.448 / 3600.0 - 46.8150 / 3600.0 * t - 0.00059 / 3600.0 * t * t + 0.001813 / 3600.0 * t * t * t;
        return (SkyTime.Normalize360(sun), SkyTime.Normalize360(app), eps0 + 0.00256 * Math.Cos(omega), dist);
    }
}
