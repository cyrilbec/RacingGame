using System.Diagnostics;
using System.Numerics;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Host;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 27, prompt 09 : allocations des threads réels et pire cas du retard (mesures, seuils du contrat-allocations).</summary>
internal static class RealtimeAllocationScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "imola_2024";

    /// <summary>Session complète sous pluie : AllocatedBytes de chaque fenêtre de la boucle de simulation.</summary>
    public static void SimulationThread()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), "rg-alloc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userData);
        try
        {
            DriverInputs[] commands = new DriverInputs[20_000];
            for (int i = 0; i < commands.Length; i++)
                commands[i] = new DriverInputs { RequestedGear = i < 1500 ? 1 : 2, Throttle = i < 200 ? 0f : .4f, Wipers = WiperMode.High, RainLight = true };
            HostOptions options = new()
            {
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
            for (int wheel = 0; wheel < 4; wheel++) host.SetTireGeometry(wheel, .3475f, .22f, .15f);
            host.Start();
            FrameView view = default;
            const double frame = 1d / 60d;
            Stopwatch clock = Stopwatch.StartNew();
            long worst = 0, windows = 0, lastSamples = -1;
            long maxP99Bits = 0;
            for (int i = 0; clock.Elapsed.TotalSeconds < 7d; i++)
            {
                host.Tick(frame, ref view);
                RealtimeLoopMetrics metrics = host.Controls.LoopMetrics ?? default;
                if (clock.Elapsed.TotalSeconds >= 2d && metrics.WindowComplete && (metrics.Samples != lastSamples || windows == 0))
                {
                    lastSamples = metrics.Samples;
                    windows++;
                    worst = Math.Max(worst, metrics.AllocatedBytes);
                    maxP99Bits = Math.Max(maxP99Bits, (long)(metrics.P99LatenessMs * 10));
                    Console.WriteLine($"    fenêtre {windows} : {metrics.AllocatedBytes} octets, p99 {metrics.P99LatenessMs:F1} ms");
                }
                double wait = (i + 1) * frame - clock.Elapsed.TotalSeconds;
                if (wait > 0) Thread.Sleep(TimeSpan.FromSeconds(wait));
            }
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

    /// <summary>Plan 42, prompt 04 : session avec <c>ConfigureHoodMount</c> ; 2 000 pas n'allouent pas plus que la même session sans support.</summary>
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

    /// <summary>Worker FFB simulé : WorkerAllocatedBytes immobile pendant 2 s après 0,5 s.</summary>
    public static void ForceFeedbackWorker()
    {
        using ForceFeedbackRuntime runtime = new(
            new ProfileFfb(FfbMode.Simulated, new ForceFeedbackSettings(), LowForceTest: false, Gain: 100),
            window: 0, hardware: null, focused: true, new SimulationRate(400), new ForceFeedbackRate(1000));
        Thread.Sleep(500);
        long start = runtime.WorkerAllocatedBytes;
        Thread.Sleep(2000);
        long moved = runtime.WorkerAllocatedBytes - start;
        Console.WriteLine($"    worker FFB : {moved} octets en 2 s");
        Require(moved == 0, $"le worker FFB alloue {moved} octets en 2 s (attendu 0)");
    }

    /// <summary>Boucle seule à 1 000 Hz : p99 du retard et lots abandonnés.</summary>
    public static void WorstCaseLateness(in VehicleSpecs specs)
    {
        float sag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        VehicleSpawn spawn = new(new(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
        RealtimePhysicsLoop loop = new(new PhysicsSession(new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry))), new RealtimeLoopScenarios.FixedCommands(), rate: new SimulationRate(1000)), spawn);
        loop.Start();
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(3));
            RealtimeLoopMetrics metrics = loop.Metrics;
            Console.WriteLine($"    1 000 Hz : p99 {metrics.P99LatenessMs:F1} ms, max {metrics.MaxLatenessMs:F3} ms, abandonnés {metrics.DroppedBatches}, octets {metrics.AllocatedBytes}");
            Require(metrics.P99LatenessMs <= 1.0f, $"p99 du retard {metrics.P99LatenessMs:F1} ms (attendu <= 1,0)");
            Require(metrics.DroppedBatches == 0, $"{metrics.DroppedBatches} lots abandonnés (attendu 0)");
        }
        finally { loop.Stop(TimeSpan.FromSeconds(2)); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
