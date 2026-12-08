namespace RacingGame.Frontend.Sky;

public static class LunarEphemeris
{
    private const double Rad = Math.PI / 180.0;

    // Table 47.A (|Σl| >= 0,01° ou |Σr| >= 500 km) : D, M, M', F, Σl (1e-6 deg), Σr (1e-3 km).
    private static readonly (sbyte D, sbyte M, sbyte Mp, sbyte F, int L, int R)[] LongitudeTerms =
    [
        (0, 0, 1, 0, 6288774, -20905355), (2, 0, -1, 0, 1274027, -3699111), (2, 0, 0, 0, 658314, -2955968), (0, 0, 2, 0, 213618, -569925),
        (0, 1, 0, 0, -185116, 0), (0, 0, 0, 2, -114332, 0), (2, 0, -2, 0, 58793, 0), (2, -1, -1, 0, 57066, 0),
        (2, 0, 1, 0, 53322, 0), (2, -1, 0, 0, 45758, 0), (0, 1, -1, 0, -40923, 0), (1, 0, 0, 0, -34720, 0),
        (0, 1, 1, 0, -30383, 0), (2, 0, 0, -2, 15327, 0), (0, 0, 1, 2, -12528, 0), (0, 0, 1, -2, 10980, 0),
        (4, 0, -1, 0, 10675, 0), (0, 0, 3, 0, 10034, 0),
    ];

    // Table 47.B (|Σb| >= 0,01°) : D, M, M', F, Σb (1e-6 deg).
    private static readonly (sbyte D, sbyte M, sbyte Mp, sbyte F, int B)[] LatitudeTerms =
    [
        (0, 0, 0, 1, 5128122), (0, 0, 1, 1, 280602), (0, 0, 1, -1, 277693), (2, 0, 0, -1, 173237),
        (2, 0, -1, 1, 55413), (2, 0, -1, -1, 46271), (2, 0, 0, 1, 32573), (0, 0, 2, 1, 17198),
    ];

    public static (double AzimuthDeg, double ElevationDeg, double DistanceKm) Position(DateTime utc, double latDeg, double lonDeg)
    {
        double jdUt = SkyTime.JulianDay(utc), jdTt = jdUt + SkyTime.DeltaTSeconds / 86400.0;
        (double lambda, double beta, double dist) = EclipticTT(jdTt);
        double t = (jdTt - 2451545.0) / 36525.0;
        // Nutation (termes principaux, Meeus ch. 22) : longitude apparente et obliquité vraie.
        double omega = (125.04452 - 1934.136261 * t) * Rad;
        double ls = (280.4665 + 36000.7698 * t) * Rad, lm = (218.3165 + 481267.8813 * t) * Rad;
        double dPsi = (-17.20 * Math.Sin(omega) - 1.32 * Math.Sin(2 * ls) - 0.23 * Math.Sin(2 * lm) + 0.21 * Math.Sin(2 * omega)) / 3600.0;
        double dEps = (9.20 * Math.Cos(omega) + 0.57 * Math.Cos(2 * ls) + 0.10 * Math.Cos(2 * lm) - 0.09 * Math.Cos(2 * omega)) / 3600.0;
        double eps0 = 23.0 + 26.0 / 60.0 + 21.448 / 3600.0 - 46.8150 / 3600.0 * t;
        double l = (lambda + dPsi) * Rad, b = beta * Rad, e = (eps0 + dEps) * Rad;
        double ra = SkyTime.Normalize360(Math.Atan2(Math.Sin(l) * Math.Cos(e) - Math.Tan(b) * Math.Sin(e), Math.Cos(l)) / Rad);
        double dec = Math.Asin(Math.Sin(b) * Math.Cos(e) + Math.Cos(b) * Math.Sin(e) * Math.Sin(l)) / Rad;
        (double az, double alt) = SkyTime.Horizontal(ra, dec, jdUt, latDeg, lonDeg);
        alt -= Math.Asin(6378.14 / dist) / Rad * Math.Cos(alt * Rad);
        return (az, SkyTime.Refracted(alt), dist);
    }

    public static (double PhaseAngleDeg, double IlluminatedFraction) Phase(DateTime utc)
        => PhaseTT(SkyTime.JulianDay(utc) + SkyTime.DeltaTSeconds / 86400.0);

    /// <summary>Longitude, latitude écliptiques (degrés) et distance (km), jd en temps dynamique (Meeus ch. 47).</summary>
    internal static (double LambdaDeg, double BetaDeg, double DistanceKm) EclipticTT(double jdTt)
    {
        double t = (jdTt - 2451545.0) / 36525.0, t2 = t * t, t3 = t2 * t, t4 = t3 * t;
        double lp = 218.3164477 + 481267.88123421 * t - 0.0015786 * t2 + t3 / 538841.0 - t4 / 65194000.0;
        double d = (297.8501921 + 445267.1114034 * t - 0.0018819 * t2 + t3 / 545868.0 - t4 / 113065000.0) * Rad;
        double m = (357.5291092 + 35999.0502909 * t - 0.0001536 * t2 + t3 / 24490000.0) * Rad;
        double mp = (134.9633964 + 477198.8675055 * t + 0.0087414 * t2 + t3 / 69699.0 - t4 / 14712000.0) * Rad;
        double f = (93.2720950 + 483202.0175233 * t - 0.0036539 * t2 - t3 / 3526000.0 + t4 / 863310000.0) * Rad;
        double e = 1 - 0.002516 * t - 0.0000074 * t2;

        double sumL = 0, sumR = 0, sumB = 0;
        foreach ((sbyte D, sbyte M, sbyte Mp, sbyte F, int L, int R) in LongitudeTerms)
        {
            double arg = D * d + M * m + Mp * mp + F * f, w = M == 0 ? 1 : M is 1 or -1 ? e : e * e;
            sumL += L * w * Math.Sin(arg);
            sumR += R * w * Math.Cos(arg);
        }
        foreach ((sbyte D, sbyte M, sbyte Mp, sbyte F, int B) in LatitudeTerms)
        {
            double arg = D * d + M * m + Mp * mp + F * f, w = M == 0 ? 1 : M is 1 or -1 ? e : e * e;
            sumB += B * w * Math.Sin(arg);
        }
        return (SkyTime.Normalize360(lp + sumL / 1e6), sumB / 1e6, 385000.56 + sumR / 1000.0);
    }

    /// <summary>Phase (Meeus 48), jd en temps dynamique.</summary>
    internal static (double PhaseAngleDeg, double IlluminatedFraction) PhaseTT(double jdTt)
    {
        (double lambda, double beta, double dist) = EclipticTT(jdTt);
        (double sunLongitude, _, _, double sunAu) = SolarEphemeris.Elements(jdTt);
        double sunKm = sunAu * 149597870.7;
        double psi = Math.Acos(Math.Clamp(Math.Cos(beta * Rad) * Math.Cos((lambda - sunLongitude) * Rad), -1, 1));
        double i = Math.Atan2(sunKm * Math.Sin(psi), dist - sunKm * Math.Cos(psi));
        return (i / Rad, (1 + Math.Cos(i)) / 2);
    }
}
