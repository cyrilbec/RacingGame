using System.Reflection;
using RacingGame.Controls;
using RacingGame.Controls.DirectInput;
using System.Diagnostics;
using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class DirectInputRuntimeScenarios
{
    public static void VerifySimulatedLifecycle()
    {
        var runtime = new ForceFeedbackRuntime(
            new ProfileFfb(FfbMode.Simulated, new ForceFeedbackSettings(), LowForceTest: false, Gain: 100),
            window: 0, hardware: null, focused: true, new SimulationRate(400), new ForceFeedbackRate(1000));
        FieldInfo workerField = typeof(ForceFeedbackRuntime).GetField("_simulationWorker", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Le travailleur simulé n’est pas accessible pour vérifier son arrêt.");
        Thread worker = (Thread?)workerField.GetValue(runtime)
            ?? throw new InvalidOperationException("Le runtime n’a pas démarré son travailleur simulé.");
        try
        {
            if (worker.Name != "Force feedback simulation (400 Hz)")
                throw new InvalidOperationException($"Cadence demandée absente du travailleur : {worker.Name}.");
            ForceFeedbackTelemetry[] history = new ForceFeedbackTelemetry[1200];
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(250);
            int ticks = 0;
            while (DateTime.UtcNow < deadline)
            {
                ticks = runtime.History.CopyLatest(history);
                Thread.Sleep(5);
            }
            ticks = runtime.History.CopyLatest(history);
            if (ticks < 5) throw new InvalidOperationException($"Le travailleur simulé n’a publié que {ticks} mises à jour en 250 ms.");
            if (string.IsNullOrWhiteSpace(runtime.Status) || runtime.Status == "En attente de la sortie.")
                throw new InvalidOperationException("Le travailleur simulé n’a publié aucun statut FFB.");
        }
        finally
        {
            runtime.Dispose();
        }

        if (worker.IsAlive)
            throw new InvalidOperationException("Le travailleur simulé tourne encore après Dispose.");

        // Exercise the same per-tick control path without concurrent work from the stopped worker.
        MethodInfo tickMethod = typeof(ForceFeedbackRuntime).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Le traitement FFB n’est pas accessible.");
        var tick = tickMethod.CreateDelegate<Action<IForceFeedbackHardware?, long>>(runtime);
        long now = Stopwatch.GetTimestamp();
        tick(null, now);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) tick(null, now);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0)
            throw new InvalidOperationException($"Le travailleur alloue {allocated} octets en 1 000 traitements FFB à profil constant.");
    }

    /// <summary>Cadence réelle des envois simulés : un par lot quand le FFB suit les lots, sinon une échéance fixe sur la moyenne des lots.</summary>
    public static void RealtimeFfbRate(in VehicleSpecs specs)
    {
        Measure(specs, physicsHz: 2000, ffbHz: 1000, tolerance: .01);
        Measure(specs, physicsHz: 400, ffbHz: 360, tolerance: .03);
        Measure(specs, physicsHz: 400, ffbHz: 500, tolerance: .03);
        if (OperatingSystem.IsWindows()) Measure(specs, physicsHz: 400, ffbHz: 360, tolerance: .03, native: true);
    }

    public static void DefaultRealtimeRates(in VehicleSpecs specs)
    {
        Measure(specs, SimulationRate.DefaultFrequencyHz, ForceFeedbackRate.DefaultFrequencyHz, tolerance: .03, useDefaults: true);
        if (OperatingSystem.IsWindows())
            Measure(specs, SimulationRate.DefaultFrequencyHz, ForceFeedbackRate.DefaultFrequencyHz, tolerance: .03, native: true, useDefaults: true);
    }

    private static readonly TimeSpan Warmup = TimeSpan.FromMilliseconds(500);

    private static void Measure(in VehicleSpecs specs, int physicsHz, int ffbHz, double tolerance, bool native = false, bool useDefaults = false)
    {
        SimulationRate rate = new(physicsHz);
        ForceFeedbackRate ffb = new(ffbHz);
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        DriverInputs command = new() { RequestedGear = 1, Throttle = .25f, SteeringWheelAngleRad = .03f };
        PhysicsSession session = new(solver, new ScriptedDriver(Enumerable.Repeat(command, physicsHz * 6)), rate: rate);
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        RealtimePhysicsLoop loop = new(session, new VehicleSpawn(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        var runtime = new ForceFeedbackRuntime(
            new ProfileFfb(FfbMode.Simulated, new ForceFeedbackSettings(), LowForceTest: false, Gain: 100),
            window: 0, native ? DirectInputWheelService.Create : null, focused: true, rate, useDefaults ? default : ffb);
        try
        {
            _ = loop.Metrics;
            runtime.Attach(loop);
            loop.Start();
            ForceFeedbackTelemetry[] history = new ForceFeedbackTelemetry[1200];
            long lastTick = 0, firstTick = 0, firstStamp = 0, lastStamp = 0, sends = 0, steps = 0;
            Stopwatch clock = Stopwatch.StartNew();
            long lastMissed = 0, firstMissed = 0;
            while (clock.Elapsed < TimeSpan.FromSeconds(8))
            {
                int count = runtime.History.CopyLatest(history);
                for (int i = 0; i < count; i++)
                {
                    ForceFeedbackTelemetry point = history[i];
                    if (!point.SentNormalized.HasValue || point.Tick <= lastTick) continue;
                    // Warm-up excluded: the DirectInput worker opens the devices found by its first scan (~30 ms stall).
                    if (firstStamp == 0 && clock.Elapsed < Warmup) { lastTick = point.Tick; continue; }
                    if (firstStamp == 0) { firstStamp = point.Timestamp; firstTick = point.Tick; firstMissed = point.MissedSamples; }
                    else if (point.Timestamp - firstStamp > Stopwatch.Frequency) goto Done;
                    else { sends++; steps = point.Tick - firstTick; lastStamp = point.Timestamp; }
                    lastTick = point.Tick;
                    lastMissed = point.MissedSamples;
                }
                Thread.Sleep(1);
            }
            throw new InvalidOperationException($"Aucune seconde complète d’envois à {physicsHz}/{ffbHz} Hz ({sends} envois).");
        Done:
            double perSecond = sends;
            double expected = ffb.EffectiveFrequencyHz(rate);
            string worker = native ? "DirectInput, sortie simulée" : "simulé";
            Console.WriteLine($"  FFB {worker} à {physicsHz} Hz de physique : {perSecond:F0} envois/s (réglage {ffbHz}, cible effective {expected:F0} Hz)");            if (Math.Abs(perSecond - expected) > expected * tolerance)
                throw new InvalidOperationException($"Cadence FFB {perSecond:F0} envois/s à {physicsHz}/{ffbHz} Hz, attendu {expected:F0} ± {tolerance:P0}.");
            if (useDefaults)
            {
                double actualPhysicsHz = steps * (double)Stopwatch.Frequency / (lastStamp - firstStamp);
                Console.WriteLine($"  Physique par défaut : {actualPhysicsHz:F1} pas/s (cible {physicsHz} Hz)");
                if (Math.Abs(actualPhysicsHz - physicsHz) > physicsHz * tolerance)
                    throw new InvalidOperationException($"Cadence physique {actualPhysicsHz:F1} pas/s, attendu {physicsHz} ± {tolerance:P0}.");
            }
            if (ffb.EffectiveFrequencyHz(rate) != rate.BatchFrequencyHz && lastMissed != firstMissed)
                throw new InvalidOperationException($"{lastMissed - firstMissed} lots sautés à {physicsHz}/{ffbHz} Hz.");
            // Each batch counted once: the ticks covered by the sends equal the batches they averaged (no gap, no overlap).
            if (steps / rate.SubStepsPerBatch < sends)
                throw new InvalidOperationException($"Lots comptés plusieurs fois à {physicsHz}/{ffbHz} Hz : {steps / rate.SubStepsPerBatch} lots pour {sends} envois.");
        }
        finally
        {
            runtime.Dispose();
            loop.Stop(TimeSpan.FromSeconds(5));
        }
    }
}
