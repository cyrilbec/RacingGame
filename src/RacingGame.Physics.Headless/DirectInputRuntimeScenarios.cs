using System.Reflection;
using RacingGame.Controls;
using RacingGame.Controls.DirectInput;
using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class DirectInputRuntimeScenarios
{
    public static void VerifySimulatedLifecycle()
    {
        var runtime = new ForceFeedbackRuntime(
            new ProfileFfb(FfbMode.Simulated, new ForceFeedbackSettings(), LowForceTest: false, Gain: 100),
            window: 0, native: false, focused: true, new SimulationRate(400));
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
    }
}
