using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.DevTools;

internal static class FfbRealtimeCadenceBenchmark
{
    public static void Run(in VehicleSpecs specs, StageSetup stage)
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        for (int repetition = 1; repetition <= 3; repetition++)
        {
            SimulationRate rate = new(hz);
            DriverInputs command = new() { RequestedGear = 1, Throttle = .35f };
            ScriptedDriver driver = new(Enumerable.Repeat(command, hz * 2));
            VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
            PhysicsSession session = new(solver, driver, stage.Course, stage.Terrain, rate);
            VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
            RealtimePhysicsLoop loop = new(session, spawn);
            loop.Start();
            // An FFB consumer that waits for each publication, processes it and "sends" it to a simulated base,
            // as the game does on its DirectInput worker: it gives the publication-to-send delay.
            bool consuming = true;
            Thread consumer = new(() =>
            {
                ForceFeedbackProcessor processor = new(new ForceFeedbackSettings(GainRampSeconds: 0f), 100, rate);
                SimulatedForceFeedbackOutput wheel = new();
                long seen = 0, lastTick = 0;
                while (consuming)
                {
                    if (!loop.WaitForPublication(seen, 2)) continue;
                    seen = loop.PublishedBatches;
                    if (!loop.TryReadSteeringTorque(out SteeringTorqueSample sample) || sample.Tick <= lastTick) continue;
                    lastTick = sample.Tick;
                    processor.Update(sample, loop.RequestedAttempt, true, Stopwatch.GetTimestamp(), wheel);
                    loop.RecordSendDelay(Stopwatch.GetTimestamp() - sample.Timestamp);
                }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            consumer.Start();
            Stopwatch elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < TimeSpan.FromMilliseconds(850)) Thread.Sleep(1);
            RealtimeLoopMetrics metrics = loop.Metrics;
            consuming = false;
            consumer.Join(1000);
            if (!loop.Stop(TimeSpan.FromSeconds(5)))
                throw new InvalidOperationException($"La boucle temps réel ne s’arrête pas à {hz} Hz.");
            if (loop.TakeFailure() is { } failure)
                throw new InvalidOperationException($"La boucle temps réel échoue à {hz} Hz.", failure);
            double achievedPercent = metrics.RequestedHz == 0 ? 0d : metrics.AchievedHz / metrics.RequestedHz * 100d;
            Console.WriteLine(FormattableString.Invariant(
                $"boucle temps réel {hz} Hz essai {repetition} : {metrics.AchievedHz:F0} pas/s ({achievedPercent:F1} %), {metrics.Samples} mesures en {elapsed.Elapsed.TotalSeconds:F2} s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, retards >0,1 ms {metrics.LateDeadlines}, retard max {metrics.MaxLatenessMs:F2} ms, lots {metrics.AchievedBatchHz:F0}/s hors budget {metrics.OverBudgetBatches}, rattrapages {metrics.CatchUpBatches}, abandonnés {metrics.DroppedBatches}, publication→envoi moyen/max {metrics.PublishToSendAverageMs:F3}/{metrics.PublishToSendMaxMs:F3} ms ({metrics.SendSamples} envois)"));
        }
    }
}
