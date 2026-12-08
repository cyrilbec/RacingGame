using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>The five reference cases of the wheel impact detector, on synthetic suspension telemetry, at 400 and 1 000 Hz.</summary>
internal static class WheelImpactScenarios
{
    private const float Travel = .12f, Engagement = .102f;

    private sealed class Run
    {
        public readonly WheelImpactDetector Detector;
        public readonly SimulationAudioEventQueue Queue = new(1024);
        public readonly List<(double T, SimulationAudioEvent E)> Events = new();
        public readonly int Hz;
        public double Time;
        public long Tick;
        public Run(int hz)
        {
            Hz = hz;
            float[] travel = [Travel, Travel, Travel, Travel], engagement = [Engagement, Engagement, Engagement, Engagement];
            Detector = new WheelImpactDetector(travel, engagement);
        }
        public double Dt => 1d / Hz;

        public void Step(float c, float v, bool contact = true, SurfaceType surface = SurfaceType.TarmacDry, int wheel = 0)
        {
            PhysicsTelemetry telemetry = default;
            WheelTelemetry w = new(contact, surface, 0f, 0f, 0f, 0f, 0f, c, 0f, 0f, 0f) { SuspensionSpeedMps = v };
            switch (wheel)
            {
                case 0: telemetry.FrontLeft = w; break;
                case 1: telemetry.FrontRight = w; break;
                case 2: telemetry.RearLeft = w; break;
                default: telemetry.RearRight = w; break;
            }
            Detector.Process(Time, in telemetry, 1, ++Tick, Queue);
            while (Queue.TryRead(out SimulationAudioEvent e)) Events.Add((Time, e));
            Time += Dt;
        }

        public void Hold(double seconds, float c, float v, bool contact = true, SurfaceType surface = SurfaceType.TarmacDry)
        {
            int n = (int)Math.Round(seconds * Hz);
            for (int i = 0; i < n; i++) Step(c, v, contact, surface);
        }
    }

    public static void Verify()
    {
        foreach (int hz in new[] { 400, 1000 })
        {
            // 1. Bump stop reached by a ramp, then held.
            Run r = new(hz);
            double dt = r.Dt;
            for (int i = 0; i < hz / 10; i++) r.Step(.05f, 0f);
            double t0 = r.Time;
            for (double t = 0; t < 1d; t += dt)
            {
                float c = (float)Math.Min(.05 + .6 * t, .115);
                r.Step(c, c < .115f ? .6f : 0f);
            }
            Require(r.Events.Count == 1, $"{hz} Hz cas 1 : {r.Events.Count} événements, 1 attendu.");
            Near(r.Events[0].E.Strength, .4f, 1e-4f, $"{hz} Hz cas 1 force");
            Require(r.Events[0].E.Kind == SimulationAudioEventKind.WheelImpact && r.Events[0].E.Detail.Cause == ImpactCause.BumpStop
                && r.Events[0].E.Detail.Wheel == 0 && r.Events[0].E.Detail.Zone == DamageZone.Floor, $"{hz} Hz cas 1 : type, roue ou cause.");

            // 2. Oscillation across the threshold: the refractory keeps one in two.
            r = new Run(hz);
            for (double t = .05; t < 1.05 - 1e-9; t += r.Dt)
            {
                float c = (float)(.102 + .01 * Math.Sin(2 * Math.PI * 10 * t));
                float v = (float)(.1 * 2 * Math.PI * Math.Cos(2 * Math.PI * 10 * t));
                r.Time = t;
                r.Step(c, v);
            }
            Require(r.Events.Count == 5, $"{hz} Hz cas 2 : {r.Events.Count} événements, 5 attendus.");
            foreach (var (_, e) in r.Events)
                Near(e.Strength, .4189f, 6e-3f, $"{hz} Hz cas 2 force");

            // 3. Landing after 0.2 s in the air; 0.05 s is too short.
            r = new Run(hz);
            r.Hold(.1, .03f, 0f); r.Hold(.2, 0f, 0f, contact: false); r.Step(.03f, 1.2f); r.Hold(.3, .03f, 0f);
            Require(r.Events.Count == 1 && r.Events[0].E.Detail.Cause == ImpactCause.Landing, $"{hz} Hz cas 3 : {r.Events.Count} événements.");
            Near(r.Events[0].E.Strength, .6f, 1e-4f, $"{hz} Hz cas 3 force");
            r = new Run(hz);
            r.Hold(.1, .03f, 0f); r.Hold(.05, 0f, 0f, contact: false); r.Step(.03f, 1.2f); r.Hold(.3, .03f, 0f);
            Require(r.Events.Count == 0, $"{hz} Hz cas 3 : {r.Events.Count} événement après 0,05 s en l'air.");

            // 4. Kerb entry, then 1 s on the kerb with oscillating speed.
            r = new Run(hz);
            r.Hold(.1, .03f, 0f); r.Step(.03f, .6f, surface: SurfaceType.Curb);
            Require(r.Events.Count == 1 && r.Events[0].E.Detail.Cause == ImpactCause.KerbStrike, $"{hz} Hz cas 4 : {r.Events.Count} événements.");
            Near(r.Events[0].E.Strength, .35f, 1e-4f, $"{hz} Hz cas 4 force");
            for (int i = 0; i < hz; i++) r.Step(.03f, i % 2 == 0 ? .6f : -.6f, surface: SurfaceType.Curb);
            Require(r.Events.Count == 1, $"{hz} Hz cas 4 : {r.Events.Count} événements après 1 s sur le vibreur.");
        }
        Allocations();
    }

