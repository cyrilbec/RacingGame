using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>The eight reference cases of the chassis impact detector, on synthetic impulses, at 400 and 1 000 Hz.</summary>
internal static class ChassisImpactScenarios
{
    private const float Mass = 1300f;
    private static readonly Vector3 Left = new(0f, -1f, 0f);

    private sealed class Run
    {
        public readonly ChassisImpactDetector Detector = new();
        public readonly List<(double T, SimulationAudioEvent E)> Impacts = new();
        public double FirstScrape = -1, LastScrape = -1;
        public float NormalAtHalf;
        public ChassisScrapeState ScrapeAtHalf;
        public double Time;
        public readonly int Hz;
        public long Tick;
        public Run(int hz) { Hz = hz; }
        public double Dt => 1d / Hz;

        public void Step(float forceN, Vector3 direction, float yaw = 0f, Vector3? velocity = null, bool soil = false)
        {
            Vector3 j = direction * (forceN * (float)Dt);
            ChassisImpactInput input = new(Time, (float)Dt, j, soil, Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw),
                velocity ?? Vector3.Zero, Mass, null);
            if (Detector.Process(in input, 1, ++Tick, out SimulationAudioEvent e)) Impacts.Add((Time, e));
            if (Detector.Scrape.Active)
            {
                if (FirstScrape < 0) FirstScrape = Time;
                LastScrape = Time;
                if (Time >= .5 && NormalAtHalf == 0f) { NormalAtHalf = Detector.Scrape.NormalForceNewtons; ScrapeAtHalf = Detector.Scrape; }
            }
            Time += Dt;
        }

