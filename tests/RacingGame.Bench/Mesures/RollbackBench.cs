using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Rollback;
using RacingGame.Tests.Support;

namespace RacingGame.Bench;

/// <summary>
/// Plan 138, prompt 07 (contrat-rollback.md, section 9) : cadence de la boucle temps réel pendant des rollbacks. Sebring, GT3 R, 8 IA, conditions
/// <see cref="NetworkConditions.Reference"/>, 30 s à 1 000 puis 2 000 Hz ; une correction étalée (D = 0,2 s) toutes les 0,5 s et une immédiate toutes les 2 s.
/// Cadence : seuils et <c>AVERT</c> de <see cref="RealtimeBench"/>. Couple : <c>|ΔT_pub − ΔT_phys| ≤ 0,1 · TorqueReferenceNm</c> sur 10 ms, hors la fenêtre de la
/// bascule (où le décalage saute pour garder le couple publié continu), sinon <c>FAIL</c>.
/// </summary>
internal static class RollbackBench
{
    private const int Opponents = 8, Seconds = 30;
    private const float TorqueTolerance = 1e-3f;

    /// <summary>Pilote du joueur : l'IA, qui injecte les corrections sur le thread de simulation et mesure la rampe du couple de chaque pas.</summary>
    private sealed class Injector(IDriverCommandSource inner, int hz) : IDriverCommandSource
    {
        private readonly int _window = hz / 100, _spreadDepth = hz / 5, _immediateDepth = RollbackBudget.ImmediateMaxSteps(hz);
        private readonly float[] _published = new float[hz / 100 + 1], _physical = new float[hz / 100 + 1];
        private long _seen, _count, _lastSwitch = long.MinValue / 2;
        public PhysicsSession? Session;
        public long Spread, Immediate, WindowsChecked, Failures, SwitchJumpFailures;
        public float MaxWindowNm, MaxSwitchJumpNm;

        public bool UsesTarmacAssist => inner.UsesTarmacAssist;
        public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;
        public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;
        public void Reset() => inner.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            PhysicsSession session = Session!;
            long n = step.StepNumber;
            // Le couple du pas qui vient de finir (n − 1) : publié et physique.
            if (n > 1)
            {
                long index = _count++;
                int slot = (int)(index % _published.Length);
                _published[slot] = session.InstantPublishedTorqueNm;
                _physical[slot] = session.PhysicalSteeringTorqueNm;
                if (session.RollbackSwitches != _seen)
                {
                    _seen = session.RollbackSwitches;
                    _lastSwitch = index;
                    long previous = index - 1;
                    if (previous >= 0)
                    {
                        float jump = MathF.Abs(_published[slot] - _published[(int)(previous % _published.Length)]);
                        if (jump > MaxSwitchJumpNm) MaxSwitchJumpNm = jump;
                        if (jump > .1f * PresentationSmoother.DefaultTorqueReferenceNm + TorqueTolerance) SwitchJumpFailures++;
                    }
                }
                if (index >= _window && index - _lastSwitch >= _window)
                {
                    int from = (int)((index - _window) % _published.Length);
                    float diff = MathF.Abs(_published[slot] - _published[from] - (_physical[slot] - _physical[from]));
                    WindowsChecked++;
                    if (diff > MaxWindowNm) MaxWindowNm = diff;
                    if (diff > .1f * PresentationSmoother.DefaultTorqueReferenceNm + TorqueTolerance) Failures++;
                }
            }
            // Une correction étalée toutes les 0,5 s, une immédiate toutes les 2 s (décalée de 0,25 s) ; reçues au début du pas n.
            if (n > hz && n % (hz / 2) == 0)
            {
                session.InjectLateCorrection(new ContactCorrection(n - 1 - _spreadDepth, new(0f, Sign(Spread++) * .3f, 0f), new(0f, 0f, Sign(Spread) * .05f), default));
            }
            else if (n > hz && n % (2 * hz) == hz / 4)
            {
                session.InjectLateCorrection(new ContactCorrection(n - 1 - _immediateDepth, new(0f, Sign(Immediate++) * .3f, 0f), new(0f, 0f, Sign(Immediate) * .05f), default));
            }
            return inner.GetCommand(in step, in observation);
        }