    private static void Allocations()
    {
        Run first = new(1000), second = new(1000);
        Sequence(first, 1);
        Run warm = first;
        warm.Detector.Reset(); warm.Events.Clear(); warm.Events.Capacity = 100_000;
        long before = GC.GetAllocatedBytesForCurrentThread();
        Sequence(warm, 20);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        // Events.Add may grow the list: measure the detector alone below.
        int count = warm.Events.Count;
        Sequence(second, 20);
        Require(count > 0 && count == second.Events.Count, $"Deux exécutions différentes ({count} / {second.Events.Count}).");
        for (int i = 0; i < count; i++)
            Require(warm.Events[i].E == second.Events[i].E && warm.Events[i].T == second.Events[i].T, $"Événement {i} différent entre deux exécutions.");
        Require(allocated == 0, $"Le détecteur a alloué {allocated} octets sur 20 s.");
    }

    private static void Sequence(Run r, int seconds)
    {
        uint seed = 777;
        PhysicsTelemetry telemetry = default;
        for (int i = 0; i < seconds * r.Hz; i++)
        {
            seed = seed * 1664525u + 1013904223u;
            double phase = i / (double)r.Hz % 2d;
            bool air = phase is >= .5 and < .7;
            SurfaceType surface = phase is >= 1.2 and < 1.6 ? SurfaceType.Curb : SurfaceType.TarmacDry;
            float c = .05f + (seed >> 24) / 255f * .07f + (phase < .3 ? .0f : .01f);
            float v = ((int)(seed >> 20 & 0xFF) - 100) / 80f;
            for (int w = 0; w < 4; w++)
            {
                WheelTelemetry wt = new(!air || w == 3, surface, 0f, 0f, 0f, 0f, 0f, c + w * .003f, 0f, 0f, 0f) { SuspensionSpeedMps = v };
                switch (w)
                {
                    case 0: telemetry.FrontLeft = wt; break;
                    case 1: telemetry.FrontRight = wt; break;
                    case 2: telemetry.RearLeft = wt; break;
                    default: telemetry.RearRight = wt; break;
                }
            }
            r.Detector.Process(i / (double)r.Hz, in telemetry, 1, i, r.Queue);
            while (r.Queue.TryRead(out SimulationAudioEvent e)) r.Events.Add((i / (double)r.Hz, e));
        }
    }

    private static void Near(float actual, float expected, float tolerance, string what) =>
        Require(MathF.Abs(actual - expected) <= tolerance, $"{what} : {actual} au lieu de {expected} ± {tolerance}.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
