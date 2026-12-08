using RacingGame.Frontend.Content;
using RacingGame.Frontend.Sky;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : horloge du site » : heure locale vers UTC (heure d'été, trou, répétition) et lecture de site.json.
internal static class SiteClockScenarios
{
    public static void Verify(string stagesDirectory)
    {
        // contrat-ephemeride : tableau « LocalToUtc ».
        Case("America/New_York", new DateOnly(2026, 3, 8), 2 * 60 + 30, new DateTime(2026, 3, 8, 7, 30, 0), true, -240); // trou : +60 min
        Case("America/New_York", new DateOnly(2026, 11, 1), 1 * 60 + 30, new DateTime(2026, 11, 1, 5, 30, 0), true, -240); // ambiguë : heure d'été
        Case("Europe/Rome", new DateOnly(2026, 3, 29), 2 * 60 + 30, new DateTime(2026, 3, 29, 1, 30, 0), true, 120);
        Case("America/Los_Angeles", new DateOnly(2026, 1, 15), 12 * 60, new DateTime(2026, 1, 15, 20, 0, 0), false, -480);

        bool unknown = false;
        try { SiteClock.Zone("Mars/Olympus"); } catch (Exception) { unknown = true; }
        Require(unknown, "horloge : fuseau inconnu, exception");

        // site.json de Daytona (prompt 01) lu par SiteData.Load ; spéciale sans site : null.
        DirectoryContentStore store = new(Path.GetDirectoryName(Path.GetFullPath(stagesDirectory))!);
        SiteInfo? site = SiteData.Load(store, "daytona");
        Require(site is { TimeZoneId: "America/New_York" } s && Math.Abs(s.LatitudeDeg - 29.18471) < 1e-5 && Math.Abs(s.NorthBearingOfXDeg - 35.86) < 1e-6,
            "horloge : site.json de Daytona");
        Require(SiteData.Load(store, "spéciale_inexistante") is null, "horloge : site absent, null");
    }

    private static void Case(string zoneId, DateOnly date, int localMinutes, DateTime expectedUtc, bool dst, int offsetMinutes)
    {
        DateTime utc = SiteClock.LocalToUtc(date, localMinutes, SiteClock.Zone(zoneId), out bool daylight, out int offset);
        Require(utc == expectedUtc && daylight == dst && offset == offsetMinutes,
            $"horloge : {zoneId} {date:yyyy-MM-dd} {localMinutes / 60:00}:{localMinutes % 60:00} -> {utc:HH:mm} UTC, DST {daylight}, {offset}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
