using RacingGame.Physics;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Driving;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>Enregistrement des tours du joueur : tour rejoué à l'identique, zéro allocation par pas, réserve vide.</summary>
public static class RecordingScenarios
{
    private const int Hz = 400, Steps = 3000;
    private const string VehicleId = "essai_joueur", StageId = "ovale_synthetique";

    /// <summary>
    /// Session composée pour le joueur, pilote scripté par <c>Capture</c>, reset (l'essai fini part à l'enregistreur), fichier écrit,
    /// relu avec un verdict Exact, puis rejoué dans une session neuve : publications identiques au bit.
    /// </summary>
    public static void ReplayedIdentically(VehicleConfiguration configuration, VehicleSpecs specs)
    {
        StageSetup stage = SyntheticStage.Oval();
        SessionCompositionRequest request = new(configuration, specs, stage, new SimulationRate(Hz), RecordPlayer: true);
        ComposedSession recording = SessionComposer.Compose(request);
        Require(recording.Recorder is not null && recording.Driver is not null, "la session du joueur doit être enregistrée");
        Require(SessionComposer.Compose(request with { RecordPlayer = false }).Recorder is null &&
                SessionComposer.Compose(request with { DriverOverride = new ScriptedDriver([default]) }).Recorder is null,
            "sans RecordPlayer, ou avec un pilote injecté, aucun enregistreur");
        ReplayRecorder recorder = recording.Recorder!;
        recorder.Replenish();

        VehicleSpawn spawn = recording.Spawn;
        recording.Session.Reset(in spawn);
        DriverControlSettings settings = new(TransmissionMode.Automatic);
        List<PublishedStep> recorded = new(Steps);
        for (int i = 0; i < Steps; i++)
        {
            double t = i / (double)Hz;
            recording.Driver!.Capture(1, 1, in settings, new NormalizedDrivingControls
            {
                Enabled = true, Throttle = (float)Math.Clamp(.2 + .8 * t / 3d, 0d, 1d), Steering = (float)(.3 * Math.Sin(2 * t)),
                Brake = i > 2400 ? .4f : 0f
            });
            recorded.Add(recording.Session.Advance());
            if (i % 16 == 0) recorder.Replenish();
        }
        Require(recorder.Count == Steps && !recorder.IsTruncated, $"{recorder.Count} commandes enregistrées au lieu de {Steps}");
        Require(!recorder.TryTakeCompleted(out _), "l'essai en cours ne doit pas être remis avant le reset");
        recording.Session.Reset(in spawn);
        Require(recorder.TryTakeCompleted(out RecordedAttempt attempt) && attempt.Attempt == 1 && attempt.Count == Steps && !attempt.IsTruncated &&
                !recorder.TryTakeCompleted(out _), "le reset doit remettre l'essai 1, une seule fois");
        Require(recorder.Count == 0, "le reset doit démarrer un nouvel enregistrement");

        string vehicleSha = ReplayHash.Sha256Hex("véhicule"), stageSha = ReplayHash.Sha256Hex("circuit");
        ReplayHeader header = new()
        {
            VehicleId = VehicleId, StageId = StageId, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha, PhysicsHz = Hz,
            Origin = ReplayOrigin.Player
        };
        ReplayFile file = recorder.ToFile(in attempt, header, in spawn, attempt.RubberStart, 1f);
        string directory = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-enregistrement-"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "tour.rgrp");
            file.Save(path);
            recorder.Return(in attempt);
            ReplayFile loaded = ReplayFile.Load(path);
            Require(loaded.StepCount == Steps && loaded.Header.Origin == ReplayOrigin.Player && loaded.Header.Integrity is null,
                "le fichier relu doit porter les pas, l'origine du joueur et aucune intégrité");
            ReplayVerdict verdict = ReplayCompatibility.Check(loaded.Header, ReplayEnvironment.Current(VehicleId, StageId, vehicleSha, stageSha, Hz));
            Require(verdict.Kind == ReplayVerdictKind.Exact, $"verdict {verdict.Kind} « {verdict.Message} »");

            ComposedSession replay = SessionComposer.Compose(request with { RecordPlayer = false, Replay = loaded });
            Require(replay.ReplaySource is not null && replay.Recorder is null, "le rejeu relit le fichier sans enregistreur");
            VehicleSpawn replaySpawn = loaded.Spawn;
            replay.Session.Reset(in replaySpawn);
            for (int i = 0; i < Steps; i++)
            {
                PublishedStep expected = recorded[i], actual = replay.Session.Advance();
                Require(SameBits(in expected, in actual), $"le pas {i + 1} du rejeu diffère du tour enregistré");
            }
            Console.WriteLine($"  Enregistrement : {Steps} pas du joueur écrits ({new FileInfo(path).Length} octets), verdict Exact, rejeu identique au bit");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>0 octet sur le thread appelant pendant 20 000 pas (reset compris), réserve réapprovisionnée tous les 16 pas hors mesure.</summary>
    public static void ZeroAllocationPerStep()
    {
        const int total = 20_000;
        ConstantSource inner = new();
        ReplayRecorder recorder = new(inner, growOnDemand: false);
        recorder.Replenish(8);
        DriverObservation observation = new(1f, 1000f, 1f);
        long allocated = 0;
        int taken = 0;
        Run(100, 0);
        recorder.Reset();
        while (recorder.TryTakeCompleted(out RecordedAttempt warm)) recorder.Return(in warm);
        Run(total, 1);
        Require(allocated == 0, $"{allocated} octets alloués sur le thread appelant pendant {total} pas (attendu 0)");
        Require(recorder.TruncatedAttempts == 0 && recorder.DroppedAttempts == 0, "aucun essai tronqué ni perdu avec une réserve réapprovisionnée");
        Require(taken == 1 && recorder.Count == total / 2, $"{taken} essais remis, {recorder.Count} commandes dans l'essai courant");
        Console.WriteLine($"  Enregistrement : 0 octet pour {total} pas et {taken} resets, {recorder.FreeBlocks} blocs libres");

        void Run(int steps, int measured)
        {
            long attempt = 1;
            int step = 0;
            for (int i = 0; i < steps; i++)
            {
                if (i % 16 == 0) recorder.Replenish();
                if (step == steps / 2 && measured == 1)
                {
                    long beforeReset = GC.GetAllocatedBytesForCurrentThread();
                    recorder.Reset();
                    allocated += GC.GetAllocatedBytesForCurrentThread() - beforeReset;
                    while (recorder.TryTakeCompleted(out RecordedAttempt done)) { taken++; recorder.Return(in done); }
                    step = 0;
                    attempt++;
                }
                long before = GC.GetAllocatedBytesForCurrentThread();
                recorder.GetCommand(new DriverStep(++step, .0025f, attempt), in observation);
                if (measured == 1) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
        }
    }

    /// <summary>Sans bloc libre, l'essai s'arrête (IsTruncated, compté) sans exception ni allocation ; la commande est rendue quand même.</summary>
    public static void EmptyReserve()
    {
        ReplayRecorder recorder = new(new ConstantSource(), growOnDemand: false);
        DriverObservation observation = new(1f, 1000f, 1f);
        DriverInputs expected = new ConstantSource().GetCommand(new DriverStep(1, .0025f, 1), in observation);

        recorder.GetCommand(new DriverStep(1, .0025f, 1), in observation);
        Require(recorder.IsTruncated && recorder.Count == 0 && recorder.TruncatedAttempts == 1, "sans réserve, le premier pas doit arrêter l'essai");

        recorder.Replenish(1);
        recorder.Reset();
        Require(!recorder.IsTruncated && recorder.Count == 0, "le reset doit repartir d'un essai non tronqué");
        long before = GC.GetAllocatedBytesForCurrentThread();
        bool served = true;
        for (long step = 1; step <= 3000; step++)
            served &= recorder.GetCommand(new DriverStep(step, .0025f, 2), in observation).Throttle == expected.Throttle;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(served, "la commande doit être rendue même tronquée");
        Require(allocated == 0, $"le pas tronqué ne doit rien allouer ({allocated} octets)");
        Require(recorder.IsTruncated && recorder.Count == ReplayRecorder.BlockLength && recorder.TruncatedAttempts == 2,
            $"un seul bloc libre : {recorder.Count} commandes gardées sur {ReplayRecorder.BlockLength}, tronqué {recorder.IsTruncated}");

        recorder.Reset();
        Require(recorder.TryTakeCompleted(out RecordedAttempt truncated) && truncated.IsTruncated && truncated.Count == ReplayRecorder.BlockLength &&
                truncated.Attempt == 2, "l'essai tronqué doit être remis, marqué tronqué");
        ReplayFile file = recorder.ToFile(in truncated, new ReplayHeader { VehicleId = VehicleId, StageId = StageId, PhysicsHz = Hz }, default);
        Require(file.StepCount == ReplayRecorder.BlockLength, "le fichier d'un essai tronqué porte les pas gardés");
        recorder.Return(in truncated);
        Require(recorder.FreeBlocks == 1, $"le bloc doit revenir à la réserve ({recorder.FreeBlocks})");
        Console.WriteLine($"  Enregistrement : réserve vide, essai tronqué à {truncated.Count} pas sans exception");
    }

    /// <summary>
    /// GameHost sans pilote injecté : un essai de plus de 0,5 s (seuil abaissé), terminé par un reset, est écrit en tâche de fond sous
    /// <c>replays/</c> (horodaté et <c>last.rgreplay</c>), puis accepté comme rejeu Exact par la façade de l'hôte.
    /// </summary>
    public static void HostWritesLap()
    {
        string clientRoot = Path.Combine(FrameViewLeaves.Repository(), "content");
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-enregistrement-hote-"));
        Directory.CreateDirectory(userData);
        try
        {
            DirectoryHostContent content = new(clientRoot, userData, HostEngine.Unreal);
            SteppedHost pace = new();
            HostOptions options = new()
            {
                Content = content, VehicleId = "2024_porsche_992_gt3_r", StageId = "sebring", WindowHandle = 0, LoopOptions = pace.LoopOptions,
            };
            using GameHost host = GameHost.Create(options);
            host.MinimumRecordedSeconds = .5d;
            using SteppedHost running = pace.Start(host);
            FrameView view = default;
            for (int i = 0; i < 60; i++) pace.Image(1d / 60d, ref view);
            host.SendAction(HostAction.ResetAttempt);
            for (int i = 0; i < 120 && host.PendingReplayWrite is null; i++) pace.Image(1d / 60d, ref view);
            Task? write = host.PendingReplayWrite;
            Require(write is not null, "le reset d'un essai de plus de 0,5 s doit lancer l'écriture");
            Require(write!.Wait(HeadlessEnvironment.Guard), "l'écriture doit se terminer");
            string last = Path.Combine(host.ReplayDirectory, "last.rgreplay");
            Require(File.Exists(last) && Directory.GetFiles(host.ReplayDirectory, "*_2024_porsche_992_gt3_r_sebring.rgreplay").Length == 1,
                "last.rgreplay et un fichier horodaté doivent exister");
            ReplayFile loaded = ReplayFile.Load(last);
            Require(loaded.Header.Origin == ReplayOrigin.Player && loaded.Header.VehicleId == host.VehicleId && loaded.Header.StageId == "sebring" &&
                    loaded.Header.PhysicsHz == SimulationRate.DefaultFrequencyHz && loaded.StepCount >= SimulationRate.DefaultFrequencyHz / 2,
                $"en-tête du tour : {loaded.Header.Origin}, {loaded.Header.PhysicsHz} Hz, {loaded.StepCount} pas");
            Require(HostReplays.TryPrepare(content, last, last, out HostReplayPlayback? playback, out string error) &&
                    playback!.Verdict == HostReplayVerdict.Exact, $"verdict de l'hôte : {error} {playback?.VerdictMessage}");
            Console.WriteLine($"  Enregistrement : hôte, tour de {loaded.StepCount} pas écrit ({new FileInfo(last).Length} octets), verdict Exact");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool SameBits(in PublishedStep a, in PublishedStep b) =>
        a.Attempt == b.Attempt && a.Tick == b.Tick && a.SimulationTimeSeconds == b.SimulationTimeSeconds &&
        a.Vehicle.State == b.Vehicle.State && a.Stage == b.Stage &&
        BitConverter.SingleToInt32Bits(a.Throttle01) == BitConverter.SingleToInt32Bits(b.Throttle01) &&
        BitConverter.SingleToInt32Bits(a.SteeringWheelAngleRad) == BitConverter.SingleToInt32Bits(b.SteeringWheelAngleRad) &&
        BitConverter.SingleToInt32Bits(a.Vehicle.State.PositionMeters.X) == BitConverter.SingleToInt32Bits(b.Vehicle.State.PositionMeters.X) &&
        BitConverter.SingleToInt32Bits(a.Vehicle.State.PositionMeters.Y) == BitConverter.SingleToInt32Bits(b.Vehicle.State.PositionMeters.Y) &&
        BitConverter.SingleToInt32Bits(a.Vehicle.State.PositionMeters.Z) == BitConverter.SingleToInt32Bits(b.Vehicle.State.PositionMeters.Z);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Enregistrement : {message}.");
    }

    private sealed class ConstantSource : IDriverCommandSource
    {
        public bool UsesTarmacAssist => false;
        public float SteeringLockExcessRadians => 0f;
        public void Reset() { }
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            new() { Throttle = .5f, RequestedGear = 1, SteeringWheelAngleRad = step.StepNumber * 1e-4f };
    }
}
