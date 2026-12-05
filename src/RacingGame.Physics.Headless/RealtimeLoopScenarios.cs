using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

internal static class RealtimeLoopScenarios
{
    // Délai de garde contre un blocage : aucun verdict n'en dépend (horloge virtuelle, attentes sur un état de la boucle).
    private static readonly TimeSpan Timeout = HeadlessEnvironment.Guard;

    public static void ResetAndStop()
    {
        using ManualResetEventSlim stepEntered = new();
        using ManualResetEventSlim allowSteps = new();
        GatedSolver solver = new(stepEntered, allowSteps);
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, solver) { Clock = new VirtualClock(free: true) },
            new VehicleSpawn(Vector3.Zero, Quaternion.Identity));

        loop.Start();
        try
        {
            Require(stepEntered.Wait(Timeout), "le premier pas n’a pas commencé");
            Require(loop.IsRunning && loop.RequestedAttempt == 1, "le premier essai doit être actif");

            // Reset a déjà publié le tick zéro et Step attend que le test libère le solveur.
            loop.QueueReset();
            Require(!loop.TryReadLatest(out _), "le tick zéro disponible appartient à l’ancien essai");
            Require(!loop.TryReadSteeringTorque(out _), "le canal FFB doit aussi écarter l’ancien essai");

            allowSteps.Set();
            PublishedStep step = default;
            Require(SpinWait.SpinUntil(() => loop.TryReadLatest(out step), Timeout),
                $"aucune publication reçue après le reset ({loop.TakeFailure()})");
            Require(step.Attempt == 2 && step.SimulationTimeSeconds == step.Tick / (double)PhysicsSession.ReferenceFrequencyHz &&
                step.Vehicle.State.Orientation == Quaternion.Identity, "publication incomplète ou mauvais essai");
            SteeringTorqueSample torque = default;
            Require(SpinWait.SpinUntil(() => loop.TryReadSteeringTorque(out torque) && torque.IsValid, Timeout)
                && torque.Attempt == 2 && torque.Tick > 0 && torque.Timestamp > 0 && torque.SteeringWheelTorqueNm == 2f,
                "le lecteur de rendu ne doit pas consommer le canal FFB");
        }
        finally
        {
            allowSteps.Set();
            Require(loop.Stop(Timeout), "le thread de simulation ne s’est pas arrêté");
        }
        Require(solver.Worker is { IsAlive: false } && !loop.IsRunning,
            "le thread de simulation doit être terminé au retour de Stop");
        Require(!loop.TryReadSteeringTorque(out _), "l’arrêt invalide le dernier échantillon FFB");
    }

    public static void PauseAndResume()
    {
        using ManualResetEventSlim stepEntered = new();
        using ManualResetEventSlim allowSteps = new();
        GatedSolver solver = new(stepEntered, allowSteps);
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, solver) { Clock = new VirtualClock(free: true) },
            new VehicleSpawn(Vector3.Zero, Quaternion.Identity));

        loop.Start();
        try
        {
            Require(stepEntered.Wait(Timeout), "le premier pas de simulation doit commencer");
            loop.SetPaused(true);
            Require(loop.IsPaused && !loop.TryReadSteeringTorque(out _), "la demande de pause doit couper le flux FFB immédiatement");
            allowSteps.Set();
            PublishedStep frozen = default;
            Require(SpinWait.SpinUntil(() => loop.TryReadLatest(out frozen) && frozen.Tick == 1, Timeout),
                "le pas déjà engagé doit se terminer avant la pause");
            HeadlessEnvironment.Until(() => loop.IsParked, "la boucle doit attendre la reprise");
            Require(frozen.SimulationTimeSeconds == PhysicsSession.ReferenceStepSeconds && !loop.TryReadLatest(out _),
                "la pause doit figer la simulation et son chrono au dernier pas terminé");

            allowSteps.Reset();
            stepEntered.Reset();
            loop.SetPaused(false);
            Require(!loop.IsPaused && stepEntered.Wait(Timeout), "le solveur doit commencer le pas suivant à la reprise");
            Require(!loop.TryReadSteeringTorque(out _), "la reprise attend un nouvel échantillon de couple");
            allowSteps.Set();
            Require(SpinWait.SpinUntil(() => loop.TryReadSteeringTorque(out var sample) && sample.IsValid &&
                sample.Tick > frozen.Tick && sample.Attempt == frozen.Attempt, Timeout),
                "le couple doit reprendre avec un nouveau pas du même essai");
            loop.SetPaused(true);
        }
        finally
        {
            allowSteps.Set();
            Require(loop.Stop(Timeout), "l’arrêt doit terminer le thread même lorsque la boucle est en pause");
        }
    }

    public static void CatchUpAfterLongStall()
    {
        SimulationRate rate = new(400);
        const int catchUpLimit = 4;
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new();
        GatedSolver solver = new(entered, release);
        // Horloge virtuelle libre : le premier pas « dure » 40 ms (temps consommé pendant qu'il est bloqué), sans attente réelle.
        VirtualClock clock = new(free: true);
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, solver, rate: rate),
            new VehicleSpawn(Vector3.Zero, Quaternion.Identity), new(MaxCatchUpBatches: catchUpLimit, Clock: clock));
        loop.Start();
        try
        {
            Require(entered.Wait(Timeout), "le pas à 400 Hz doit commencer");
            clock.Consume(clock.Ticks(.040));
            loop.SetPaused(true); // Observe only the first batch, including its deadline accounting.
            release.Set();

            RealtimeLoopMetrics metrics = default;
            Require(SpinWait.SpinUntil(() => (metrics = loop.Metrics).Samples == 1, Timeout),
                "le lot retardé doit être comptabilisé");
            long lateBatches = (long)(metrics.MaxLatenessMs / (rate.StepSeconds * 1000d));
            // 40 ms de calcul pour une échéance à 2,5 ms : 37,5 ms de retard, soit 15 lots, dont 4 rattrapables.
            Require(lateBatches == 15, $"retard attendu de 15 lots (37,5 ms), mesuré {metrics.MaxLatenessMs:F3} ms");
            Require(lateBatches > catchUpLimit && metrics.CatchUpBatches == 1 &&
                metrics.DroppedBatches == lateBatches - catchUpLimit,
                $"retard de {lateBatches} lots : {metrics.DroppedBatches} abandonnés, {metrics.CatchUpBatches} début de rattrapage, attendu {lateBatches - catchUpLimit} et 1");
        }
        finally { release.Set(); Require(loop.Stop(Timeout), "arrêt invalide après un retard à 400 Hz"); }
    }

    public static void MetricsReadsKeepCompletedWindow()
    {
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new(true);
        GatedSolver solver = new(entered, release);
        VirtualClock clock = new();
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, solver, rate: new SimulationRate(400)),
            new VehicleSpawn(Vector3.Zero, Quaternion.Identity), new(Clock: clock));
        loop.Start();
        try
        {
            // 1,2 s virtuelles : une fenêtre d'une seconde est terminée, la suivante commencée.
            clock.Run(1.2);
            loop.SetPaused(true);
            clock.Release();
            HeadlessEnvironment.Until(() => loop.IsParked, "la boucle doit attendre la reprise");
            RealtimeLoopMetrics first = loop.Metrics;
            RealtimeLoopMetrics next = loop.Metrics;
            Require(first.WindowComplete && first.Samples == 400 && first.AchievedHz == 400d && next == first,
                $"lectures successives de la fenêtre terminée : {first.AchievedHz:F1} Hz ({first.Samples} pas), puis {next.AchievedHz:F1} Hz ({next.Samples} pas)");
        }
        finally { Require(loop.Stop(Timeout), "arrêt invalide après lecture des métriques"); }
    }

    public static void ConfiguredRates()
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            SimulationRate rate = new(hz);
            using ManualResetEventSlim entered = new();
            using ManualResetEventSlim release = new();
            GatedSolver solver = new(entered, release);
            RealtimePhysicsLoop loop = new(new PhysicsSession(solver, solver, rate: rate) { Clock = new VirtualClock(free: true) },
                new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
            loop.Start();
            try
            {
                Require(entered.Wait(Timeout), $"le premier pas {hz} Hz n’a pas commencé");
                loop.SetPaused(true);
                release.Set();
                PublishedStep step = default;
                Require(SpinWait.SpinUntil(() => loop.TryReadLatest(out step) && step.Tick == rate.SubStepsPerBatch, Timeout),
                    $"aucune publication à {hz} Hz");
                Require(step.SimulationTimeSeconds == rate.StepSeconds * rate.SubStepsPerBatch && loop.RequestedFrequencyHz == hz,
                    $"conversion du temps invalide à {hz} Hz");
                loop.SetPaused(false);
                loop.QueueReset();
                Require(SpinWait.SpinUntil(() => loop.TryReadLatest(out var reset) && reset.Attempt == 2, Timeout),
                    $"reset invalide à {hz} Hz");
            }
            finally { release.Set(); Require(loop.Stop(Timeout), $"arrêt invalide à {hz} Hz"); }
        }
    }

    /// <summary>Défaut du jeu à 2 000 Hz : lots de 2 pas à 1 000 Hz, cadence tenue sans lot abandonné, replays relus à leur fréquence.</summary>
    public static void Physics2000Hz(VehicleSpecs specs)
    {
        FlatTrack track = new(SurfaceType.TarmacDry);
        VehicleSimulator solver = new(new SimulationSetup(specs, track));
        Require(SimulationRate.DefaultFrequencyHz == 1000 && SimulationRate.ReferenceFrequencyHz == 400
            && new SimulationRate().FrequencyHz == 0 && new PhysicsSession(solver, new FixedCommands()).Rate.FrequencyHz == 400,
            "défaut du jeu 1 000 Hz, référence 400 Hz (repli de default(SimulationRate))");
        SimulationRate rate = new(2000);
        Require(rate.SubStepsPerBatch == 2 && rate.BatchFrequencyHz == 1000, $"2 000 Hz doit donner des lots de 2 pas à 1 000 Hz ({rate.SubStepsPerBatch} pas, {rate.BatchFrequencyHz} Hz)");

        // Cadencement en temps virtuel : 2,15 s d'échéances, la deuxième fenêtre d'une seconde est en régime établi. La cadence
        // réellement tenue par la machine se mesure au banc (Physics2000HzRealtime, mêmes seuils).
        VirtualClock clock = new();
        RealtimeLoopMetrics metrics = Measure2000Hz(solver, specs, rate, clock, () => clock.Run(2.15), clock.Release);
        Console.WriteLine($"  2 000 Hz, temps virtuel : {metrics.AchievedHz:F0} pas/s, lots {metrics.AchievedBatchHz:F0}/s, abandonnés {metrics.DroppedBatches}, rattrapés {metrics.CatchUpBatches}");
        Require(metrics.AchievedHz is >= 1990d and <= 2010d, $"cadence attendue 1 990 à 2 000 pas/s, mesurée {metrics.AchievedHz:F1}");
        Require(metrics.AchievedBatchHz == 1000d, $"1 000 lots par seconde attendus, mesurés {metrics.AchievedBatchHz:F1}");
        Require(metrics.DroppedBatches == 0, $"aucun lot abandonné attendu ({metrics.DroppedBatches})");

        foreach (int hz in new[] { 2000, 400 })
        {
            ReplayFile file = new(new ReplayHeader { VehicleId = "v", StageId = "s", PhysicsHz = hz }, default, [default, default, default]);
            using MemoryStream stream = new();
            file.Write(stream);
            stream.Position = 0;
            ReplayFile read = ReplayFile.Read(stream);
            Require(read.Header.PhysicsHz == hz && new SimulationRate(read.Header.PhysicsHz).FrequencyHz == hz
                && SimulationRate.SupportedFrequenciesHz.Contains(read.Header.PhysicsHz), $"un replay enregistré à {hz} Hz doit se relire à {hz} Hz");
        }
    }

    /// <summary>Banc : cadence tenue en temps réel à 2 000 Hz (1 990 à 2 010 pas/s, aucun lot abandonné) ; verdict propre à la machine.</summary>
    public static void Physics2000HzRealtime(VehicleSpecs specs)
    {
        SimulationRate rate = new(2000);
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        RealtimeLoopMetrics metrics = Measure2000Hz(solver, specs, rate, TimeProvider.System,
            () => Thread.Sleep(TimeSpan.FromSeconds(2.15)), () => { });
        Console.WriteLine($"  2 000 Hz temps réel : {metrics.AchievedHz:F0} pas/s, lots {metrics.AchievedBatchHz:F0}/s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, abandonnés {metrics.DroppedBatches}, rattrapés {metrics.CatchUpBatches}");
        Require(metrics.AchievedHz is >= 1990d and <= 2010d, $"cadence attendue 1 990 à 2 000 pas/s, mesurée {metrics.AchievedHz:F1}");
        Require(metrics.DroppedBatches == 0, $"aucun lot abandonné attendu ({metrics.DroppedBatches})");
    }

    private static RealtimeLoopMetrics Measure2000Hz(VehicleSimulator solver, VehicleSpecs specs, SimulationRate rate, TimeProvider clock,
        Action elapse, Action release)
    {
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, new FixedCommands(), rate: rate), spawn, new(Clock: clock));
        loop.Start();
        try
        {
            elapse();
            return loop.Metrics;
        }
        finally
        {
            release();
            Require(loop.Stop(Timeout), "arrêt invalide après mesure à 2 000 Hz");
        }
    }

    public static void MeasureRealTimeRates(VehicleSpecs specs)
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            SimulationRate rate = new(hz);
            FlatTrack track = new(SurfaceType.TarmacDry);
            VehicleSimulator solver = new(new SimulationSetup(specs, track));
            IDriverCommandSource commands = new FixedCommands();
            float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
            VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
            RealtimePhysicsLoop loop = new(new PhysicsSession(solver, commands, rate: rate), spawn);
            loop.Start();
            try
            {
                Thread.Sleep(TimeSpan.FromSeconds(1.5));
                RealtimeLoopMetrics metrics = loop.Metrics;
                Require(metrics.Samples > 0, $"aucune métrique temps réel à {hz} Hz");
                Console.WriteLine($"  cadence temps réel {hz} Hz : {metrics.AchievedHz:F0} pas/s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, échéances tardives {metrics.LateDeadlines}, retard moyen/max {metrics.AverageLatenessMs:F3}/{metrics.MaxLatenessMs:F3} ms");
            }
            finally { Require(loop.Stop(Timeout), $"arrêt invalide après mesure à {hz} Hz"); }
        }
    }

    /// <summary>
    /// Échelle de temps de la boucle (rejeu accéléré ou ralenti) : le nombre de pas par seconde réelle suit l'échelle, mais le
    /// pas du solveur reste fixe et l'état au pas N est identique à celui d'une simulation directe au même pas.
    /// </summary>
    public static void TimeScaleKeepsStepsAndResults(VehicleSpecs specs)
    {
        const int WarmupMilliseconds = 400;
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
        PhysicsSession NewSession() => new(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry))),
            new RampCommands());

        // Temps virtuel : 400 ms d'échéances exactement, quelle que soit la charge de la machine.
        (PublishedStep Step, double Scale) Run(double scale)
        {
            VirtualClock clock = new();
            RealtimePhysicsLoop loop = new(NewSession(), spawn, new(Clock: clock)) { TimeScale = scale };
            Require(loop.TimeScale == scale, $"l'échelle {scale} doit être conservée");
            loop.Start();
            try
            {
                clock.Run(WarmupMilliseconds / 1000d);
                loop.SetPaused(true);
                clock.Release();
                HeadlessEnvironment.Until(() => loop.IsParked, $"la boucle doit attendre la reprise à l'échelle {scale}");
                PublishedStep step = default;
                Require(loop.TryReadLatest(out step), $"aucune publication à l'échelle {scale}");
                Require(!loop.TryReadLatest(out _), "la pause doit figer la simulation : aucune publication nouvelle");
                return (step, scale);
            }
            finally
            {
                clock.Release();
                Require(loop.Stop(Timeout), $"arrêt invalide à l'échelle {scale}");
            }
        }

        PublishedStep slow = Run(.25).Step, normal = Run(1).Step, fast = Run(4).Step, faster = Run(2).Step;
        Console.WriteLine($"  échelle de temps, pas après {WarmupMilliseconds} ms : x0,25 {slow.Tick}, x1 {normal.Tick}, x2 {faster.Tick}, x4 {fast.Tick}");
        Require(slow.Tick > 0 && slow.Tick < normal.Tick * .5, $"x0,25 doit avancer au plus moitié moins vite que x1 ({slow.Tick} contre {normal.Tick} pas)");
        Require(faster.Tick > normal.Tick * 1.5, $"x2 doit avancer au moins 1,5 fois plus vite que x1 ({faster.Tick} contre {normal.Tick} pas)");
        Require(fast.Tick > faster.Tick, $"x4 doit avancer plus vite que x2 ({fast.Tick} contre {faster.Tick} pas)");

        foreach (PublishedStep measured in new[] { slow, normal, fast })
        {
            PhysicsSession direct = NewSession();
            direct.Reset(in spawn, 1);
            PublishedStep expected = default;
            for (long i = 0; i < measured.Tick; i++) expected = direct.Advance();
            VehicleState a = measured.Vehicle.State, b = expected.Vehicle.State;
            Require(expected.Tick == measured.Tick && a.PositionMeters == b.PositionMeters && a.Orientation == b.Orientation &&
                a.LinearVelocityMps == b.LinearVelocityMps && a.EngineRpm == b.EngineRpm,
                $"l'état au pas {measured.Tick} doit être identique à la simulation directe, quelle que soit l'échelle de temps");
        }

        RealtimePhysicsLoop bounded = new(NewSession(), spawn) { TimeScale = double.MaxValue };
        Require(bounded.TimeScale == RealtimePhysicsLoop.MaxTimeScale, "l'échelle doit être bornée");
        bounded.TimeScale = 1e-9;
        Require(bounded.TimeScale == RealtimePhysicsLoop.MinTimeScale, "l'échelle doit avoir un minimum");
        bool refused = false;
        try { bounded.TimeScale = double.NaN; } catch (ArgumentOutOfRangeException) { refused = true; }
        Require(refused, "une échelle non finie doit être refusée");
    }

    /// <summary>Gaz progressif selon le numéro du pas : une commande qui dépend du pas révèle un décalage de cadence.</summary>
    private sealed class RampCommands : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            new() { RequestedGear = 1, Throttle = Math.Min(1f, step.StepNumber / 800f), SteeringWheelAngleRad = .03f };
    }

    internal sealed class FixedCommands : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            new() { RequestedGear = 1, Throttle = .25f, SteeringWheelAngleRad = .03f };
    }

    private sealed class GatedSolver(ManualResetEventSlim stepEntered, ManualResetEventSlim allowSteps)
        : IVehicleSimulation, IDriverCommandSource
    {
        private VehicleFrame _frame;
        public Thread? Worker { get; private set; }

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => default;

        public VehicleFrame Reset(in VehicleSpawn spawn)
        {
            Worker = Thread.CurrentThread;
            _frame = new(new(spawn.PositionMeters, spawn.Orientation, Vector3.Zero, Vector3.Zero, 0f, spawn.InitialGear));
            return _frame;
        }

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
        {
            if (!allowSteps.IsSet)
            {
                stepEntered.Set();
                allowSteps.Wait();
            }
            return _frame with { ForceFeedback = new ForceFeedbackOutput { IsValid = true, SteeringWheelTorqueNm = 2f } };
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
