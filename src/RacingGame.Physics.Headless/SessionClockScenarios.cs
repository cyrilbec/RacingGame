using RacingGame.Frontend.Sky;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : horloge de séance » : cas de référence de docs/plans/90-temps-qui-avance/contrat-horloge-seance.md.
internal static class SessionClockScenarios
{
    // Road Atlanta (valeurs approchées suffisantes : le cas compare deux calculs identiques).
    private const double Latitude = 34.1, Longitude = -83.8, NorthBearing = 0;

    public static void Verify()
    {
        TimeZoneInfo newYork = SiteClock.Zone("America/New_York");

        // 2026-06-21 20:00 EDT, x60, 600 s simulées -> 2026-06-22 06:00 EDT, jour suivant.
        DateTime start = SiteClock.LocalToUtc(new DateOnly(2026, 6, 21), 20 * 60, newYork, out _, out _);
        SessionClock night = new(start, 60, newYork);
        (int day, float minutes, bool dst, int offset) = night.LocalAt(600);
        Require(night.UtcAt(600) == start.AddHours(10), "x60 : 600 s simulées = +10 h UTC");
        Require(day == new DateOnly(2026, 6, 22).DayNumber && minutes == 6 * 60 && dst && offset == -240,
            $"x60 : 2026-06-22 06:00 EDT, jour suivant (jour {day}, {minutes} min, DST {dst}, {offset})");

        // 2026-11-01 01:30 EDT, x10, 360 s : +3 600 s UTC continu, 02:30 locale n'existe pas, 01:30 EST.
        DateTime fallStart = SiteClock.LocalToUtc(new DateOnly(2026, 11, 1), 90, newYork, out bool startDst, out _);
        Require(startDst, "retour d'heure : le départ 01:30 est en heure d'été");
        SessionClock fall = new(fallStart, 10, newYork);
        (int fallDay, float fallMinutes, bool fallDst, int fallOffset) = fall.LocalAt(360);
        Require(fall.UtcAt(360) == fallStart.AddSeconds(3600), "retour d'heure : UTC continu (+3 600 s)");
        Require(fallDay == new DateOnly(2026, 11, 1).DayNumber && fallMinutes == 90 && !fallDst && fallOffset == -300,
            $"retour d'heure : 01:30 EST, Dst faux, -300 (jour {fallDay}, {fallMinutes} min, DST {fallDst}, {fallOffset})");

        // x1, 0 s : instant de départ exact.
        SessionClock plain = new(start, 1, newYork);
        (int plainDay, float plainMinutes, bool plainDst, int plainOffset) = plain.LocalAt(0);
        Require(plain.UtcAt(0) == start && plainDay == new DateOnly(2026, 6, 21).DayNumber && plainMinutes == 20 * 60 && plainDst && plainOffset == -240,
            "x1 à 0 s : instant de départ exact");
        Require(SessionClock.Rates.SequenceEqual([1, 2, 5, 10, 30, 60]), "multiplicateurs du contrat");

        // SkyStepper : republication si écart angulaire >= 0,05 degré ou >= 2 s depuis la dernière publication.
        SkyStepper small = new();
        Require(small.ShouldPublish(100, 30, 0), "SkyStepper : premier appel, vrai");
        Require(!small.ShouldPublish(100.04, 30, 1), "SkyStepper : +0,04 degré à 1 s, faux");
        SkyStepper large = new();
        large.ShouldPublish(100, 30, 0);
        Require(large.ShouldPublish(100.06, 30, 1), "SkyStepper : +0,06 degré à 1 s, vrai");
        SkyStepper slow = new();
        slow.ShouldPublish(100, 30, 0);
        Require(!slow.ShouldPublish(100, 30, 1.9), "SkyStepper : immobile à 1,9 s, faux");
        Require(slow.ShouldPublish(100, 30, 2.1), "SkyStepper : +0 degré à 2,1 s, vrai");

        // Rejeu d'une séance x30 à 600 s : l'en-tête restitue le départ, le multiplicateur et le mode ; direction du soleil identique au bit près.
        WeatherTimeline shower = WeatherPresets.Create(WeatherPreset.PassingShower, 0f, 0, 20);
        ReplayConditions recorded = new(shower, InitialTrackWater.Damp, null, SkyStartUtcTicks: start.Ticks, SkyRate: 30, SkyMode: 1);
        ReplayHeader header = new ReplayHeader { VehicleId = "porsche", StageId = "oval", PhysicsHz = 400 }.With(in recorded);
        ReplayConditions back = ReplayConditionsCodec.Read(header);
        Require(back.SkyMode == 1 && back.SkyRate == 30 && back.SkyStartUtcTicks == start.Ticks, "rejeu : départ, multiplicateur et mode survivent à l'en-tête");
        System.Numerics.Vector3 live = SunDirection(new SessionClock(new DateTime(recorded.SkyStartUtcTicks, DateTimeKind.Utc), recorded.SkyRate, newYork), 600);
        System.Numerics.Vector3 replayed = SunDirection(new SessionClock(new DateTime(back.SkyStartUtcTicks, DateTimeKind.Utc), back.SkyRate, newYork), 600);
        Require(BitConverter.SingleToInt32Bits(live.X) == BitConverter.SingleToInt32Bits(replayed.X)
                && BitConverter.SingleToInt32Bits(live.Y) == BitConverter.SingleToInt32Bits(replayed.Y)
                && BitConverter.SingleToInt32Bits(live.Z) == BitConverter.SingleToInt32Bits(replayed.Z),
            "rejeu x30 à 600 s : Sky.SunDirection identique au bit près");

        // Ancien fichier : aucun champ de ciel, mode 0 (Actuel).
        ReplayHeader old = new() { VehicleId = "porsche", StageId = "oval", PhysicsHz = 400 };
        Require(ReplayConditionsCodec.Read(old).SkyMode == 0, "ancien fichier de rejeu : Sky.Mode = 0");
    }

    private static System.Numerics.Vector3 SunDirection(SessionClock clock, double simulatedSeconds)
    {
        (double azimuth, double elevation) = SolarEphemeris.Position(clock.UtcAt(simulatedSeconds), Latitude, Longitude);
        return SkyGeometry.WorldDirection(azimuth, elevation, NorthBearing);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"horloge de séance : {message}");
    }
}