        private static float Sign(long i) => (i & 1) == 0 ? 1f : -1f;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("rollback : " + message);
    }

    public static void Run(string packagesDirectory, StageSetup sebring, int hz)
    {
        // Échauffement : une première boucle de 3 s compile (JIT) les chemins du rollback, que la mesure ne doit pas payer.
        Measure(packagesDirectory, sebring, hz, 3, report: false);
        Measure(packagesDirectory, sebring, hz, Seconds, report: true);
    }

    private static void Measure(string packagesDirectory, StageSetup sebring, int hz, int seconds, bool report)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(packagesDirectory, TestVehicles.ReferenceId, "vehicle.json")).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        RacingLine line = RacingLine.Constant(new DrivableCorridor(sebring), 0);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, .8f);
        VehicleSpawn nominal = sebring.GetSpawn(in specs, out _);
        VehicleSpawn[] grid = GridSpawns.Behind(sebring, nominal, Opponents + 1);
        OpponentRequest[] opponents = [.. grid.Take(Opponents).Select(spawn => new OpponentRequest(configuration, specs, spawn, null))];
        Injector injector = new(NewDriver(), hz);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, sebring, new SimulationRate(hz),
            DriverOverride: injector, Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: _ => NewDriver(), Network: NetworkConditions.Reference));
        PhysicsSession session = composed.Session;
        Require(session.HasRollback, "le rollback n'est pas composé");
        injector.Session = session;
        RealtimePhysicsLoop loop = new(session, grid[Opponents]);
        loop.Start();
        RealtimeLoopMetrics metrics;
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(seconds));
            metrics = loop.Metrics;
        }
        finally
        {
            bool stopped = loop.Stop(HeadlessEnvironment.Guard);
            if (!stopped) throw new InvalidOperationException("Arrêt du banc du rollback impossible.");
        }
        if (!report) { session.Dispose(); return; }
        long spreadSwitches = session.RollbackSpreadSwitches;
        double lagMean = spreadSwitches == 0 ? 0 : session.RollbackLagSum / (double)spreadSwitches;
        Console.WriteLine(FormattableString.Invariant(
            $"  ~ rollback {hz} Hz, 8 IA, 30 s : {metrics.AchievedHz:F1} pas/s, calcul moyen/max {metrics.AverageCalculationMs:F3}/{metrics.MaxCalculationMs:F3} ms, p99 {metrics.P99LatenessMs:F2} ms, abandons {metrics.DroppedBatches}, octets {metrics.AllocatedBytes}"));
        Console.WriteLine(FormattableString.Invariant(
            $"  ~ rollback {hz} Hz : bascules {session.RollbackSwitches} (étalées {spreadSwitches}, immédiates {session.RollbackImmediate}), k moyen {lagMean:F1} max {session.RollbackLagMax} pas, relances {session.RollbackRestarts}, au présent {session.RollbackAtPresent} ; couple : {injector.WindowsChecked} fenêtres de 10 ms, max {injector.MaxWindowNm:F3} N·m (limite {.1f * PresentationSmoother.DefaultTorqueReferenceNm:F2}), saut publié à la bascule max {injector.MaxSwitchJumpNm:F3} N·m"));
        session.Dispose();
        Require(metrics.WindowComplete, "fenêtre de cadence incomplète");
        Require(session.RollbackSwitches > 0, "aucune bascule pendant la mesure");
        Require(injector.Failures == 0 && injector.SwitchJumpFailures == 0,
            $"FAIL couple : {injector.Failures} fenêtre(s) et {injector.SwitchJumpFailures} bascule(s) hors de {.1f * PresentationSmoother.DefaultTorqueReferenceNm:F2} N·m (max {injector.MaxWindowNm:F3}, saut {injector.MaxSwitchJumpNm:F3})");
        Require(metrics.DroppedBatches == 0 && metrics.AllocatedBytes == 0, $"lots abandonnés ({metrics.DroppedBatches}) ou octets alloués ({metrics.AllocatedBytes}) sur le thread de simulation");
        bool rate = hz == 1000 ? metrics.AchievedHz is >= 990d and <= 1010d && metrics.P99LatenessMs <= 1f : metrics.AchievedHz is >= 1990d and <= 2010d;
        if (!rate) throw new BenchThresholdException($"cadence {hz} Hz avec rollbacks : {metrics.AchievedHz:F1} pas/s, p99 {metrics.P99LatenessMs:F2} ms hors des seuils de RealtimeBench (AVERT)");
    }
}
