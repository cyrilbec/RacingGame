using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

// GameHost : composition, cycle de vie, image, zéro allocation, arrêt des threads et égalité au bit avec
// SessionComposer sur les premiers pas.
internal static class GameHostScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";
    private const int ScriptedSteps = 20_000;
    private const int ComparedSteps = 3_000;

    public static void Verify()
    {
        string clientRoot = FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-gamehost-"));
        Directory.CreateDirectory(userData);
        try { Run(clientRoot, userData); }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static DriverInputs[] Script(int rateHz)
    {
        // Gaz à 0,5 pendant 2 s, première, puis roue libre.
        DriverInputs[] commands = new DriverInputs[ScriptedSteps];
        for (int i = 0; i < commands.Length; i++)
            commands[i] = new DriverInputs { RequestedGear = 1, Throttle = i < 2 * rateHz ? .5f : 0f };
        return commands;
    }

    private static void Run(string clientRoot, string userData)
    {
        VerifyNoLock(clientRoot);
        DirectoryContentStore store = new(clientRoot);
        SteppedHost pace = new();
        HostOptions options = new()
        {
            LoopOptions = pace.LoopOptions,
            Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Unreal),
            VehicleId = VehicleId,
            StageId = StageId,
            WindowHandle = 0,
            DriverOverride = new ScriptedDriver(Script(SimulationRate.DefaultFrequencyHz)),
            Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
        };

        GameHost host = GameHost.Create(options);
        host.Compose();
        List<PublishedStep> observed = [];
        try
        {
            Require(!host.IsRunning, "Create ne démarre rien : la boucle ne doit pas tourner");
            Require(host.VehicleId == VehicleId && host.Specs.WheelbaseMeters > 0f && host.Stage.Course.Road.Length > 0f,
                "Create charge les spécifications et la spéciale");
            IReadOnlyList<TracksideObjectInfo> bindings = host.Info.TracksideObjects;
            Require(bindings.Count > 0 && bindings.Select(x => x.Id).SequenceEqual(bindings.Select(x => x.Id).Order(StringComparer.Ordinal)),
                "SessionInfo publishes dynamic objects in stable ID order");
            TracksideObjectInfo board = bindings.Single(x => x.Id == "sebring-board-590");
            Require(board.Family == 2 && board.VisualBindings.Count > 0
                && bindings.Count(x => x.ParentId == board.Id && x.Id.StartsWith(board.Id + "/", StringComparison.Ordinal)) == 3,
                "board visual binding and three derived piece IDs are present in SessionInfo");
            using SteppedHost running = pace.Start(host);
            Require(host.IsRunning, "Start lance la boucle de simulation");
            Vector3 spawnForward = Vector3.Transform(Vector3.UnitX, host.Spawn.Orientation);
            Vector3 spawnStart = new EngineCoordinates(EngineAxes.Unreal).Position(host.Spawn.PositionMeters);
            Vector3 forwardUnreal = Vector3.Normalize(new EngineCoordinates(EngineAxes.Unreal).Direction(spawnForward));

            FrameView view = default;
            const double frame = 1d / 60d;
            long previousTick = -1;
            long lastObserved = -1;
            Vector3 lastPosition = spawnStart;
            for (int i = 0; i < 120; i++)
            {
                host.Tick(frame, ref view);
                Require(view.TracksideObjectCount == host.Buffers.TracksideObjects.Length,
                    "FrameView and HostBuffers expose the same pose count for this image");
                Require(view.Tick >= previousTick, $"Tick doit croître : {view.Tick} après {previousTick} (image {i})");
                previousTick = Math.Max(previousTick, view.Tick);
                if (view.Tick > 0) lastPosition = view.Body.Position;
                PublishedStep latest = host.LatestStep;
                if (latest.Tick > 0 && latest.Tick != lastObserved)
                {
                    observed.Add(latest);
                    lastObserved = latest.Tick;
                }
                // La boucle publie à 1 kHz pendant que le moteur présente à 60 Hz.
                pace.Advance(frame);
            }
            Require(view.Version == FrameView.CurrentVersion && view.Version == 22u, $"Version = {view.Version} (attendu 22)");
            Require(previousTick > 100, $"la simulation doit avancer : dernier tick {previousTick}");
            Vector3 travelled = lastPosition - spawnStart;
            Require(Vector3.Dot(travelled, forwardUnreal) > 1f,
                $"la voiture doit avancer dans le sens de son cap (repère Unreal) : déplacement {travelled}, cap {forwardUnreal}");

            // Zéro allocation : 10 appels de chauffe, puis 1 000 appels.
            for (int i = 0; i < 10; i++) pace.Image(frame, ref view);
            long allocated = 0;
            for (int i = 0; i < 1000; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                host.Tick(frame, ref view);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                pace.Advance(frame);
            }
            Require(allocated == 0, $"allocation : Tick a alloué {allocated} octets sur 1 000 appels (attendu 0)");

            VerifyBitIdentical(store, host, observed);
        }
        finally
        {
            host.Dispose();
        }
        Require(!host.IsRunning && host.StoppedCleanly, "Dispose doit arrêter la boucle de simulation (thread joint)");
        FrameView after = default;
        host.Tick(1d / 60d, ref after);
        Require(after.Version == 0, "Tick après Dispose ne doit rien écrire");
    }

    /// <summary>Même voiture, même spéciale, mêmes commandes indexées par pas, composées directement : publications brutes identiques au bit.</summary>
    private static void VerifyBitIdentical(DirectoryContentStore store, GameHost host, List<PublishedStep> observed)
    {
        var (definition, _) = VehicleCatalog.ReadManifest(store, $"vehicles/{VehicleId}/vehicle.json");
        VehicleSpecs specs = definition.Physics.ToVehicleSpecs(null, null, ReplayConditionsCodec.ResolveCompound(definition.Physics, null));
        StagePackage package = StageCatalog.ReadPackage(store, StageId);
        StageSetup stage = package.Load(file => StageCatalog.Open(store, StageId, file));
        SessionCompositionRequest request = new(definition.Physics, specs, stage, new SimulationRate(SimulationRate.DefaultFrequencyHz), null,
            new ScriptedDriver(Script(SimulationRate.DefaultFrequencyHz)), null, host.AudioProfile.CabinVibration?.HighPassHz, 0f,
            host.Controls.Cockpit.Current.DamageMode);
        ComposedSession composed = SessionComposer.Compose(request);
        composed.Session.ConfigureSkidMarks(new SkidMarkSettings());
        // Pas manuel de la session : aucune dépendance au temps réel.
        PublishedStep[] steps = new PublishedStep[ComparedSteps + 1];
        steps[0] = composed.Session.Reset(composed.Spawn, 1);
        for (int i = 1; i <= ComparedSteps; i++) steps[i] = composed.Session.Advance();

        int compared = 0, early = 0;
        foreach (PublishedStep step in observed)
        {
            if (step.Tick < 1 || step.Tick > ComparedSteps) continue;
            PublishedStep reference = steps[step.Tick];
            Require(reference.Tick == step.Tick && step.Attempt == 1, $"publication du pas {step.Tick} : essai {step.Attempt}");
            Require(SameBits(step.Vehicle.State, reference.Vehicle.State),
                $"empreinte : le pas {step.Tick} de GameHost diffère de SessionComposer ({step.Vehicle.State.PositionMeters} contre {reference.Vehicle.State.PositionMeters})");
            Require(BitConverter.SingleToInt32Bits(step.Throttle01) == BitConverter.SingleToInt32Bits(reference.Throttle01) &&
                BitConverter.DoubleToInt64Bits(step.SimulationTimeSeconds) == BitConverter.DoubleToInt64Bits(reference.SimulationTimeSeconds),
                $"empreinte : gaz ou temps du pas {step.Tick}");
            compared++;
            if (step.Tick <= 500) early++;
        }
        Require(compared >= 5, $"empreinte : seulement {compared} publications comparables (au moins 5 attendues)");
        Console.WriteLine($"    host : {compared} publications comparées au bit à SessionComposer ({early} dans les 500 premiers pas)");
    }

    private static bool SameBits(in VehicleState a, in VehicleState b) =>
        Bits(a.PositionMeters) == Bits(b.PositionMeters) && Bits(a.Orientation) == Bits(b.Orientation) &&
        Bits(a.LinearVelocityMps) == Bits(b.LinearVelocityMps) && Bits(a.AngularVelocityRadPerSec) == Bits(b.AngularVelocityRadPerSec) &&
        BitConverter.SingleToInt32Bits(a.EngineRpm) == BitConverter.SingleToInt32Bits(b.EngineRpm) && a.Gear == b.Gear;

    private static (int, int, int) Bits(Vector3 v) =>
        (BitConverter.SingleToInt32Bits(v.X), BitConverter.SingleToInt32Bits(v.Y), BitConverter.SingleToInt32Bits(v.Z));

    private static (int, int, int, int) Bits(Quaternion q) =>
        (BitConverter.SingleToInt32Bits(q.X), BitConverter.SingleToInt32Bits(q.Y), BitConverter.SingleToInt32Bits(q.Z), BitConverter.SingleToInt32Bits(q.W));

    /// <summary>Critère de sortie : aucun verrou dans RacingGame.Host.</summary>
    private static void VerifyNoLock(string clientRoot)
    {
        string host = Path.Combine(Path.GetDirectoryName(clientRoot)!, "src", "RacingGame.Host");
        foreach (string file in Directory.GetFiles(host, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            Require(!File.ReadAllText(file).Contains("lock (", StringComparison.Ordinal), $"aucun verrou dans RacingGame.Host : {Path.GetFileName(file)}");
        }
    }

    /// <summary>Sources du client Godot (lecture de code, pas de données).</summary>
    internal static string FindClientSources() => Path.Combine(Path.GetDirectoryName(FindClientRoot())!, "src", "clients", "RacingGame.Client.Godot");

    /// <summary>Dossier <c>content/</c> du dépôt (données communes).</summary>
    internal static string FindClientRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "content");
            if (Directory.Exists(Path.Combine(candidate, "vehicles"))) return candidate;
        }
        throw new DirectoryNotFoundException("content/ introuvable depuis " + AppContext.BaseDirectory);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
