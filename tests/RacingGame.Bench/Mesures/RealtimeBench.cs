using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Bench;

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

    public static void TracksidePilot(VehicleSpecs specs, StageSetup stage, int hz, bool loaded, string? stageId = null)
    {
        using PhysicsSession session = TracksidePilotScenarios.Create(specs, stage, hz, loaded, out VehicleSpawn spawn, throttle: loaded ? 1f : .6f); // pleins gaz : à 60 % le panneau est touché à la limite de sa rupture
        RealtimePhysicsLoop loop = new(session, spawn);
        loop.Start();
        RealtimeLoopMetrics metrics;
        try { Thread.Sleep(TimeSpan.FromSeconds(4)); metrics = loop.Metrics; }
        finally { if (!loop.Stop(Timeout)) throw new InvalidOperationException("Arrêt du banc Sebring impossible."); }
        if (loaded && stageId is null)
        {
            int panel = session.MobileObjectIds.IndexOf("sebring-board-590");
            int cone = session.MobileObjectIds.IndexOf("sebring-cone-490");
            if (!session.MobileObjects[panel].Broken || session.MobileObjects[cone].PositionMeters.X <= 6)
                throw new InvalidOperationException("Le panneau doit casser et le plot doit se déplacer.");
        }
        if (stageId is not null)
            Console.WriteLine(FormattableString.Invariant($"  ~ circuit {stageId} : {session.MobileObjectIds.Length} mobiles, {(loaded ? "actifs" : "endormis")} {metrics.AverageCalculationMs * 1000 / (hz / 1000):F2} µs/pas"));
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

    /// <summary>
    /// Banc du peloton (C2) : joueur GT3 R à 1 000 Hz en temps réel avec 31 adversaires IA des quatre voitures sur Sebring, sec puis
    /// pluie et gomme, en série puis à 2 travailleurs. 1 000 pas/s à ±1 %, p99 du retard ≤ 1,0 ms, 0 lot abandonné, 0 octet alloué.
    /// </summary>
    public static void Peloton(string packagesDirectory, StageSetup sebring, string? contentDirectory = null)
    {
        List<string> failures = [];
        foreach (bool wet in new[] { false, true })
            foreach (int workers in new[] { 0, 2 })
            {
                string label = $"31 {(contentDirectory is null ? "livrés" : "de AiRoster")}, {(wet ? "pluie et gomme" : "sec")}, {(workers == 0 ? "série" : "2 travailleurs")}";
                ComposedSession composed = ParcGrilleMixte.ComposePack(packagesDirectory, sebring, 1000, workers, wet, contentDirectory);
                RealtimePhysicsLoop loop = new(composed.Session, composed.Spawn);
                loop.Start();
                RealtimeLoopMetrics metrics;
                try { Thread.Sleep(TimeSpan.FromSeconds(5)); metrics = loop.Metrics; }
                finally { bool stopped = loop.Stop(Timeout); composed.Session.Dispose(); if (!stopped) throw new InvalidOperationException("Arrêt du banc du peloton impossible."); }
                Console.WriteLine(FormattableString.Invariant(
                    $"  ~ peloton JIT, {label} : {metrics.AchievedHz:F1} pas/s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, p99 {metrics.P99LatenessMs:F2} ms, abandons {metrics.DroppedBatches}, octets {metrics.AllocatedBytes}, fenêtre complète {metrics.WindowComplete}"));
                if (!metrics.WindowComplete) failures.Add($"{label} : fenêtre de cadence incomplète");
                if (metrics.AchievedHz is < 990d or > 1010d) failures.Add($"{label} : {metrics.AchievedHz:F1} pas/s hors de 990 à 1 010");
                if (metrics.P99LatenessMs > 1.0f) failures.Add($"{label} : p99 du retard {metrics.P99LatenessMs:F2} ms > 1,0");
                if (metrics.DroppedBatches != 0) failures.Add($"{label} : {metrics.DroppedBatches} lot(s) abandonné(s)");
                if (metrics.AllocatedBytes != 0) failures.Add($"{label} : {metrics.AllocatedBytes} octet(s) alloué(s)");
            }
        Console.WriteLine($"  ~ machine : {System.Runtime.InteropServices.RuntimeInformation.OSDescription}, {Environment.ProcessorCount} processeurs logiques, {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
        Require(failures.Count == 0, string.Join(" ; ", failures));
    }

    /// <summary>Banc barrières (plan 114) : cadence 2 000 Hz temps réel du circuit avec ses barrières, et coût moyen de AdvanceTireBarriers (µs par pas) à l'arrêt puis en roulant.</summary>
    public static void TireBarrierCost(VehicleSpecs specs, StageSetup stage, string stageId, int hz)
    {
        foreach ((string label, float throttle) in new[] { ("à l'arrêt", 0f), ("en roulant", .6f) })
        {
            using PhysicsSession session = TracksidePilotScenarios.Create(specs, stage, hz, true, out VehicleSpawn spawn, throttle);
            session.MeasureTireBarrierCost = true;
            RealtimePhysicsLoop loop = new(session, spawn);
            loop.Start();
            RealtimeLoopMetrics metrics;
            try { Thread.Sleep(TimeSpan.FromSeconds(4)); metrics = loop.Metrics; }
            finally { if (!loop.Stop(Timeout)) throw new InvalidOperationException("Arrêt du banc barrières impossible."); }
            double microseconds = session.TireBarrierSteps == 0 ? 0 : session.TireBarrierTicks * 1_000_000.0 / System.Diagnostics.Stopwatch.Frequency / session.TireBarrierSteps;
            Console.WriteLine(FormattableString.Invariant($"  ~ {stageId} {label} : {stage.TireBarriers.Length} barrières, {microseconds:F2} µs/pas AdvanceTireBarriers, {metrics.AchievedHz:F1} pas/s, abandons {metrics.DroppedBatches}, octets {metrics.AllocatedBytes}"));
            if (!(metrics.AchievedHz is >= 1990d and <= 2010d)) throw new BenchThresholdException($"{stageId} {label} : cadence {metrics.AchievedHz:F1} pas/s hors de 1 990 à 2 010 (AVERT)");
            Require(metrics.DroppedBatches == 0 && metrics.AllocatedBytes == 0 && metrics.WindowComplete, $"{stageId} {label} : lots abandonnés, allocations ou fenêtre incomplète");
        }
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
