using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.DevTools;

/// <summary>Options <c>--ai-lap … --record</c> et <c>--replay-info</c> : enregistrement et lecture d'un fichier <c>.rgreplay</c>.</summary>
internal static class ReplayScenariosTool
{
    /// <summary>Fait piloter un tour par l'IA, l'enregistre et écrit le replay ; rend le code de sortie du programme.</summary>
    public static int RecordAiLap(string vehicleId, VehicleSpecs specs, string vehicleJson, string stageId, StageSetup stage,
        string stageJson, string path)
    {
        ReplayLapRecorder.LapRecording lap = ReplayLapRecorder.RecordLap(stage, stageId, vehicleId, specs, ReplayHash.OfFile(vehicleJson), ReplayHash.OfFile(stageJson), ReplayLapRecorder.AiPace);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        lap.File.Save(path);
        ReplayIntegrity result = lap.File.Header.Integrity!.Value;
        Console.WriteLine($"Replay écrit : {path} ({new FileInfo(path).Length} octets, {lap.File.StepCount} pas, {lap.File.DurationSeconds:F1} s simulées)");
        Console.WriteLine($"Tour de l'IA : {(lap.Finished ? "terminé" : "NON terminé")} en {result.ElapsedSeconds:F3} s, {result.CheckpointsPassed} porte(s) franchie(s)");
        return lap.Finished ? 0 : 1;
    }

    /// <summary>
    /// Cherche le chrono optimal du pilote (<see cref="OptimalLapSearch"/>) et enregistre le tour retenu. Le replay contient
    /// les tours d'échauffement puis le tour lancé : le chrono de la session, lui, s'arrête à la première arrivée, donc
    /// <c>Integrity.ElapsedSeconds</c> porte le temps du tour lancé mesuré par la recherche, pas celui de la session.
    /// </summary>
    public static int RecordOptimalLap(string vehicleId, VehicleSpecs specs, string vehicleJson, string stageId, StageSetup stage,
        string stageJson, string path)
    {
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability);
        Console.WriteLine($"Chrono optimal : {result.LapSeconds:F3} s contre {result.RegularSeconds:F3} s au tour régulier " +
            $"({result.Iterations} itérations, {result.Evaluations} tours simulés en {result.ElapsedSeconds:F0} s, arrêt « {result.StopReason} »)");
        if (!result.Valid)
        {
            Console.Error.WriteLine("Aucun tour valide : le replay n'est pas écrit.");
            return 1;
        }

        ReplayRecorder? recorder = null;
        LapRun run = result.Replay(stage, in specs, driver => recorder = new ReplayRecorder(driver, 60_000));
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        ReplayHeader header = new()
        {
            VehicleId = vehicleId, StageId = stageId, VehicleConfigSha256 = ReplayHash.OfFile(vehicleJson),
            StageConfigSha256 = ReplayHash.OfFile(stageJson), PhysicsHz = PhysicsSession.ReferenceFrequencyHz,
            Origin = ReplayOrigin.VirtualDriver, PhysicsModelSignature = ReplayLapRecorder.SignatureOf(vehicleId, in specs),
            DriverParameters = new Dictionary<string, string>
            {
                ["driver"] = nameof(AiDriver), ["mode"] = "optimal",
                ["pace"] = result.Pace.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                ["warmupLaps"] = result.WarmupLaps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["lapSeconds"] = run.Seconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                ["regularSeconds"] = result.RegularSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            }
        };
        // Le résultat d'intégrité vient d'une re-simulation du fichier : elle donne la pose finale réelle.
        ReplayFile draft = recorder!.ToFile(header, in spawn);
        PublishedStep last = ReplayLapRecorder.RunSteps(stage, specs, new ReplaySource(draft), spawn, draft.StepCount)[^1];
        ReplayFile file = recorder.ToFile(header with
        {
            Integrity = new ReplayIntegrity(run.Seconds, stage.Course.CheckpointStations.Length,
                last.Vehicle.State.PositionMeters, last.Vehicle.State.Orientation)
        }, in spawn);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        file.Save(path);
        Console.WriteLine($"Replay écrit : {path} ({new FileInfo(path).Length} octets, {file.StepCount} pas, {file.DurationSeconds:F1} s simulées, " +
            $"dont {result.WarmupLaps} tour(s) d'échauffement)");
        Console.WriteLine($"Tour lancé : {run.Seconds:F3} s, {stage.Course.CheckpointStations.Length} porte(s), limites {(run.LimitsRespected ? "respectées" : "NON respectées")}");
        return run.Valid ? 0 : 1;
    }

    public static int Info(string path)
    {
        ReplayFile file;
        try { file = ReplayFile.Load(path); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Replay illisible « {path} » : {ex.Message}");
            return 2;
        }
        ReplayHeader h = file.Header;
        Console.WriteLine($"Replay {path} ({new FileInfo(path).Length} octets)");
        Console.WriteLine($"  format {h.FormatVersion}, origine {h.Origin}, solveur {h.SolverVersion}");
        Console.WriteLine($"  véhicule {h.VehicleId} (empreinte {Fingerprint(h.VehicleConfigSha256)})");
        Console.WriteLine($"  circuit {h.StageId} (empreinte {Fingerprint(h.StageConfigSha256)})");
        Console.WriteLine($"  durée {file.DurationSeconds:F3} s : {file.StepCount} pas à {h.PhysicsHz} Hz");
        foreach ((string key, string value) in h.DriverParameters.OrderBy(p => p.Key, StringComparer.Ordinal))
            Console.WriteLine($"  paramètre du pilote {key} = {value}");
        VehicleSpawn s = file.Spawn;
        Console.WriteLine($"  départ : position ({s.PositionMeters.X:F2}, {s.PositionMeters.Y:F2}, {s.PositionMeters.Z:F2}) m, rapport {s.InitialGear}");
        if (h.Integrity is { } r)
            Console.WriteLine($"  résultat enregistré : {r.ElapsedSeconds:F3} s, {r.CheckpointsPassed} porte(s), arrivée ({r.FinalPosition.X:F2}, {r.FinalPosition.Y:F2}, {r.FinalPosition.Z:F2}) m");
        else
            Console.WriteLine("  résultat enregistré : aucun");
        return 0;

        static string Fingerprint(string sha) => sha.Length == 0 ? "non fournie" : sha[..12] + "…";
    }
}
