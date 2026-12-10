using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Banc : cadence et retard tenus par la boucle en temps réel ; verdict propre à la machine (--bench).</summary>
internal static class RealtimeBench
{
    private static readonly TimeSpan Timeout = HeadlessEnvironment.Guard;

    public static void TireBarrierCadence(VehicleSpecs specs, int hz)
    {
        FlatTrack surface = new(SurfaceType.TarmacDry);
        VehicleSimulator solver = new(new SimulationSetup(specs, surface));
        VehicleSpawn spawn = new(new(0, 0, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        using PhysicsSession session = new(solver, new TireCommands(), rate: new(hz));
        session.ConfigureTireBarriers([TireBarrierScenarios.Definition(spawn.PositionMeters + 3 * Vector3.UnitX, "bench")]);
        RealtimePhysicsLoop loop = new(session, spawn);
        loop.Start();
        RealtimeLoopMetrics metrics;
        try { Thread.Sleep(TimeSpan.FromSeconds(4)); metrics = loop.Metrics; }
        finally { if (!loop.Stop(Timeout)) throw new InvalidOperationException("Arrêt du banc pneus impossible."); }
        Require(metrics.WindowComplete, "Fenêtre de cadence incomplète.");
        Require(metrics.DroppedBatches == 0 && metrics.AllocatedBytes == 0, "Lots abandonnés ou allocations.");
        Require(hz == 1000 ? metrics.P99LatenessMs <= 1 : metrics.AchievedHz is >= 1990 and <= 2010, "Seuil de cadence existant non tenu.");
        if (session.TireBarrierCompressions[0] <= 0) throw new InvalidOperationException("Le banc doit maintenir la barrière chargée.");
        Console.WriteLine(FormattableString.Invariant($"  ~ pneus {hz} Hz : {metrics.AchievedHz:F1} pas/s, coût {metrics.AverageCalculationMs * 1000 / (hz / 1000):F2} µs/pas, p99 {metrics.P99LatenessMs:F1} ms, abandons {metrics.DroppedBatches}, allocations {metrics.AllocatedBytes}, compression {session.TireBarrierCompressions[0]:F3} m"));
    }

    private sealed class TireCommands : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { RequestedGear = 1, Throttle = .6f };
    }

    public static void TracksidePilot(VehicleSpecs specs, StageSetup stage, int hz, bool loaded)
    {
        using PhysicsSession session = TracksidePilotScenarios.Create(specs, stage, hz, loaded, out VehicleSpawn spawn);
        RealtimePhysicsLoop loop = new(session, spawn);
        loop.Start();
        RealtimeLoopMetrics metrics;
        try { Thread.Sleep(TimeSpan.FromSeconds(4)); metrics = loop.Metrics; }
        finally { if (!loop.Stop(Timeout)) throw new InvalidOperationException("Arrêt du banc Sebring impossible."); }
        if (loaded)
        {
            int panel = session.MobileObjectIds.IndexOf("sebring-board-590");
            int cone = session.MobileObjectIds.IndexOf("sebring-cone-490");
            if (!session.MobileObjects[panel].Broken || session.MobileObjects[cone].PositionMeters.X <= 6)
                throw new InvalidOperationException("Le panneau doit casser et le plot doit se déplacer.");
        }
        Console.WriteLine(FormattableString.Invariant($"  ~ {metrics.AchievedHz:F1} Hz, {metrics.AverageCalculationMs * 1000 / (hz / 1000):F2} µs/pas, p99 {metrics.P99LatenessMs:F1} ms, abandons {metrics.DroppedBatches}, allocations {metrics.AllocatedBytes}"));
        Require(metrics.WindowComplete && metrics.AllocatedBytes == 0 && metrics.DroppedBatches == 0
            && (hz == 1000 ? metrics.P99LatenessMs <= 1 : metrics.AchievedHz is >= 1990 and <= 2010), "Seuil de cadence existant non tenu.");
    }

    /// <summary>Boucle seule à 1 000 Hz : p99 du retard et lots abandonnés.</summary>
    public static void WorstCaseLateness(in VehicleSpecs specs)
    {
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
        RealtimePhysicsLoop loop = new(new PhysicsSession(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry))), new RealtimeLoopScenarios.FixedCommands(), rate: new SimulationRate(1000)), spawn);
        loop.Start();
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(3));
            RealtimeLoopMetrics metrics = loop.Metrics;
            Console.WriteLine($"  ~ 1 000 Hz : p99 {metrics.P99LatenessMs:F1} ms, max {metrics.MaxLatenessMs:F3} ms, abandonnés {metrics.DroppedBatches}, octets {metrics.AllocatedBytes}");
            Require(metrics.P99LatenessMs <= 1.0f, $"p99 du retard {metrics.P99LatenessMs:F1} ms (attendu <= 1,0)");
            Require(metrics.DroppedBatches == 0, $"{metrics.DroppedBatches} lots abandonnés (attendu 0)");
            // Même exigence de 0 octet que le contrôle bloquant sur la minuterie réelle (RealtimeAllocationScenarios.RealDeadlineWaiter).
            Require(metrics.AllocatedBytes == 0, $"le thread de simulation alloue {metrics.AllocatedBytes} octets par fenêtre (attendu 0)");
        }
        finally { loop.Stop(TimeSpan.FromSeconds(2)); }
    }

    /// <summary>Banc : cadence tenue en temps réel à 2 000 Hz (1 990 à 2 010 pas/s, aucun lot abandonné) ; verdict propre à la machine.</summary>
    public static void Physics2000HzRealtime(VehicleSpecs specs)
    {
        SimulationRate rate = new(2000);
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        RealtimeLoopMetrics metrics = RealtimeLoopScenarios.Measure2000Hz(solver, specs, rate, TimeProvider.System,
            () => Thread.Sleep(TimeSpan.FromSeconds(2.15)), () => { });
        Console.WriteLine($"  ~ 2 000 Hz temps réel : {metrics.AchievedHz:F0} pas/s, lots {metrics.AchievedBatchHz:F0}/s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, abandonnés {metrics.DroppedBatches}, rattrapés {metrics.CatchUpBatches}");
        Require(metrics.AchievedHz is >= 1990d and <= 2010d, $"cadence attendue 1 990 à 2 000 pas/s, mesurée {metrics.AchievedHz:F1}");
        Require(metrics.DroppedBatches == 0, $"aucun lot abandonné attendu ({metrics.DroppedBatches})");
    }

    public static void MeasureRealTimeRates(VehicleSpecs specs)
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            SimulationRate rate = new(hz);
            FlatTrack track = new(SurfaceType.TarmacDry);
            VehicleSimulator solver = new(new SimulationSetup(specs, track));
            IDriverCommandSource commands = new RealtimeLoopScenarios.FixedCommands();
            float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
            VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
            RealtimePhysicsLoop loop = new(new PhysicsSession(solver, commands, rate: rate), spawn);
            loop.Start();
            try
            {
                Thread.Sleep(TimeSpan.FromSeconds(1.5));
                RealtimeLoopMetrics metrics = loop.Metrics;
                Require(metrics.Samples > 0, $"aucune métrique temps réel à {hz} Hz");
                Console.WriteLine($"  ~ cadence temps réel {hz} Hz : {metrics.AchievedHz:F0} pas/s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, échéances tardives {metrics.LateDeadlines}, retard moyen/max {metrics.AverageLatenessMs:F3}/{metrics.MaxLatenessMs:F3} ms");
            }
            finally { if (!loop.Stop(Timeout)) throw new InvalidOperationException($"arrêt invalide après mesure à {hz} Hz"); }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new BenchThresholdException(message);
    }
}
