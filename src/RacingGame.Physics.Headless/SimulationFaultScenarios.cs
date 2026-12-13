using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Défaut de simulation : une sortie non finie du solveur arrête la boucle sans rien publier de non fini.</summary>
internal static class SimulationFaultScenarios
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const int NanAfterCalls = 500;

    /// <summary>
    /// Boucle temps réel, solveur réel du mode physicsModel dont la sortie devient NaN dès le 500ᵉ pas, retour de force relié. Temps virtuel pas à
    /// pas : un lot par échéance, chaque publication est relue et passée au retour de force.
    /// </summary>
    public static void InjectedNan(VehicleSpecs specs)
    {
        WatchingSolver solver = new(new NanFrameSolver(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry))),
            NanAfterCalls));
        VirtualClock clock = new();
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, new ThrottleDriver()),
            new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity), new(Clock: clock));
        SimulatedForceFeedbackOutput output = new();
        ForceFeedbackProcessor processor = new(new ForceFeedbackSettings(GainRampSeconds: 0f));
        long attempt = loop.RequestedAttempt;
        long period = clock.Ticks(1d / loop.RequestedFrequencyHz);
        ForceFeedbackTelemetry fed = default;
        loop.Start();
        long detected = 0;
        try
        {
            for (long batches = 1; ; batches++)
            {
                HeadlessEnvironment.Until(() => loop.PublishedBatches >= batches || loop.HasFailed,
                    "la boucle aurait dû publier un lot ou s'arrêter");
                if (loop.HasFailed) break;
                Require(clock.ElapsedSeconds < Timeout.TotalSeconds, "la boucle aurait dû s'arrêter sur la valeur non finie");
                if (loop.TryReadLatest(out PublishedStep latest))
                {
                    VehicleFrame frame = latest.Vehicle;
                    Require(SimulationHealth.FirstNonFinite(in frame) is null, "une publication non finie a été lue");
                }
                if (loop.TryReadSteeringTorque(out SteeringTorqueSample sample))
                {
                    Require(float.IsFinite(sample.SteeringWheelTorqueNm), "un couple de direction non fini a été publié");
                    fed = processor.Update(sample, attempt, true, clock.GetTimestamp(), output);
                }
                clock.RunUntil(VirtualClock.Origin + batches * period, waiters: 0);
            }
            Require(fed.Status == ForceFeedbackStatus.Simulated, $"le retour de force devait envoyer avant le défaut ({fed.Status})");
            HeadlessEnvironment.Until(() => !loop.IsRunning, "la boucle doit être arrêtée après le défaut");
            detected = clock.GetTimestamp();
            Require(solver.FirstNonFiniteStep > 0, "le solveur de contrôle n'a jamais vu de valeur non finie");

            if (loop.TryReadLatest(out PublishedStep final))
            {
                VehicleFrame last = final.Vehicle;
                Require(SimulationHealth.FirstNonFinite(in last) is null, "la dernière publication doit rester finie");
            }

            // Le couple tombe à zéro avant l'âge maximal d'un échantillon (35 ms).
            double elapsedMs = 0;
            do
            {
                processor.Update(loop.TryReadSteeringTorque(out SteeringTorqueSample stale) ? stale : null, attempt, true,
                    clock.GetTimestamp(), output);
                elapsedMs = clock.Seconds(clock.GetTimestamp() - detected) * 1000d;
                if (output.Command == 0f) break;
                clock.Consume(clock.Ticks(.001));
            }
            while (elapsedMs < 100d);
            Require(output.Command == 0f && elapsedMs < 35d, $"couple FFB nul après {elapsedMs:F1} ms (attendu moins de 35 ms)");
        }
        finally
        {
            clock.Release();
            Require(loop.Stop(HeadlessEnvironment.Guard), "le thread de simulation ne s'est pas arrêté");
        }
        SimulationFaultException? fault = loop.TakeFailure() as SimulationFaultException;
        Require(fault is not null, "TakeFailure doit rendre une SimulationFaultException");
        long gap = fault!.Tick - solver.FirstNonFiniteStep;
        Require(gap is >= 0 and <= 5, $"pas fautif {fault.Tick} contre première sortie non finie {solver.FirstNonFiniteStep} (écart > 5)");
        Require(loop.HasFailed, "HasFailed doit rester vrai après TakeFailure");
        Console.WriteLine($"    défaut : NaN au pas {solver.FirstNonFiniteStep}, exception au pas {fault.Tick} ({fault.Field})");
    }

    /// <summary>Hôte headless dont la fabrique de simulation injecte une sortie NaN : un événement, Health.Faulted = 1.</summary>
    public static void PublishedByHost()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-fault-"));
        Directory.CreateDirectory(userData);
        try
        {
            HostOptions options = new()
            {
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Unreal),
                VehicleId = "2024_porsche_992_gt3_r",
                StageId = "sebring",
                WindowHandle = 0,
                DriverOverride = new ThrottleDriver(),
                // Le mode physicsModel ignore ITireForceModel : le NaN est injecté dans la sortie du solveur réel.
                SimulationFactory = setup => new NanFrameSolver(new VehicleSimulator(setup), NanAfterCalls),
                LoopOptions = new RealtimeLoopOptions(HighPriority: false, Clock: new VirtualClock(free: true)),
                Log = (_, _) => { },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            host.Start();
            FrameView view = default;
            int events = 0;
            string text = "";
            int afterFault = 0;
            // Attente d'un état : le défaut publié, puis 30 images de plus pour vérifier qu'il ne se répète pas.
            HeadlessEnvironment.Until(() =>
            {
                host.Tick(1d / 60d, ref view);
                while (host.Events.TryDequeueEvent(out HostEvent e))
                    if (e.Kind == (int)HostEventKind.SimulationFault)
                    {
                        events++;
                        text = e.Text.Text();
                    }
                if (view.Health.Faulted != 0 || events > 0) afterFault++;
                return afterFault >= 30;
            }, "l'hôte n'a pas publié le défaut");
            Require(events == 1, $"événements SimulationFault : {events} (attendu 1)");
            Require(view.Health.Faulted == 1 && view.Health.FaultTick > 0, $"Health.Faulted = {view.Health.Faulted}, FaultTick = {view.Health.FaultTick}");
            Require(text.Contains("non fini", StringComparison.Ordinal), $"texte de l'événement : « {text} »");
            Require(view.Version == FrameView.CurrentVersion && FrameView.CurrentVersion == 25, "FrameView.CurrentVersion doit valoir 25");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class ThrottleDriver : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            new() { RequestedGear = 1, Throttle = 1f };
    }

    /// <summary>Solveur réel dont la sortie devient NaN (régime moteur) à partir du n-ième pas : le mode physicsModel n'appelle plus ITireForceModel.</summary>
    private sealed class NanFrameSolver(IVehicleSimulation inner, int healthySteps) : IVehicleSimulation
    {
        private int _steps;

        public VehicleFrame Reset(in VehicleSpawn spawn) => inner.Reset(in spawn);

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
        {
            VehicleFrame frame = inner.Step(fixedDeltaSeconds, in command);
            return ++_steps > healthySteps ? frame with { State = frame.State with { EngineRpm = float.NaN } } : frame;
        }
    }

    /// <summary>Modèle à brosses qui rend NaN à partir du n-ième appel de <see cref="Evaluate"/>.</summary>
    internal sealed class NanModel(int healthyCalls) : ITireForceModel
    {
        private int _calls;

        public float LongitudinalSlope(in SurfacePhysicsProfile profile, bool braking) =>
            BrushTireForceModel.Instance.LongitudinalSlope(profile, braking);

        public float LateralSlope(in SurfacePhysicsProfile profile) => BrushTireForceModel.Instance.LateralSlope(profile);

        public NormalizedTireForce Evaluate(in SurfacePhysicsProfile profile, float slip, bool braking, float sideSlip, float slideSpeed)
        {
            if (++_calls > healthyCalls) return new NormalizedTireForce(float.NaN, float.NaN, float.NaN);
            return BrushTireForceModel.Instance.Evaluate(profile, slip, braking, sideSlip, slideSpeed);
        }

        public float TrailShape(float saturation, float exponent, float slidingFraction) =>
            BrushTireForceModel.Instance.TrailShape(saturation, exponent, slidingFraction);
    }

    /// <summary>Enveloppe d'un solveur : numéro du premier pas dont le résultat n'est pas fini.</summary>
    private sealed class WatchingSolver(IVehicleSimulation inner) : IVehicleSimulation
    {
        private long _steps;
        public long FirstNonFiniteStep { get; private set; }

        public VehicleFrame Reset(in VehicleSpawn spawn) => inner.Reset(in spawn);

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
        {
            VehicleFrame frame = inner.Step(fixedDeltaSeconds, in command);
            _steps++;
            if (FirstNonFiniteStep == 0 && SimulationHealth.FirstNonFinite(in frame) is not null) FirstNonFiniteStep = _steps;
            return frame;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
