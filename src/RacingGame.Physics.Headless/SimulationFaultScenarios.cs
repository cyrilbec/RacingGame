using System.Diagnostics;
using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Défaut de simulation (plan 27, prompt 06) : une sortie non finie du solveur arrête la boucle sans rien publier de non fini.</summary>
internal static class SimulationFaultScenarios
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const int NanAfterCalls = 500;

    /// <summary>Boucle temps réel, solveur réel dont le modèle de pneu rend NaN dès le 500ᵉ appel, retour de force relié.</summary>
    public static void InjectedNan(VehicleSpecs specs)
    {
        WatchingSolver solver = new(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry),
            TireForceModel: new NanModel(NanAfterCalls))));
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, new ThrottleDriver()),
            new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        SimulatedForceFeedbackOutput output = new();
        ForceFeedbackProcessor processor = new(new ForceFeedbackSettings(GainRampSeconds: 0f));
        long attempt = loop.RequestedAttempt;
        loop.Start();
        long detected = 0;
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (!loop.HasFailed)
            {
                Require(clock.Elapsed < Timeout, "la boucle aurait dû s'arrêter sur la valeur non finie");
                if (loop.TryReadLatest(out PublishedStep latest))
                {
                    VehicleFrame frame = latest.Vehicle;
                    Require(SimulationHealth.FirstNonFinite(in frame) is null, "une publication non finie a été lue");
                }
                if (loop.TryReadSteeringTorque(out SteeringTorqueSample sample))
                {
                    Require(float.IsFinite(sample.SteeringWheelTorqueNm), "un couple de direction non fini a été publié");
                    processor.Update(sample, attempt, true, Stopwatch.GetTimestamp(), output);
                }
                Thread.Sleep(1);
            }
            detected = Stopwatch.GetTimestamp();
            Require(!loop.IsRunning, "la boucle doit être arrêtée après le défaut");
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
                    Stopwatch.GetTimestamp(), output);
                elapsedMs = Stopwatch.GetElapsedTime(detected).TotalMilliseconds;
                if (output.Command == 0f) break;
                Thread.Sleep(1);
            }
            while (elapsedMs < 100d);
            Require(output.Command == 0f && elapsedMs < 35d, $"couple FFB nul après {elapsedMs:F1} ms (attendu moins de 35 ms)");
        }
        finally
        {
            Require(loop.Stop(Timeout), "le thread de simulation ne s'est pas arrêté");
        }
        SimulationFaultException? fault = loop.TakeFailure() as SimulationFaultException;
        Require(fault is not null, "TakeFailure doit rendre une SimulationFaultException");
        long gap = fault!.Tick - solver.FirstNonFiniteStep;
        Require(gap is >= 0 and <= 5, $"pas fautif {fault.Tick} contre première sortie non finie {solver.FirstNonFiniteStep} (écart > 5)");
        Require(loop.HasFailed, "HasFailed doit rester vrai après TakeFailure");
        Console.WriteLine($"    défaut : NaN au pas {solver.FirstNonFiniteStep}, exception au pas {fault.Tick} ({fault.Field})");
    }

    /// <summary>Hôte headless dont la fabrique de simulation injecte le modèle de pneu NaN : un événement, Health.Faulted = 1.</summary>
    public static void PublishedByHost()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), "rg-fault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userData);
        try
        {
            HostOptions options = new()
            {
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Unreal),
                VehicleId = "2024_porsche_992_gt3_r",
                StageId = "imola_2024",
                WindowHandle = 0,
                DriverOverride = new ThrottleDriver(),
                SimulationFactory = setup => new VehicleSimulator(setup with { TireForceModel = new NanModel(NanAfterCalls) }),
                Log = (_, _) => { },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            host.Start();
            FrameView view = default;
            int events = 0;
            string text = "";
            Stopwatch clock = Stopwatch.StartNew();
            int afterFault = 0;
            while (afterFault < 30)
            {
                Require(clock.Elapsed < Timeout, "l'hôte n'a pas publié le défaut");
                host.Tick(1d / 60d, ref view);
                while (host.Events.TryDequeueEvent(out HostEvent e))
                    if (e.Kind == (int)HostEventKind.SimulationFault)
                    {
                        events++;
                        text = e.Text.Text();
                    }
                if (view.Health.Faulted != 0 || events > 0) afterFault++;
                Thread.Sleep(5);
            }
            Require(events == 1, $"événements SimulationFault : {events} (attendu 1)");
            Require(view.Health.Faulted == 1 && view.Health.FaultTick > 0, $"Health.Faulted = {view.Health.Faulted}, FaultTick = {view.Health.FaultTick}");
            Require(text.Contains("non fini", StringComparison.Ordinal), $"texte de l'événement : « {text} »");
            Require(view.Version == FrameView.CurrentVersion && FrameView.CurrentVersion == 3, "FrameView.CurrentVersion doit valoir 3");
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

    /// <summary>Modèle à brosses qui rend NaN à partir du n-ième appel de <see cref="Evaluate"/>.</summary>
    private sealed class NanModel(int healthyCalls) : ITireForceModel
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
