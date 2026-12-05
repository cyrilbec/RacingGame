using System.Reflection;
using RacingGame.Controls;
using RacingGame.Controls.DirectInput;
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
            // Attente d'un état : la cadence réellement tenue par le travailleur se mesure au banc (Fréquence FFB temps réel).
            HeadlessEnvironment.Until(() => runtime.History.CopyLatest(history) >= 5, "Le travailleur simulé n’a pas publié 5 mises à jour");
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
        long now = VirtualClock.Origin; // horodatage synthétique
        tick(null, now);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) tick(null, now);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0)
            throw new InvalidOperationException($"Le travailleur alloue {allocated} octets en 1 000 traitements FFB à profil constant.");
    }
}