        public void Hold(float forceN, double seconds, Vector3 direction, Vector3? velocity = null)
        {
            int n = (int)Math.Round(seconds * Hz);
            for (int i = 0; i < n; i++) Step(forceN, direction, 0f, velocity);
        }
    }

    public static void Verify()
    {
        foreach (int hz in new[] { 400, 1000 })
        {
            Vector3 v = new(10f, 0f, 0f);
            // 1. 50 kN for 10 ms.
            Run r = new(hz);
            r.Hold(0f, .05, Left); r.Hold(50_000f, .01, Left); r.Hold(0f, .5, Left);
            Require(r.Impacts.Count == 1, $"{hz} Hz cas 1 : {r.Impacts.Count} impacts, 1 attendu.");
            Near(r.Impacts[0].E.Strength, .2099f, 1e-3f, $"{hz} Hz cas 1 force");
            Near(r.Impacts[0].E.Detail.DeltaVMps, .3846f, 1e-3f, $"{hz} Hz cas 1 delta v");
            Require(r.Impacts[0].E.Kind == SimulationAudioEventKind.Impact && r.Impacts[0].E.Detail.Wheel == 255
                && r.Impacts[0].E.Detail.Cause == ImpactCause.Body, $"{hz} Hz cas 1 : type, roue ou cause.");

            // 2. 400 kN for 30 ms.
            r = new(hz);
            r.Hold(0f, .05, Left); r.Hold(400_000f, .03, Left); r.Hold(0f, .5, Left);
            Require(r.Impacts.Count == 1, $"{hz} Hz cas 2 : {r.Impacts.Count} impacts, 1 attendu.");
            Near(r.Impacts[0].E.Strength, .8796f, 1e-3f, $"{hz} Hz cas 2 force");

            // 3. shock then 3 kN scrape for 2 s, then silence.
            r = Case3(hz, v, includeSecond: false, out double stop);
            Require(r.Impacts.Count == 1 && r.Impacts[0].E.Detail.Zone == DamageZone.Left, $"{hz} Hz cas 3 : un impact zone Left attendu ({r.Impacts.Count}).");
            Require(r.FirstScrape >= .09 && r.FirstScrape <= .13, $"{hz} Hz cas 3 : début du frottement à {r.FirstScrape:F3} s.");
            Require(r.LastScrape >= 2.02 - 1.5 / hz && r.LastScrape <= 2.02 + ChassisImpactDetector.QuietSeconds + 1.5 / hz, $"{hz} Hz cas 3 : fin du frottement à {r.LastScrape:F3} s (2,02 à 2,07 attendu).");
            Near(r.ScrapeAtHalf.SlideSpeedMps, 10f, 1e-3f, $"{hz} Hz cas 3 glissement");
            Near(r.NormalAtHalf, 3000f, 50f, $"{hz} Hz cas 3 force normale");
            Require(r.Detector.Scrape.Active == false, $"{hz} Hz cas 3 : frottement encore actif après l'arrêt.");
            Require(r.ScrapeAtHalf.Zone == DamageZone.Left, $"{hz} Hz cas 3 : zone du frottement {r.ScrapeAtHalf.Zone}.");

            // 4. case 3 plus 15 kN for 10 ms at t = 1 s.
            r = Case3(hz, v, includeSecond: true, out _);
            Require(r.Impacts.Count == 2, $"{hz} Hz cas 4 : {r.Impacts.Count} impacts, 2 attendus.");
            Near(r.Impacts[1].E.Strength, .1096f, 1e-3f, $"{hz} Hz cas 4 force du second");

            // 5. 8 kN for 1 s: no impact, scrape.
            r = new(hz);
            r.Hold(8000f, 1.0, Left, v);
            Require(r.Impacts.Count == 0 && r.Detector.Scrape.Active, $"{hz} Hz cas 5 : {r.Impacts.Count} impacts, frottement {r.Detector.Scrape.Active}.");

            // 6. two shocks 0.2 s apart.
            r = new(hz);
            r.Hold(0f, .05, Left); r.Hold(50_000f, .01, Left); r.Hold(0f, .19, Left);
            r.Hold(50_000f, .01, Left); r.Hold(0f, .3, Left);
            Require(r.Impacts.Count == 2, $"{hz} Hz cas 6 : {r.Impacts.Count} impacts, 2 attendus.");

            // 7. zones.
            Require(ZoneOf(hz, MathF.PI / 2, Left) == DamageZone.Front, $"{hz} Hz cas 7 : lacet 90 degrés.");
            Require(ZoneOf(hz, 0f, Left) == DamageZone.Left, $"{hz} Hz cas 7 : lacet 0, vers -y.");
            Require(ZoneOf(hz, 0f, Vector3.Normalize(new(1f, 1f, 0f))) == DamageZone.RearRight, $"{hz} Hz cas 7 : vers (1, 1, 0).");
            Require(ZoneOf(hz, 0f, Vector3.UnitZ, soil: false) == DamageZone.Floor, $"{hz} Hz cas 7 : impulsion vers le haut.");
        }
        Allocations();
    }

    private static Run Case3(int hz, Vector3 v, bool includeSecond, out double stop)
    {
        Run r = new(hz);
        r.Hold(20_000f, .02, Left, v);
        r.Hold(3000f, 2.0, Left, v);
        stop = r.Time;
        // The 15 kN burst replaces the 3 kN of the same 10 ms at t = 1 s: rebuild the sequence.
        if (includeSecond)
        {
            r = new(hz);
            r.Hold(20_000f, .02, Left, v);
            r.Hold(3000f, .98, Left, v);
            r.Hold(15_000f, .01, Left, v);
            r.Hold(3000f, 1.01, Left, v);
        }
        r.Hold(0f, .3, Left, v);
        return r;
    }

    private static DamageZone ZoneOf(int hz, float yaw, Vector3 direction, bool soil = false)
    {
        Run r = new(hz);
        r.Hold(0f, .05, direction);
        for (int i = 0; i < Math.Round(.01 * hz); i++) r.Step(50_000f, direction, yaw, soil: soil);
        for (int i = 0; i < hz / 10; i++) r.Step(0f, direction, yaw, soil: soil);
        Require(r.Impacts.Count == 1, $"zone : {r.Impacts.Count} impacts.");
        return r.Impacts[0].E.Detail.Zone;
    }

    private static void Allocations()
    {
        ChassisImpactDetector detector = new();
        ChassisImpactDetector second = new();
        long[] checksum = new long[2];
        float[] sums = new float[2];
        // warm-up
        Sequence(detector, 1, ref checksum[0], ref sums[0]);
        detector.Reset();
        long before = GC.GetAllocatedBytesForCurrentThread();
        long c0 = 0; float s0 = 0;
        Sequence(detector, 20, ref c0, ref s0);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"Le détecteur a alloué {allocated} octets sur 20 s.");
        long c1 = 0; float s1 = 0;
        Sequence(second, 20, ref c1, ref s1);
        Require(c0 == c1 && s0 == s1 && c0 > 0, $"Deux exécutions différentes ({c0} / {c1}, {s0} / {s1}).");
    }

    private static void Sequence(ChassisImpactDetector d, int seconds, ref long count, ref float sum)
    {
        const int hz = 1000;
        uint seed = 12345;
        for (int i = 0; i < seconds * hz; i++)
        {
            seed = seed * 1664525u + 1013904223u;
            double t = i / (double)hz;
            double phase = t % 1.0;
            float force = phase < .01 ? 60_000f : phase is >= .2 and < .8 ? 2500f + (seed >> 24) * 8f : 0f;
            ChassisImpactInput input = new(t, .001f, new Vector3(0f, -force * .001f, 0f), false, new Vector3(1f, 2f, 0f),
                Quaternion.Identity, new Vector3(8f, 0f, 0f), Mass, null);
            if (d.Process(in input, 1, i, out SimulationAudioEvent e)) { count++; sum += e.Strength + e.Detail.DeltaVMps; }
            if (d.Scrape.Active) sum += d.Scrape.SlideSpeedMps;
        }
    }

    private static void Near(float actual, float expected, float tolerance, string what) =>
        Require(MathF.Abs(actual - expected) <= tolerance, $"{what} : {actual} au lieu de {expected} ± {tolerance}.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
