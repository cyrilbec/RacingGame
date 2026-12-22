using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using RacingGame.Harness;
using RacingGame.Session.Hosting;
using RacingGame.Tests.Support;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Bench;

/// <summary>
/// Coût de la perception et de la course des IA (plan 142, contrat-scenarios.md, B1) : 31 IA de <see cref="AiRoster"/> en peloton sur Sebring, course de 3 tours mesurée après l'extinction
/// des feux, avec <see cref="AiRoster.Avoidance"/> vrai (disposition « vue ») contre faux (même grille, comme « course » du plan 143), à 1 000 et 2 000 Hz.
/// Sortie : µs par lot (moyenne, 99e centile), part d'un cœur. AVERT si un octet est alloué ou si le 99e centile de « vue » dépasse la période d'un lot. Aucune tolérance élargie.
/// </summary>
internal static class VueGrilleBench
{
    private const int WarmUp = 400, Measured = 2000, OpponentCount = 31;
    private const string StageId = "sebring", VehicleId = "porsche_992_gt3_cup";

    private readonly record struct Cost(double MeanMicros, double P99Micros, long Bytes);

    private static AiLineSource? _lines;

    private static AiLineSource Lines() => _lines ??= new AiLineSource(
        relative => { string path = Path.Combine(TestPaths.Content, relative.Replace('/', Path.DirectorySeparatorChar)); return File.Exists(path) ? path : null; },
        Path.Combine(Path.GetTempPath(), "rg-ia-banc-vue-" + Environment.ProcessId.ToString()));

    public static void Run(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, int hz)
    {
        Cost without = Measure(configuration, specs, stage, hz, avoidance: false);
        Cost with = Measure(configuration, specs, stage, hz, avoidance: true);
        double period = 1e6 * new SimulationRate(hz).SubStepsPerBatch / hz;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  ~ VUE {hz} Hz, {OpponentCount} IA : sans vue {without.MeanMicros:F1} µs par lot (p99 {without.P99Micros:F1}, {100 * without.MeanMicros / period:F1} % d'un cœur), avec vue {with.MeanMicros:F1} µs (p99 {with.P99Micros:F1}, {100 * with.MeanMicros / period:F1} % d'un cœur), période {period:F0} µs"));
        Console.WriteLine($"    VUE {hz} Hz : octets alloués sur {Measured} lots, sans vue {without.Bytes}, avec vue {with.Bytes}");
        if (with.Bytes != 0 || without.Bytes != 0)
            throw new BenchThresholdException($"AVERT {hz} Hz : octets alloués par les lots, sans vue {without.Bytes}, avec vue {with.Bytes}");
        if (with.P99Micros > period)
            throw new BenchThresholdException(string.Create(CultureInfo.InvariantCulture, $"AVERT {hz} Hz : avec vue, 99e centile {with.P99Micros:F1} µs par lot au-delà de la période {period:F0} µs"));
    }

    private static Cost Measure(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, int hz, bool avoidance)
    {
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        RoadAlignment road = stage.Course.Road;
        float playerStation = road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station;
        OpponentRequest[] opponents = new OpponentRequest[OpponentCount];
        AiRosterCar[] cars = new AiRosterCar[OpponentCount];
        for (int i = 0; i < OpponentCount; i++)
        {
            VehicleSpawn spawn = ParallelismeScenarios.OnRoad(stage, player, playerStation + 40f + 8f * (i / 2), i % 2 == 0 ? -1.5f : 1.5f);
            opponents[i] = new OpponentRequest(configuration, specs, spawn, null);
            cars[i] = new AiRosterCar(VehicleId, specs, configuration);
        }
        Func<int, IDriverCommandSource> roster = new AiRoster(Lines(), AiRoster.DefaultLevel) { Avoidance = avoidance }.Factory(stage, StageId, cars);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(VehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: new AiDriver(in specs, line, capability, .8f), RubberLevel: 1f, Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: roster, RaceLaps: 3));
        using PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);
        // Comme « course » : l'échauffement va jusqu'à 1 s après l'extinction des feux (S = 7 s).
        int warm = (int)(8.0 * hz / session.Rate.SubStepsPerBatch);
        for (int i = 0; i < Math.Max(warm, WarmUp); i++) session.AdvanceBatch(out _);
        double[] micros = new double[Measured];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Measured; i++)
        {
            long start = Stopwatch.GetTimestamp();
            session.AdvanceBatch(out _);
            micros[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        double mean = micros.Average();
        Array.Sort(micros);
        return new Cost(mean, micros[(int)(Measured * .99)], bytes);
    }
}
