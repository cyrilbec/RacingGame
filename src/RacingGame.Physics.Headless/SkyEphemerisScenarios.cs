using System.Numerics;
using RacingGame.Frontend.Sky;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : éphéméride » : temps sidéral, soleil, lune, phase, directions monde (contrat-ephemeride.md).
internal static class SkyEphemerisScenarios
{
    // Daytona et Sebring : coordonnées de leur site.json.
    private const double DaytonaLat = 29.18471, DaytonaLon = -81.06984, SebringLat = 27.45218, SebringLon = -81.35186;

    public static void Verify()
    {
        VerifyTime();
        VerifyMoon();
        VerifySunPeaks();
        VerifyDirections();
    }

    private static DateTime Utc(int y, int mo, int d, int h = 0, int mi = 0, int s = 0) => new(y, mo, d, h, mi, s, DateTimeKind.Utc);

    private static void VerifyTime()
    {
        // Meeus, exemple 12.a : GMST de 1987-04-10 0 h UT = 13 h 10 min 46,3668 s.
        double gmstSeconds = SkyTime.GmstDegrees(SkyTime.JulianDay(Utc(1987, 4, 10))) / 15.0 * 3600.0;
        Require(Math.Abs(gmstSeconds - (13 * 3600 + 10 * 60 + 46.3668)) < 0.1, $"éphéméride : GMST 1987-04-10, {gmstSeconds:F4} s");

        // Meeus, exemple 25.a : soleil du 1992-10-13 0 h TT, déclinaison -7,78507°.
        (_, double dec) = SolarEphemeris.EquatorialTT(SkyTime.JulianDay(Utc(1992, 10, 13)));
        Require(Math.Abs(dec - -7.78507) < 0.01, $"éphéméride : soleil 25.a, déclinaison {dec:F5}");
    }

    private static void VerifyMoon()
    {
        // Meeus, exemple 47.a : lune du 1992-04-12 0 h TT.
        double jd = SkyTime.JulianDay(Utc(1992, 4, 12));
        (double lambda, double beta, double distance) = LunarEphemeris.EclipticTT(jd);
        Require(Math.Abs(lambda - 133.162655) < 0.05, $"éphéméride : lune 47.a, λ {lambda:F6}");
        Require(Math.Abs(beta - -3.229126) < 0.05, $"éphéméride : lune 47.a, β {beta:F6}");
        Require(Math.Abs(distance - 368409.7) < 300, $"éphéméride : lune 47.a, Δ {distance:F1}");

        // Meeus, exemple 48.a : k = 0,6786.
        (_, double k) = LunarEphemeris.PhaseTT(jd);
        Require(Math.Abs(k - 0.6786) < 0.005, $"éphéméride : phase 48.a, k {k:F4}");

        // Meeus, exemple 49.a : nouvelle lune = conjonction en longitude le 1977-02-18 03:37:40 TT (JDE 2443192.65118, seul résultat publié).
        // La latitude lunaire y vaut +4,2° : l'élongation reste 4,2°, donc k = 0,00137 (Meeus 48.2-48.4), valeur calculée ici et non publiée.
        double jdNew = SkyTime.JulianDay(Utc(1977, 2, 18, 3, 37, 40));
        (double lambdaNew, _, _) = LunarEphemeris.EclipticTT(jdNew);
        double dLambda = Math.Abs(lambdaNew - SolarEphemeris.Elements(jdNew).TrueLongitudeDeg);
        Require(dLambda < 0.1, $"éphéméride : nouvelle lune 49.a, écart de longitude {dLambda:F4}");
        (_, double kNew) = LunarEphemeris.PhaseTT(jdNew);
        Require(Math.Abs(kNew - 0.00137) < 1e-4, $"éphéméride : nouvelle lune 49.a, k {kNew:F5}");

        // Pleine lune de l'éclipse du 2026-03-03 11:33 UTC (contrat-ephemeride).
        (_, double kFull) = LunarEphemeris.Phase(Utc(2026, 3, 3, 11, 33));
        Require(kFull > 0.995, $"éphéméride : pleine lune 2026-03-03, k {kFull:F5}");
    }

    private static void VerifySunPeaks()
    {
        // Daytona, 21 juin 2026 : culmination (contrat-ephemeride).
        TimeZoneInfo newYork = SiteClock.Zone("America/New_York");
        DateOnly june21 = new(2026, 6, 21);
        double max = double.MinValue;
        for (int minute = 12 * 60; minute <= 15 * 60; minute++)
            max = Math.Max(max, Elevation(june21, minute, newYork, DaytonaLat, DaytonaLon));
        Require(Math.Abs(max - 84.25) < 0.15, $"éphéméride : Daytona 21 juin, culmination {max:F3}°");

        // Lever : première minute locale à élévation apparente >= 0, entre 06:20 et 06:35 EDT.
        int rise = -1;
        for (int minute = 5 * 60; minute <= 8 * 60 && rise < 0; minute++)
            if (Elevation(june21, minute, newYork, DaytonaLat, DaytonaLon) >= 0) rise = minute;
        Require(rise >= 6 * 60 + 20 && rise <= 6 * 60 + 35, $"éphéméride : Daytona 21 juin, lever à la minute {rise}");

        // Sebring, 21 décembre 2026 : maximum de la journée (À RECALIBRER : valeur d'Imola, 22,2°, remplacée par la mesure de l'éphéméride à Sebring).
        TimeZoneInfo newYorkWinter = SiteClock.Zone("America/New_York");
        DateOnly dec21 = new(2026, 12, 21);
        double winter = double.MinValue;
        for (int minute = 0; minute < 24 * 60; minute++)
            winter = Math.Max(winter, Elevation(dec21, minute, newYorkWinter, SebringLat, SebringLon));
        Require(Math.Abs(winter - 39.2) < 0.15, $"éphéméride : Sebring 21 déc., maximum {winter:F3}°");
    }

    private static double Elevation(DateOnly date, int minute, TimeZoneInfo zone, double lat, double lon)
    {
        DateTime utc = SiteClock.LocalToUtc(date, minute, zone, out _, out _);
        return SolarEphemeris.Position(utc, lat, lon).ElevationDeg;
    }

    private static void VerifyDirections()
    {
        // contrat-site.md : b = a -> +X ; b = a - 90 -> +Y ; zénith -> +Z.
        Require(Near(SkyGeometry.WorldDirection(90, 0, 90), new Vector3(1, 0, 0)), "éphéméride : WorldDirection(90, 0, 90) = +X");
        Require(Near(SkyGeometry.WorldDirection(0, 0, 90), new Vector3(0, 1, 0)), "éphéméride : WorldDirection(0, 0, 90) = +Y");
        foreach (double a in new[] { 0.0, 35.86, 200.0 })
            Require(Near(SkyGeometry.WorldDirection(123, 90, a), new Vector3(0, 0, 1)), $"éphéméride : zénith = +Z (a = {a})");
    }

    private static bool Near(Vector3 a, Vector3 b) => (a - b).Length() < 1e-6f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
