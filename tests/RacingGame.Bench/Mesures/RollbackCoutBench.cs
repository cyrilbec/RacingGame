using System.Diagnostics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Tests.Support;

namespace RacingGame.Bench;

/// <summary>
/// Plan 137, prompt 01 : coût du rollback (mesure 4 de la fiche de cadrage). Sebring, GT3 R, sec, sans adversaire, 1 000 Hz, pilote IA du joueur.
/// Sauvegarde et restauration du solveur seul et de la session, puis re-simulation de D pas après un <c>LoadState</c> : c = temps total / D en µs par pas.
/// Mesure sans seuil de durée ; seul le zéro allocation des boucles 1 et 3 est bloquant.
/// </summary>
internal static class RollbackCoutBench
{
    private const int Hz = 1000, WarmupSteps = 2000, Repeats = 20;
    private const double BatchMicroseconds = 1000, CircuitLoad1000 = 584.5, CircuitLoad2000 = 696.1;
    private static readonly int[] Depths = [50, 100, 150];

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("rollback : " + message);
    }

    public static void Cout(string packagesDirectory, StageSetup sebring)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(packagesDirectory, TestVehicles.ReferenceId, "vehicle.json")).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        RacingLine line = RacingLine.Constant(new DrivableCorridor(sebring), 0);
        IDriverCommandSource driver = new AiDriver(in specs, line, AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs), .8f);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, sebring, new SimulationRate(Hz), DriverOverride: driver));
        PhysicsSession session = composed.Session;
        VehicleSimulator solver = composed.Solver as VehicleSimulator ?? throw new InvalidOperationException("Le solveur du joueur n'est pas un VehicleSimulator.");
        session.Reset(composed.Spawn);
        for (int step = 0; step < WarmupSteps; step++) session.Advance();

        // 1. Solveur seul.
        int solverSize = solver.StateSizeBytes;
        byte[] solverBuffer = new byte[solverSize];
        (double solverSaveMedian, double solverSaveMax) = Measure(() => solver.SaveState(solverBuffer), "solveur SaveState");
        (double solverLoadMedian, double solverLoadMax) = Measure(() => solver.LoadState(solverBuffer), "solveur LoadState");

        // 2. Session complète.
        int sessionSize = session.StateSizeBytes;
        byte[] sessionBuffer = new byte[sessionSize];
        (double sessionSaveMedian, double sessionSaveMax) = MeasureFree(() => session.SaveState(sessionBuffer));
        (double sessionLoadMedian, double sessionLoadMax) = MeasureFree(() => session.LoadState(sessionBuffer));

        Console.WriteLine(FormattableString.Invariant(
            $"  ~ rollback état : solveur {solverSize} o, session {sessionSize} o ; solveur save {solverSaveMedian:F1}/{solverSaveMax:F1} µs, load {solverLoadMedian:F1}/{solverLoadMax:F1} µs ; session save {sessionSaveMedian:F1}/{sessionSaveMax:F1} µs, load {sessionLoadMedian:F1}/{sessionLoadMax:F1} µs (médiane/max sur {Repeats})"));

        // 3. Re-simulation.
        session.SaveState(sessionBuffer);
        double[] costs = new double[Depths.Length];
        for (int index = 0; index < Depths.Length; index++)
        {
            int depth = Depths[index];
            double[] totals = new double[Repeats];
            long allocated = 0;
            session.LoadState(sessionBuffer);
            for (int step = 0; step < depth; step++) session.Advance();
            for (int repeat = 0; repeat < Repeats; repeat++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                session.LoadState(sessionBuffer);
                for (int step = 0; step < depth; step++) session.Advance();
                totals[repeat] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Array.Sort(totals);
            double median = totals[Repeats / 2], max = totals[^1];
            costs[index] = median / depth;
            Console.WriteLine(FormattableString.Invariant(
                $"  ~ rollback re-simulation D = {depth} : total {median:F0}/{max:F0} µs (médiane/max), c = {costs[index]:F2} µs par pas ; allocation {allocated} o"));
            Require(allocated == 0, $"re-simulation D = {depth} : {allocated} octet(s) alloué(s)");
        }
        session.Dispose();

        double c = costs[1];
        foreach ((int hz, double load) in new[] { (1000, CircuitLoad1000), (2000, CircuitLoad2000) })
        {
            double free = BatchMicroseconds - load;
            Console.WriteLine(FormattableString.Invariant($"  ~ rollback {hz} Hz : temps libre du lot {free:F1} µs, Dimm = {(int)Math.Floor(free / c)} pas (c = {c:F2} µs)"));
        }
        foreach (int depth in new[] { 100, 150 })
        {
            double cost = costs[Array.IndexOf(Depths, depth)];
            Console.WriteLine(FormattableString.Invariant($"  ~ rollback étalé : k({depth}) = {(int)Math.Ceiling(cost * depth / (BatchMicroseconds - cost))} lots (c = {cost:F2} µs)"));
        }
    }

    // Médiane et maximum en µs sur 20 répétitions ; zéro allocation exigé.
    private static (double Median, double Max) Measure(Action action, string label)
    {
        double[] times = new double[Repeats];
        action(); // la première exécution compile et ne compte pas
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int repeat = 0; repeat < Repeats; repeat++)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            times[repeat] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"{label} : {allocated} octet(s) alloué(s)");
        Array.Sort(times);
        return (times[Repeats / 2], times[^1]);
    }

    private static (double Median, double Max) MeasureFree(Action action)
    {
        double[] times = new double[Repeats];
        action();
        for (int repeat = 0; repeat < Repeats; repeat++)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            times[repeat] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        Array.Sort(times);
        return (times[Repeats / 2], times[^1]);
    }
}
