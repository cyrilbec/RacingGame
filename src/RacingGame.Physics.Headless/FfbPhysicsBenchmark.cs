using System.Diagnostics;
using System.Globalization;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class FfbPhysicsBenchmark
{
    /// <summary>Measures the solver at 400 Hz (reference) and 2 000 Hz (two steps per 1 ms batch).</summary>
    public static void Run(in VehicleSpecs specs, StageSetup stage)
    {
        Run(in specs, stage, PhysicsSession.ReferenceFrequencyHz);
        Run(in specs, stage, 2000);
    }

    public static void Run(in VehicleSpecs specs, StageSetup stage, int hz)
    {
        SimulationRate rate = new(hz);
        int subSteps = rate.SubStepsPerBatch;
        float stepSeconds = rate.StepDeltaSeconds;
        double batchBudgetMicroseconds = 1_000_000d / rate.BatchFrequencyHz;
        double[] batchDurations = new double[5 * hz * 15 / subSteps];
        int batchCursor = 0, batchOverruns = 0;
        double batchAccumulator = 0;
        int ticksPerRun = 5 * hz;
        const int warmupRuns = 5;
        const int measuredRuns = 15;
        double microsecondsPerTick = 1_000_000d / Stopwatch.Frequency;

        double[] durations = new double[ticksPerRun * measuredRuns];
        DriverInputs[] commands = new DriverInputs[ticksPerRun];
        for (int tick = 0; tick < ticksPerRun; tick++)
        {
            float t = tick / (float)hz;
            commands[tick] = new DriverInputs
            {
                RequestedGear = 1,
                Throttle = t < .5f || t >= 3.6f ? 0f : .57f,
                Brake = t < .5f ? .65f : t >= 3.6f ? .7f : 0f,
                SteeringWheelAngleRad = t is >= 1.5f and < 3.6f ? .32f * MathF.Sin((t - 1.5f) * 3f) : 0f
            };
        }

        VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        int cursor = 0;
        int overruns = 0;
        int contactSteps = 0;
        float maxSpeed = 0f;
        for (int run = -warmupRuns; run < measuredRuns; run++)
        {
            solver.Reset(in spawn);
            for (int tick = 0; tick < ticksPerRun; tick++)
            {
                long before = Stopwatch.GetTimestamp();
                VehicleFrame frame = solver.Step(stepSeconds, in commands[tick]);
                long after = Stopwatch.GetTimestamp();
                if (run < 0) continue;
                double elapsed = (after - before) * microsecondsPerTick;
                durations[cursor++] = elapsed;
                batchAccumulator += elapsed;
                if ((tick + 1) % subSteps == 0)
                {
                    batchDurations[batchCursor++] = batchAccumulator;
                    if (batchAccumulator > batchBudgetMicroseconds) batchOverruns++;
                    batchAccumulator = 0;
                }
                if (elapsed > 1_000_000d / hz) overruns++;
                if (run != 0) continue;
                PhysicsTelemetry telemetry = solver.ReadTelemetry();
                if (telemetry.FrontLeft.HasContact && telemetry.FrontRight.HasContact) contactSteps++;
                maxSpeed = MathF.Max(maxSpeed, frame.State.LinearVelocityMps.Length());
            }
        }

        if (contactSteps < ticksPerRun * .8f || maxSpeed < 4f)
            throw new InvalidOperationException("Profil de mesure invalide : appuis avant ou roulage insuffisants.");

        Array.Sort(durations);
        double Percentile(double fraction) => durations[(int)Math.Ceiling(durations.Length * fraction) - 1];
        Console.WriteLine(FormattableString.Invariant($"solveur {hz} Hz : {durations.Length} pas mesurés après {warmupRuns * ticksPerRun} pas de chauffe, {contactSteps}/{ticksPerRun} pas avec les deux roues avant en appui, pointe {maxSpeed:F2} m/s"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"µs/pas : moyenne {durations.Average():F2}, p50 {Percentile(.5):F2}, p95 {Percentile(.95):F2}, p99 {Percentile(.99):F2}, p99.9 {Percentile(.999):F2}, max {durations[^1]:F2}, > {1_000_000d / hz:F0} µs {overruns}"));
        Array.Sort(batchDurations);
        double BatchPercentile(double fraction) => batchDurations[(int)Math.Ceiling(batchDurations.Length * fraction) - 1];
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"µs/lot de {subSteps} pas ({rate.BatchFrequencyHz} lots/s, budget {batchBudgetMicroseconds:F0} µs) : moyenne {batchDurations.Average():F2}, p50 {BatchPercentile(.5):F2}, p99 {BatchPercentile(.99):F2}, p99.9 {BatchPercentile(.999):F2}, max {batchDurations[^1]:F2}, dépassements du budget {batchOverruns}"));
    }
}
