using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Corps de banc de l'étude bord de piste : horloge murale et attente, séparés des contrôles bloquants de <see cref="TracksideStudy"/>.</summary>
internal static class TracksideBench
{
    public static void Benchmark(VehicleSpecs specs, StageSetup stage, int hz, int count, bool prototype)
    {
        VehicleSpawn spawn = stage.GetSpawn(specs, out _);
        VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        Vector3[] positions = new Vector3[count];
        for (int i = 0; i < count; i++)
            positions[i] = spawn.PositionMeters + new Vector3(3 + 0.4f * i, 2, 0);
        TracksideStudy.World world = new(positions, new Vector3(25, 0, 0));
        IDriverCommandSource source = prototype ? new TracksideStudy.StudyDriver(world, [solver]) : new AdversairesScenarios.ConstantDriver(default);
        using PhysicsSession session = new(solver, source, rate: new(hz));
        RealtimePhysicsLoop loop = new(session, spawn);
        loop.Start();
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(3.2));
            RealtimeLoopMetrics m = loop.Metrics;
            if (!m.WindowComplete) throw new InvalidOperationException("Fenêtre de cadence incomplète.");
            Console.WriteLine(FormattableString.Invariant(
                $"  {m.AchievedHz:F1} Hz, {m.AverageCalculationMs * 1000 / (hz / 1000):F2} µs/pas, max {m.MaxCalculationMs:F3} ms/lot, p99 {m.P99LatenessMs:F1} ms, abandons {m.DroppedBatches}, {m.AllocatedBytes} octets"));
            if (prototype && world.ActiveCount != count)
                throw new InvalidOperationException($"Charge active finale {world.ActiveCount}/{count}.");
            if (m.DroppedBatches != 0 || (hz == 1000 && (m.P99LatenessMs > 1 || m.AllocatedBytes != 0))
                || (hz == 2000 && m.AchievedHz is < 1990 or > 2010))
                throw new BenchThresholdException($"Cadence {m.AchievedHz:F1} Hz, p99 {m.P99LatenessMs:F1} ms, abandons {m.DroppedBatches}, {m.AllocatedBytes} octets.");
        }
        finally
        {
            if (!loop.Stop(HeadlessEnvironment.Guard)) throw new InvalidOperationException("Arrêt du banc impossible.");
        }
    }

    public static void ImpactCost(VehicleSpecs stock, StageSetup stage, int hz)
    {
        VehicleSpecs specs = TracksideStudy.Instrument(stock);
        const int windows = 9;
        double[] wall = new double[windows], tire = new double[windows];
        for (int i = -2; i < windows; i++)
        {
            for (int order = 0; order < 2; order++)
            {
                bool soft = ((i + order) & 1) != 0;
                TracksideStudy.ImpactAgainst(specs, stage, 35, soft, hz, out long ticks, Stopwatch.GetTimestamp);
                if (i >= 0) (soft ? tire : wall)[i] = ticks * 1_000_000d / Stopwatch.Frequency / (hz / 20);
            }
        }
        Array.Sort(wall);
        Array.Sort(tire);
        Console.WriteLine($"  médiane de {windows} chocs, premiers 50 ms : mur {wall[windows / 2]:F2} µs/pas, pneus {tire[windows / 2]:F2} µs/pas");
    }
}
