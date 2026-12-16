using RacingGame.Physics;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Sky;
using RacingGame.Host;
using RacingGame.Session;

namespace RacingGame.Host.Tests;

// Contrôle « vue du ciel » : bloc FrameView.Sky (version 18) publié par SkyPublisher, mode Actuel et mode Date (Road Atlanta, site absent).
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
        Require(actual.MoonDirection == Vector3.Zero && actual.MoonDisc == 0f && actual.MoonIlluminanceRel == 0f && actual.MoonColor == Vector3.Zero
            && actual.StarVisibility == 0f && actual.CelestialRotation == Quaternion.Identity && actual.EmissiveScale == 1f && actual.TrackLightsOn == 0,
            "vue du ciel : mode 0, champs de nuit du contrat (lune nulle, étoiles 0, émissifs 1, rotation identité)");

        // Road Atlanta, 2026-06-21 13:30 locale : direction du soleil égale à la hauteur de l'éphéméride.
        TimeSettings noon = new(HostTimeMode.Date, DayNumber(2026, 6, 21), 13 * 60 + 30);
        SkyView dated = Publish(new SkyPublisher(), site, noon);
        DateTime utc = SiteClock.LocalToUtc(DateOnly.FromDayNumber(noon.DayNumber), noon.LocalMinutes, SiteClock.Zone(site!.Value.TimeZoneId), out _, out _);
        (_, double elevation) = SolarEphemeris.Position(utc, site.Value.LatitudeDeg, site.Value.LongitudeDeg);
        Require(dated.Mode == 1, "vue du ciel : mode Date, Mode = 1");
        Require(Math.Abs(dated.SunDirection.Z - Math.Sin(elevation * Math.PI / 180.0)) < 1e-5, $"vue du ciel : SunDirection.Z = sin(élévation) ({dated.SunDirection.Z:F6})");
        Require(Math.Abs(dated.SunDirection.Length() - 1f) < 1e-5f, "vue du ciel : SunDirection unitaire");
        Require(dated.SunDisc == 1f, "vue du ciel : disque du soleil à 13 h 30 en juin");

        // Nuit (Road Atlanta, 2026-06-21 01:30 locale, soleil vers −30°) : phares allumés, émissifs compressés, lune et étoiles publiées.
        TimeSettings midnight = new(HostTimeMode.Date, DayNumber(2026, 6, 21), 90);
        SkyView night = Publish(new SkyPublisher(), site, midnight);
        Require(Math.Asin(night.SunDirection.Z) * 180 / Math.PI < -25, $"vue du ciel : nuit, soleil sous −25° ({Math.Asin(night.SunDirection.Z) * 180 / Math.PI:F1})");
        Require(night.EmissiveScale < 1f && night.EmissiveScale > 0f, $"vue du ciel : nuit, EmissiveScale < 1 ({night.EmissiveScale})");
        Require(night.TrackLightsOn == 1 && night.StarVisibility > 0f && night.CelestialRotation != Quaternion.Identity, "vue du ciel : nuit, éclairage du circuit, étoiles et rotation céleste");
        Require(Math.Abs(night.MoonDirection.Length() - 1f) < 1e-4f && night.ExposureOffsetEv < -5f, "vue du ciel : nuit, lune unitaire et exposition de nuit");
        float expectedSurface = NightSkyModel.MoonSurfaceRel(night.SunDirection, night.MoonDirection, night.MoonDisc, night.MoonIlluminanceRel);
        Require(night.MoonSurfaceRel == expectedSurface && (night.MoonDisc > 0f ? night.MoonSurfaceRel >= night.MoonIlluminanceRel : night.MoonSurfaceRel == 0f),
            $"vue du ciel : nuit, MoonSurfaceRel publié par l'hôte ({night.MoonSurfaceRel:G4}, éclairement {night.MoonIlluminanceRel:G4})");
        Require(actual.MoonSurfaceRel == 0f, "vue du ciel : mode 0, MoonSurfaceRel nul");
        // Pleine lune (soleil opposé) : surface = éclairement / f(0) = éclairement ; lune couchée : 0.
        Vector3 up = Vector3.UnitZ;
        Require(Math.Abs(NightSkyModel.MoonSurfaceRel(-up, up, 1f, 2e-4f) - 2e-4f / (float)NightSkyModel.PhaseFactor(0)) < 1e-9f, "vue du ciel : pleine lune, MoonSurfaceRel = éclairement / f(0)");
        Require(NightSkyModel.MoonSurfaceRel(-up, up, 0f, 2e-4f) == 0f && NightSkyModel.MoonSurfaceRel(-up, Vector3.Zero, 1f, 2e-4f) == 0f, "vue du ciel : lune couchée, MoonSurfaceRel nul");
        Require(NightSkyModel.MoonSurfaceRel(Vector3.UnitX, Vector3.UnitY, 1f, 2e-4f) > 2e-4f * 1.5f, "vue du ciel : quartier, éclat de surface relevé par la loi de phase");
        LampsPublisher lamps = new();
        FrameView lit = new() { Sky = night };
        PublishLamps(lamps, ref lit, 0);
        Require((lit.Lamps.PlayerFlags & (LampsView.Headlights | LampsView.Tail | LampsView.RealLight)) == (LampsView.Headlights | LampsView.Tail | LampsView.RealLight)
            && (lit.Lamps.PlayerFlags & LampsView.Brake) == 0, "vue du ciel : nuit, phares, feux arrière et source réelle du joueur");
        FrameView day = new() { Sky = dated };
        PublishLamps(lamps, ref day, 0);
        Require((day.Lamps.PlayerFlags & (LampsView.Headlights | LampsView.Tail)) == 0, "vue du ciel : plein jour, phares éteints");
        FrameView current = new() { Sky = actual };
        PublishLamps(lamps, ref current, 0);
        Require((current.Lamps.PlayerFlags & LampsView.Headlights) == 0, "vue du ciel : mode 0, phares éteints par temps sec");
        lamps.Configure(HostHeadlightsMode.Always, 8);
        FrameView forced = new() { Sky = dated };
        PublishLamps(lamps, ref forced, 0);
        Require((forced.Lamps.PlayerFlags & LampsView.Headlights) != 0, "vue du ciel : phares « Toujours » de jour");
        lamps.Configure(HostHeadlightsMode.Never, 8);
        FrameView never = new() { Sky = night };
        PublishLamps(lamps, ref never, 0);
        Require((never.Lamps.PlayerFlags & LampsView.Headlights) == 0, "vue du ciel : phares « Jamais » de nuit");

        // Adversaires classés par distance à la caméra : le bit 4 va aux N plus proches (ici 2 sur 5), le stop vient de l'adversaire.
        lamps.Configure(HostHeadlightsMode.Auto, 2);
        float[] distances = [50, 10, 30, 5, 80];
        FrameView field = new() { Sky = night };
        PublishLamps(lamps, ref field, 5, distances, brakingIndex: 4);
        bool[] real = [.. Enumerable.Range(0, 5).Select(i => (field.Lamps.OpponentFlags[i] & LampsView.RealLight) != 0)];
        Require(real.SequenceEqual([false, true, false, true, false]), $"vue du ciel : bit 4 sur les 2 plus proches ({string.Join(",", real)})");
        Require(Enumerable.Range(0, 5).All(i => (field.Lamps.OpponentFlags[i] & LampsView.Headlights) != 0), "vue du ciel : nuit, phares de tous les adversaires");
        Require((field.Lamps.OpponentFlags[4] & LampsView.Brake) != 0 && (field.Lamps.OpponentFlags[0] & LampsView.Brake) == 0, "vue du ciel : stop d'un adversaire d'après BrakeLightOn");
        lamps.Configure(HostHeadlightsMode.Auto, 0);
        FrameView none0 = new() { Sky = night };
        PublishLamps(lamps, ref none0, 5, distances, brakingIndex: -1);
        Require(Enumerable.Range(0, 5).All(i => (none0.Lamps.OpponentFlags[i] & LampsView.RealLight) == 0), "vue du ciel : 0 lumière d'adversaire");

        // Spéciale sans site.json en mode Date : mode Actuel.
        SiteInfo? absent = SiteData.Load(store, "spéciale_inexistante");
        Require(absent is null, "vue du ciel : site absent, null");
        SkyView fallback = Publish(new SkyPublisher(), absent, noon);
        Require(fallback.Mode == 0 && fallback.SunDirection == Vector3.Zero && fallback.SunDisc == 1f, "vue du ciel : site absent en mode Date, mode 0");

        VerifySeasons(store, site);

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

    /// <summary>Bloc FrameView.Season (version 20) : mode 0, Road Atlanta le 15 janvier et le 15 octobre, jour local inchangé = pas de recalcul.</summary>
    private static void VerifySeasons(DirectoryContentStore store, SiteInfo? site)
    {
        IReadOnlyList<string> ids = SeasonData.LoadSpeciesIds(store);
        IReadOnlyDictionary<string, SpeciesPhenology>? phenology = SeasonData.LoadPhenology(store);
        SiteSeasonInfo? season = SeasonData.LoadSiteSeason(store, "road_atlanta");
        int tulip = ids.ToList().IndexOf("tulip_poplar"), sweetgum = ids.ToList().IndexOf("sweetgum");
        Require(phenology is not null && tulip >= 0 && sweetgum >= 0 && season is not null, "vue des saisons : phenology.json, species.json et site.json de Road Atlanta lisibles");

        // Mode 0 (ciel Actuel) : valeurs du contrat.
        SeasonView today = PublishSeason(site, season, ids, phenology, new TimeSettings(HostTimeMode.Current, DayNumber(2026, 6, 21), 13 * 60 + 30), true);
        bool leaves = true, others = true;
        for (int i = 0; i < SeasonView.MaxSpecies; i++)
        {
            leaves &= today.Leaf[i] == 255;
            others &= today.Autumn[i] == 0 && today.Bloom[i] == 0 && today.SpringFlush[i] == 0;
        }
        Require(today.Mode == 0 && today.GrassGreen01 == 1f && leaves && others, "vue des saisons : mode 0, Leaf 255, autres 0, herbe 1");
        SeasonView off = PublishSeason(site, season, ids, phenology, new TimeSettings(HostTimeMode.Date, DayNumber(2026, 1, 15), 13 * 60 + 30), false);
        Require(off.Mode == 0 && off.Leaf[tulip] == 255, "vue des saisons : effet coupé ou « Feuillage actuel », mode 0 même en mode Date");

        SeasonView winter = PublishSeason(site, season, ids, phenology, new TimeSettings(HostTimeMode.Date, DayNumber(2026, 1, 15), 13 * 60 + 30), true);
        Require(winter.Mode == 1 && winter.Leaf[tulip] == 0 && winter.GrassGreen01 < 0.3f,
            $"vue des saisons : 15 janvier, tulipier sans feuille ({winter.Leaf[tulip]}), herbe < 0,3 ({winter.GrassGreen01:F2})");
        SeasonView autumn = PublishSeason(site, season, ids, phenology, new TimeSettings(HostTimeMode.Date, DayNumber(2026, 10, 25), 13 * 60 + 30), true);
        Require(autumn.Mode == 1 && autumn.Autumn[sweetgum] > 0, $"vue des saisons : 25 octobre, liquidambar (début des couleurs au jour 290) en couleurs d'automne ({autumn.Autumn[sweetgum]})");

        // Une fois par jour local : même jour, même bloc ; zéro allocation.
        SkyPublisher sky = new();
        SeasonPublisher publisher = new();
        TimeSettings date = new(HostTimeMode.Date, DayNumber(2026, 10, 25), 13 * 60 + 30);
        sky.Configure(site, date);
        publisher.Configure(site, season, ids, phenology, true);
        publisher.DayNumberSource = () => sky.LocalDayNumber;
        FrameView view = new();
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        sky.Publish(in context, ref view);
        publisher.Publish(in context, ref view);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) publisher.Publish(in context, ref view);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0 && view.Season.Autumn[sweetgum] == autumn.Autumn[sweetgum], $"vue des saisons : bloc constant dans la journée, zéro allocation ({allocated} octets sur 1000)");
    }

    private static SeasonView PublishSeason(SiteInfo? site, SiteSeasonInfo? season, IReadOnlyList<string> ids,
        IReadOnlyDictionary<string, SpeciesPhenology>? phenology, TimeSettings time, bool enabled)
    {
        SkyPublisher sky = new();
        sky.Configure(site, time);
        SeasonPublisher publisher = new();
        publisher.Configure(site, season, ids, phenology, enabled);
        publisher.DayNumberSource = () => sky.LocalDayNumber;
        FrameView view = new();
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        sky.Publish(in context, ref view);
        publisher.Publish(in context, ref view);
        return view.Season;
    }

    private static void PublishLamps(LampsPublisher publisher, ref FrameView view, int count, float[]? distances = null, int brakingIndex = -1)
    {
        view.OpponentCount = (byte)count;
        OpponentStates states = default;
        for (int i = 0; i < count; i++)
        {
            view.Opponents[i].Body.Position = new Vector3(distances![i], 0, 0);
            states[i] = new OpponentState { BrakeLightOn = i == brakingIndex };
        }
        PublishedStep latest = new() { Opponents = states, OpponentCount = (byte)count };
        PublishedStep none = default;
        FrameContext context = new(in none, in latest, 1f, 1d / 60d, new EngineCoordinates(EngineAxes.Godot), false, 1f, in view);
        publisher.Publish(in context, ref view);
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
