using System.Diagnostics;
using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.Bench;

/// <summary>
/// Coût du mode en pipeline du monde des IA (plan 139, contrat-pipeline.md, section 4) : 31 IA en peloton sur Sebring, à 1 000 et 2 000 Hz, le mode réseau synchrone
/// séparé (latence de 2 lots) contre le mode en pipeline, en µs par lot du thread de la session (moyenne et 99e centile). Hors des contrôles bloquants : il lit l'horloge.
/// Aucune décision de mise en service par défaut ; AVERT si le 99e centile du pipeline dépasse la période d'un lot ou si un octet est alloué.
/// </summary>
internal static class PipelineBench
{
    private const int WarmUp = 400, Measured = 2000, OpponentCount = 31;

    private readonly record struct Cost(double MeanMicros, double P99Micros, long SessionBytes, long ThreadBytes);

    public static void Run(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int hz)
    {
        Cost synchronous = Measure(configuration, vehicleId, specs, stage, hz, pipeline: false);
        Cost pipelined = Measure(configuration, vehicleId, specs, stage, hz, pipeline: true);
        double period = 1e6 * new SimulationRate(hz).SubStepsPerBatch / hz;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  ~ PIPELINE {hz} Hz, {OpponentCount} IA : synchrone séparé {synchronous.MeanMicros:F1} µs par lot (99e centile {synchronous.P99Micros:F1}), pipeline {pipelined.MeanMicros:F1} µs (99e centile {pipelined.P99Micros:F1}), période du lot {period:F0} µs"));
        Console.WriteLine($"    PIPELINE {hz} Hz : octets alloués sur {Measured} lots, synchrone {synchronous.SessionBytes}, pipeline {pipelined.SessionBytes} (thread du pipeline {pipelined.ThreadBytes})");
        if (synchronous.SessionBytes != 0 || pipelined.SessionBytes != 0 || pipelined.ThreadBytes != 0)
            throw new BenchThresholdException($"{hz} Hz : octets alloués par les lots, synchrone {synchronous.SessionBytes}, pipeline {pipelined.SessionBytes} + {pipelined.ThreadBytes}");
        if (pipelined.P99Micros > period)
            throw new BenchThresholdException(string.Create(CultureInfo.InvariantCulture, $"{hz} Hz : pipeline, 99e centile {pipelined.P99Micros:F1} µs par lot au-delà de la période {period:F0} µs"));
    }

    private static Cost Measure(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int hz, bool pipeline)
    {
        using PipelineScenarios.Composed run = PipelineScenarios.Compose(configuration, vehicleId, specs, stage, hz, OpponentCount, pipeline, race: false, peloton: true);
        var session = run.Session;
        for (int i = 0; i < WarmUp; i++) session.AdvanceBatch(out _);
        PipelinedLocalServer? server = run.Server as PipelinedLocalServer;
        double[] micros = new double[Measured];
        long before = GC.GetAllocatedBytesForCurrentThread(), threadBefore = server?.ThreadAllocatedBytes ?? 0;
        for (int i = 0; i < Measured; i++)
        {
            long start = Stopwatch.GetTimestamp();
            session.AdvanceBatch(out _);
            micros[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        run.Server.WaitIdle();
        long threadBytes = server is null ? 0 : server.ThreadAllocatedBytes - threadBefore;
        double mean = micros.Average();
        Array.Sort(micros);
        return new Cost(mean, micros[(int)(Measured * .99)], bytes, threadBytes);
    }
}
