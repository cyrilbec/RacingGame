using System.Numerics;
using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>
/// Plan 136, prompt 08 : rejeu d'une course contre d'autres voitures (format 7). Le joueur, un pilote de l'IA plus rapide que les huit IA qu'il rattrape
/// et pousse, est enregistré avec les IA (états, contacts, effets de piste, sillage), le fichier est écrit puis relu, et la course est rejouée dans une
/// session neuve sans serveur ni IA : le joueur est re-simulé à partir de ses commandes, les IA viennent des états enregistrés.
/// </summary>
public static class ReplayHybrideScenarios
{
    public const int Hz = 1000, OpponentCount = 8;
    private const float PlayerPace = 1f, OpponentPace = .8f;
    private const string StageId = "sebring";

    /// <param name="FirstPlayerMismatchStep">Premier pas où l'état du joueur (SaveState) diffère de l'enregistrement ; -1 s'il est identique à chaque pas.</param>
    /// <param name="MaxOpponentPoseErrorMeters">
    /// Écart maximal de position d'une IA entre la course enregistrée et le rejeu, aux pas où l'IA vient d'avancer (<paramref name="FreshPoses"/> poses) : la pose
    /// publiée est alors l'état exact de sa simulation. Aux autres pas, elle est celle de son dernier pas (les IA avancent à 550 Hz, la session à 1 000 Hz) ;
    /// le rejeu, lui, la donne à l'instant du pas : l'écart à cet escalier est <paramref name="MaxStairErrorMeters"/>.
    /// </param>
    public sealed record Result(int Steps, int PlayerStatesCompared, int FirstPlayerMismatchStep, float MaxOpponentPoseErrorMeters, int MaxOpponentErrorStep,
        int MaxOpponentErrorCar, int OpponentPosesCompared, int ContactEntries, int ContactsWithImpulse, int Wakes, int EffectApplications, int Participants,
        int RecordedStates, long FileBytes, bool RaceHasRain, bool RaceHasRubber, long RecordedDropped, float MaxPlayerPositionErrorMeters, float MaxStairErrorMeters, int FreshPoses);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Replay hybride : {message}.");
    }

    public static Result Run(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup dry, double seconds = 60)
    {
        StageSetup stage = dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        VehicleSpecs carSpecs = specs;
        IDriverCommandSource NewDriver(float pace) => new AiDriver(in carSpecs, line, capability, pace);

        // Le joueur part au fond de la grille : il rattrape les IA, plus lentes, par l'arrière.
        VehicleSpawn nominal = stage.GetSpawn(in specs, out _);
        VehicleSpawn[] grid = GridSpawns.Behind(stage, nominal, OpponentCount + 1);
        VehicleSpawn playerSpawn = grid[OpponentCount];
        OpponentRequest[] requests = [.. grid.Take(OpponentCount).Select(spawn => new OpponentRequest(configuration, specs, spawn, null))];

        ReplayRecorder commands = new(NewDriver(PlayerPace), growOnDemand: true);
        ComposedSession recording = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(Hz),
            DriverOverride: commands, RubberLevel: 1f, Opponents: requests, Race: LocalRaceComposer.Attach, OpponentDriverFactory: _ => NewDriver(OpponentPace)));
        PhysicsSession session = recording.Session;
        Require(recording.Water is not null && recording.Rubber is not null, "la pluie et la gomme doivent être actives");
        commands.RubberStartProvider = () => session.AttemptRubber;
        HybridReplayRecorder hybrid = new();
        hybrid.Prefill(Hz, 1 + OpponentCount, (int)seconds + 20);
        session.HybridRecorder = hybrid;
        ISimulationStateStore store = (ISimulationStateStore)recording.Solver;
        byte[] buffer = new byte[store.StateSizeBytes];
        int steps = (int)(seconds * Hz);

        // ---- Enregistrement : l'état du joueur à chaque pas (empreinte) et les poses publiées des IA.
        byte[] playerHashes = new byte[(steps + 1) * 32];
        Vector3[] playerPositions = new Vector3[steps + 1];
        Vector3[] opponentPositions = new Vector3[(steps + 1) * OpponentCount];
        bool[] fresh = new bool[(steps + 1) * OpponentCount];
        PublishedStep published = session.Reset(in playerSpawn);
        Capture(0, in published);
        for (int step = 1; step <= steps; step++)
        {
            published = session.Advance();
            Capture(step, in published);
            if (step % 100 == 0) hybrid.Replenish();
        }
        Require(published.OpponentCount == OpponentCount, $"{published.OpponentCount} IA publiées au lieu de {OpponentCount}");

        void Capture(int step, in PublishedStep at)
        {
            store.SaveState(buffer);
            SHA256.HashData(buffer, playerHashes.AsSpan(step * 32, 32));
            playerPositions[step] = at.Vehicle.State.PositionMeters;
            for (int i = 0; i < OpponentCount; i++)
            {
                int at2 = step * OpponentCount + i;
                opponentPositions[at2] = at.Opponents[i].PositionMeters;
                // La pose publiée change à chaque pas où l'IA a avancé au pas précédent ; sinon elle répète la précédente.
                fresh[at2] = step > 0 && opponentPositions[at2] != opponentPositions[at2 - OpponentCount];
            }
        }

        // ---- Fichier : le reset ferme l'essai, les commandes et les sections hybrides partent dans un replay, écrit puis relu.
        session.Reset(in playerSpawn);
        Require(commands.TryTakeCompleted(out RecordedAttempt attempt), "aucun essai des commandes");
        Require(hybrid.TryTakeCompleted(out HybridAttempt? hybridAttempt) && hybridAttempt is not null, "aucun essai hybride");
        string vehicleSha = ReplayHash.Sha256Hex("véhicule"), stageSha = ReplayHash.Sha256Hex("circuit");
        ReplayHeader header = new ReplayHeader
        {
            VehicleId = vehicleId, StageId = StageId, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha, PhysicsHz = Hz, Origin = ReplayOrigin.Player
        }.With(ReplayConditions.Of(stage));
        List<HybridParticipant> participants = [];
        if (session.PlayerDescription is { } playerDescription)
            participants.Add(new HybridParticipant(0, vehicleId, "", vehicleSha, HybridParticipant.ToBytes(in playerDescription)));
        for (int id = 1; id <= OpponentCount; id++)
            if (hybrid.Description(id) is { } description) participants.Add(new HybridParticipant((byte)id, vehicleId, "", vehicleSha, HybridParticipant.ToBytes(in description)));
        ReplayFile file = commands.ToFile(in attempt, header, in playerSpawn, attempt.RubberStart, 1f);
        file.Hybrid = hybrid.ToData(hybridAttempt!, participants, session.TrackFootprint);
        long recordedDropped = hybrid.Dropped;
        HybridReplayData data = file.Hybrid;
        session.Dispose();

        string directory = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-replay-hybride-"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "course.rgreplay");
            file.Save(path);
            long fileBytes = new FileInfo(path).Length;
            ReplayFile loaded = ReplayFile.Load(path);
            Require(loaded.Hybrid is { IsEmpty: false } && loaded.StepCount == steps, "le fichier relu doit porter les commandes et la section hybride");

            // ---- Rejeu : aucun serveur, aucune IA ; seuls le fichier et le contenu.
            ComposedSession replay = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(loaded.Header.PhysicsHz), Replay: loaded));
            Require(replay.Race?.LocalServer is null && replay.Session.OpponentCount == 0 && replay.Session.IsHybridReplay, "le rejeu ne doit composer ni serveur ni IA");
            ISimulationStateStore replayStore = (ISimulationStateStore)replay.Solver;
            Require(replayStore.StateSizeBytes == buffer.Length, "taille d'état du joueur différente au rejeu");
            int firstMismatch = -1, maxErrorStep = -1, maxErrorCar = -1, poses = 0;
            float maxError = 0f, maxPlayerError = 0f, maxStair = 0f;
            int freshPoses = 0;
            byte[] hash = new byte[32];
            PublishedStep step0 = replay.Session.Reset(loaded.Spawn);
            Compare(0, in step0);
            for (int step = 1; step <= steps; step++)
            {
                PublishedStep replayed = replay.Session.Advance();
                Compare(step, in replayed);
            }
            replay.Session.Dispose();

            void Compare(int step, in PublishedStep at)
            {
                replayStore.SaveState(buffer);
                SHA256.HashData(buffer, hash);
                if (firstMismatch < 0 && !hash.SequenceEqual(playerHashes.AsSpan(step * 32, 32))) firstMismatch = step;
                maxPlayerError = MathF.Max(maxPlayerError, Vector3.Distance(at.Vehicle.State.PositionMeters, playerPositions[step]));
                Require(at.OpponentCount == OpponentCount, $"pas {step} : {at.OpponentCount} IA publiées au rejeu");
                for (int i = 0; i < OpponentCount; i++)
                {
                    int index = step * OpponentCount + i;
                    float error = Vector3.Distance(at.Opponents[i].PositionMeters, opponentPositions[index]);
                    poses++;
                    maxStair = MathF.Max(maxStair, error);
                    if (!fresh[index]) continue;
                    freshPoses++;
                    if (error > maxError) { maxError = error; maxErrorStep = step; maxErrorCar = i + 1; }
                }
            }

            return new Result(steps, steps + 1, firstMismatch, maxError, maxErrorStep, maxErrorCar, poses, data.Contacts.Length,
                data.Contacts.Count(c => c.State.HasContact), data.Wakes.Length, data.Effects.Length, data.Participants.Count, data.States.Length, fileBytes,
                recording.Water is not null, recording.Rubber is not null, recordedDropped, maxPlayerError, maxStair, freshPoses);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
