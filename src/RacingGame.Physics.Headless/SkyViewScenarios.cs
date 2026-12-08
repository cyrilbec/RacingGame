using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Sky;
using RacingGame.Host;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

// Contrôle « vue du ciel » : bloc FrameView.Sky (version 17) publié par SkyPublisher, mode Actuel et mode Date (Road Atlanta, site absent).
internal static class SkyViewScenarios
{
    public static void Verify(string stagesDirectory)
    {
        DirectoryContentStore store = new(Path.GetDirectoryName(Path.GetFullPath(stagesDirectory))!);
        SiteInfo? site = SiteData.Load(store, "road_atlanta");
        Require(site is not null, "vue du ciel : site.json de Road Atlanta lisible");

        // Mode Actuel : valeurs « mode 0 » du contrat, même avec un site présent.
        SkyView actual = Publish(new SkyPublisher(), site, new TimeSettings(HostTimeMode.Current, DayNumber(2026, 6, 21), 13 * 60 + 30));
        Require(actual.Mode == 0 && actual.SunDirection == Vector3.Zero && actual.SunDisc == 1f && actual.SunTransmittance == Vector3.One
            && actual.SkyIlluminanceRel == 1f && actual.ExposureOffsetEv == 0f, "vue du ciel : mode Actuel, valeurs « mode 0 »");

        // Road Atlanta, 2026-06-21 13:30 locale : direction du soleil égale à la hauteur de l'éphéméride.
        TimeSettings noon = new(HostTimeMode.Date, DayNumber(2026, 6, 21), 13 * 60 + 30);
        SkyView dated = Publish(new SkyPublisher(), site, noon);
        DateTime utc = SiteClock.LocalToUtc(DateOnly.FromDayNumber(noon.DayNumber), noon.LocalMinutes, SiteClock.Zone(site!.Value.TimeZoneId), out _, out _);
        (_, double elevation) = SolarEphemeris.Position(utc, site.Value.LatitudeDeg, site.Value.LongitudeDeg);
        Require(dated.Mode == 1, "vue du ciel : mode Date, Mode = 1");
        Require(Math.Abs(dated.SunDirection.Z - Math.Sin(elevation * Math.PI / 180.0)) < 1e-5, $"vue du ciel : SunDirection.Z = sin(élévation) ({dated.SunDirection.Z:F6})");
        Require(Math.Abs(dated.SunDirection.Length() - 1f) < 1e-5f, "vue du ciel : SunDirection unitaire");
        Require(dated.SunDisc == 1f, "vue du ciel : disque du soleil à 13 h 30 en juin");

        // Spéciale sans site.json en mode Date : mode Actuel.
        SiteInfo? absent = SiteData.Load(store, "spéciale_inexistante");
        Require(absent is null, "vue du ciel : site absent, null");
        SkyView fallback = Publish(new SkyPublisher(), absent, noon);
        Require(fallback.Mode == 0 && fallback.SunDirection == Vector3.Zero && fallback.SunDisc == 1f, "vue du ciel : site absent en mode Date, mode 0");

        // Zéro allocation par publication (après échauffement).
        SkyPublisher publisher = new();
        publisher.Configure(site, noon);
        FrameView view = new();
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        publisher.Publish(in context, ref view);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) publisher.Publish(in context, ref view);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"vue du ciel : zéro allocation par publication ({allocated} octets sur 1000)");
    }

    private static SkyView Publish(SkyPublisher publisher, SiteInfo? site, TimeSettings time)
    {
        publisher.Configure(site, time);
        FrameView view = new();
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        publisher.Publish(in context, ref view);
        return view.Sky;
    }

    private static int DayNumber(int year, int month, int day) => new DateOnly(year, month, day).DayNumber;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
