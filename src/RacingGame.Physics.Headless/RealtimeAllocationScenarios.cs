using System.Numerics;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Host;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Allocations des threads temps réel (bloquant, temps virtuel pour la boucle) ; le pire cas du retard est dans <see cref="RealtimeBench"/>.</summary>
internal static class RealtimeAllocationScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "imola_2024";

    /// <summary>Session complète sous pluie : AllocatedBytes de chaque fenêtre de la boucle de simulation.</summary>
    public static void SimulationThread()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-alloc-"));
        Directory.CreateDirectory(userData);
        try
        {
            DriverInputs[] commands = new DriverInputs[20_000];
            for (int i = 0; i < commands.Length; i++)
                commands[i] = new DriverInputs { RequestedGear = i < 1500 ? 1 : 2, Throttle = i < 200 ? 0f : .4f, Wipers = WiperMode.High, RainLight = true };
            VirtualClock clock = new();
            HostOptions options = new()
            {
                LoopOptions = new RealtimeLoopOptions(HighPriority: false, Clock: clock),
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(commands),
                Conditions = new HostConditions(HostWeatherPreset.Constant, 70f, 1, 1d, HostInitialWater.Soaked, "wet"),
                WiperGeometryProvider = () => new WiperGeometry([new WiperBladeGeometry(Quaternion.Identity, new Vector3(.6f, 0f, .9f))], new Vector3(.6f, .3f, .9f)),
                RubberLevel = .5f,
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            for (int wheel = 0; wheel < 4; wheel++) host.SetTirePoints(wheel, FrontiereClientScenarios.TirePoints(.3475f, .22f, .15f), out _);
            host.Start();
            FrameView view = default;
            const double frame = 1d / 60d;
            long worst = 0, windows = 0;
            try
            {
                // 7 s virtuelles à 60 images par seconde ; à chaque seconde pleine à partir de la deuxième, une fenêtre neuve est lue.
                for (int image = 1; image <= 7 * 60; image++)
                {
                    host.Tick(frame, ref view);
                    clock.RunUntil(VirtualClock.Origin + clock.Ticks(image * frame));
                    if (image < 2 * 60 || image % 60 != 0) continue;
                    RealtimeLoopMetrics metrics = host.Controls.LoopMetrics ?? default;
                    Require(metrics.WindowComplete && metrics.Samples == metrics.RequestedHz,
                        $"fenêtre d'une seconde incomplète à {image / 60} s ({metrics.Samples} pas à {metrics.RequestedHz} Hz)");
                    windows++;
                    worst = Math.Max(worst, metrics.AllocatedBytes);
                    Console.WriteLine($"    fenêtre {windows} : {metrics.AllocatedBytes} octets sur {metrics.Samples} pas");
                }
            }
            finally { clock.Release(); }
            Require(windows > 0, "aucune fenêtre complète lue");
            Require(worst == 0, $"le thread de simulation alloue {worst} octets par fenêtre (attendu 0)");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Boucle sur la minuterie réelle (MonotonicDeadlineWaiter, absente en temps virtuel) : 0 octet sur une fenêtre établie.
    /// On attend un nombre de lots, jamais une durée ; ni la cadence ni le retard ne sont jugés ici (banc).
    /// </summary>
    public static void RealDeadlineWaiter(VehicleSpecs specs)
    {
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
        RealtimePhysicsLoop loop = new(new PhysicsSession(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry))), new RealtimeLoopScenarios.FixedCommands(), rate: new SimulationRate(1000)), spawn);
        loop.Start();
        try
        {
            // 2 500 lots à 1 000 Hz : la dernière fenêtre complète suit celle du démarrage (JIT).
            HeadlessEnvironment.Until(() => loop.HasFailed || loop.PublishedBatches >= 2500 && loop.Metrics.WindowComplete,
                "une fenêtre établie de la boucle sur la minuterie réelle est attendue");
            Require(!loop.HasFailed, "la boucle temps réel a échoué");
            long allocated = loop.Metrics.AllocatedBytes;
            Console.WriteLine($"    minuterie réelle : {allocated} octets sur une fenêtre établie");
            Require(allocated == 0, $"le thread de simulation alloue {allocated} octets par fenêtre (attendu 0)");
        }
        finally { Require(loop.Stop(HeadlessEnvironment.Guard), "le thread de simulation ne s'est pas arrêté"); }
    }

    /// <summary>Session avec <c>ConfigureHoodMount</c> ; 2 000 pas n'allouent pas plus que la même session sans support.</summary>
    public static void HoodMountSession(VehicleSpecs specs)
    {
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
        long Measure(bool withMount)
        {
            PhysicsSession session = new(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry))), new RealtimeLoopScenarios.FixedCommands(), rate: new SimulationRate(1000));
            if (withMount) session.ConfigureHoodMount(new HoodMountSettings(), new Vector3(1.5f, 0f, .5f));
            session.Reset(spawn);
            for (int i = 0; i < 500; i++) session.Advance();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++) session.Advance();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Require(!withMount || session.Advance().Vehicle.Presentation.HoodMount is { Steps: > 2000 }, "le support de caméra capot n'avance pas");
            return bytes;
        }
        Measure(false); Measure(true); // chauffe du JIT
        long plain = Measure(false), mounted = Measure(true);
        Console.WriteLine($"    support capot : {mounted} octets contre {plain} sans support sur 2 000 pas");
        Require(mounted <= plain, $"le support de caméra capot alloue {mounted - plain} octets en 2 000 pas (attendu 0)");
    }

    /// <summary>Worker FFB simulé : WorkerAllocatedBytes immobile sur 800 traitements après 200 de chauffe (2 s et 0,5 s à 400 Hz).</summary>
    public static void ForceFeedbackWorker()
    {
        using ForceFeedbackRuntime runtime = new(
            new ProfileFfb(FfbMode.Simulated, new ForceFeedbackSettings(), LowForceTest: false, Gain: 100),
            window: 0, hardware: null, focused: true, new SimulationRate(400), new ForceFeedbackRate(1000));
        WaitWorkerTicks(runtime, 200);
        long start = runtime.WorkerAllocatedBytes;
        WaitWorkerTicks(runtime, 800);
        long moved = runtime.WorkerAllocatedBytes - start;
        Console.WriteLine($"    worker FFB : {moved} octets sur 800 traitements");
        Require(moved == 0, $"le worker FFB alloue {moved} octets sur 800 traitements (attendu 0)");
    }

    /// <summary>
    /// Attend que le travailleur FFB ait publié <paramref name="count"/> traitements de plus (1 200 au plus, taille de l'historique).
    /// Le travailleur reste cadencé en temps réel : on attend un état, sa cadence se mesure au banc.
    /// </summary>
    internal static void WaitWorkerTicks(ForceFeedbackRuntime runtime, int count)
    {
        ForceFeedbackTelemetry[] history = new ForceFeedbackTelemetry[1200];
        long mark = runtime.History.CopyLatest(history.AsSpan(0, 1)) == 1 ? history[0].Timestamp : long.MinValue;
        HeadlessEnvironment.Until(() =>
        {
            int read = runtime.History.CopyLatest(history), newer = 0;
            while (newer < read && history[read - 1 - newer].Timestamp > mark) newer++;
            return newer >= count;
        }, $"{count} traitements du travailleur FFB attendus");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
