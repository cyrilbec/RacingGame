using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « physique : » du prompt 02 du plan 108 : le mode nouveau se choisit par le manifeste (chargement, signature, trajectoire
/// optimale, planification des adversaires à 550 Hz, états et Reset). Les calculs du mode nouveau ne sont pas encore branchés : les
/// cas vérifient la sélection et la compatibilité historique, pas la dynamique.
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    private const string Porsche = "2024_porsche_992_gt3_r";

    // ---- manifestes du mode nouveau ----------------------------------------------------------------------------------

    private const string AxleJson = "{\"radialStiffnessNPerM\":300000,\"radialDampingNsPerM\":200,\"unsprungMassKg\":35," +
        "\"brushStiffnessLongitudinalNPerM2\":7000000,\"brushStiffnessLateralNPerM2\":6900000,\"carcassLongitudinalStiffnessNPerM\":250000," +
        "\"carcassLateralStiffnessNPerM\":250000,\"carcassTorsionalStiffnessNmPerRad\":600,\"brakeMount\":\"outboard\"}";

    private static readonly string ValidBlock = $"{{\"revision\":1,\"front\":{AxleJson},\"rear\":{AxleJson},\"suspension\":{{\"producer\":\"tables\"}}}}";

    /// <summary>Manifeste de la Porsche avec le bloc <paramref name="block"/> ; null garde le manifeste historique.</summary>
    private static JsonNode Manifest(string porscheManifest, string? block)
    {
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        if (block is not null) manifest["physicsModel"] = JsonNode.Parse(block);
        return manifest;
    }

    private static VehiclePackageDefinition Load(JsonNode manifest)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        return VehicleConfigLoader.LoadPackage(stream);
    }

    private static VehicleSpecs SpecsOf(string porscheManifest, bool newMode) =>
        Load(Manifest(porscheManifest, newMode ? ValidBlock : null)).Physics.ToVehicleSpecs();

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static VehicleSimulator Solver(VehicleSpecs specs, bool opponent) => AdversairesScenarios.Solver(specs, opponent);

    // ---- C1 : signature, rejeu, trajectoire --------------------------------------------------------------------------

    private static void H2()
    {
        Require(ReplayFile.CurrentFormatVersion == 5, $"H2 : format {ReplayFile.CurrentFormatVersion} au lieu de 5");
        string sha = ReplayHash.Sha256Hex("v"u8.ToArray()), stageSha = ReplayHash.Sha256Hex("s"u8.ToArray());
        ReplayHeader header = new()
        {
            VehicleId = "v", StageId = "s", PhysicsHz = 1000, VehicleConfigSha256 = sha, StageConfigSha256 = stageSha,
            Origin = ReplayOrigin.Player
        };
        Require(header.PhysicsModelSignature == "legacy", "H2 : la signature par défaut de l'en-tête n'est pas legacy");
        DriverInputs[] commands = [new() { Throttle = .5f }, new() { Throttle = .6f }];
        byte[] current = Bytes(new ReplayFile(header, default, commands));

        ReplayFile read4 = ReplayFile.Read(new MemoryStream(current));
        Require(read4.Header.FormatVersion == 5 && read4.Header.PhysicsModelSignature == "legacy", "H2 : un fichier écrit est de format 5 et legacy");
        string mixed = "m6|opp=550|a:1,b:0";        ReplayFile signed = ReplayFile.Read(new MemoryStream(Bytes(new ReplayFile(header with { PhysicsModelSignature = mixed }, default, commands))));
        Require(signed.Header.PhysicsModelSignature == mixed, "H2 : la signature ne survit pas à l'aller-retour");

        // Un rejeu d'avant le bloc : format 3, sans signature, lu legacy et accepté sur une grille historique.
        byte[] old = ToVersion3(current, read4.StepCount);
        ReplayFile read3 = ReplayFile.Read(new MemoryStream(old));
        Require(read3.Header.FormatVersion == 3 && read3.Header.PhysicsModelSignature == "legacy", "H2 : le format 3 n'est pas lu legacy");
        Require(read3.Header.VehicleId == "v" && read3.Header.StageId == "s" && read3.Header.PhysicsHz == 1000 &&
                read3.Header.VehicleConfigSha256 == sha && read3.Header.StageConfigSha256 == stageSha &&
                read3.StepCount == 2 && read3.Commands[1].Throttle == .6f, "H2 : le contenu du format 3 a changé à la lecture");
        ReplayVerdict verdict = ReplayCompatibility.Check(read3.Header, ReplayEnvironment.Current("v", "s", sha, stageSha, 1000));
        Require(verdict.Kind == ReplayVerdictKind.Exact, $"H2 : le rejeu d'avant le bloc doit être Exact sur une grille historique ({verdict.Kind} : {verdict.Message})");

        foreach (ushort version in new ushort[] { 2, 6 })
        {
            byte[] wrong = (byte[])current.Clone();
            BitConverter.TryWriteBytes(wrong.AsSpan(4), version);
            Require(Throws<InvalidDataException>(() => ReplayFile.Read(new MemoryStream(wrong))), $"H2 : la version {version} doit être refusée");
        }
    }

    private static byte[] Bytes(ReplayFile file)
    {
        using MemoryStream stream = new();
        file.Write(stream);
        return stream.ToArray();
    }

    /// <summary>Réécrit un fichier de format 5 en format 3 : charge utile sans la chaîne de signature ni les plans du douzième mot (palette hybride, derniers octets ; une plage par pas ici), conteneur de version 3.</summary>
    private static byte[] ToVersion3(byte[] current, int runs)
    {
        const int container = 48;
        using BrotliStream brotli = new(new MemoryStream(current, container, current.Length - container), CompressionMode.Decompress);
        using MemoryStream decoded = new();
        brotli.CopyTo(decoded);
        byte[] payload = decoded.ToArray();
        using BinaryReader reader = new(new MemoryStream(payload), System.Text.Encoding.UTF8);
        for (int i = 0; i < 5; i++) reader.ReadString(); // véhicule, circuit, deux empreintes, révision du solveur
        int start = (int)reader.BaseStream.Position;
        reader.ReadString();
        int end = (int)reader.BaseStream.Position;
        byte[] old = [.. payload.AsSpan(0, start), .. payload.AsSpan(end, payload.Length - end - 4 * runs)];
        using MemoryStream packed = new();
        using (BrotliStream encoder = new(packed, CompressionLevel.Fastest, leaveOpen: true)) encoder.Write(old);
        byte[] compressed = packed.ToArray();
        byte[] file = new byte[container + compressed.Length];
        "RGRP"u8.CopyTo(file);
        BitConverter.TryWriteBytes(file.AsSpan(4), (ushort)3);
        BitConverter.TryWriteBytes(file.AsSpan(6), (ushort)1);
        BitConverter.TryWriteBytes(file.AsSpan(8), (uint)old.Length);
        BitConverter.TryWriteBytes(file.AsSpan(12), (uint)compressed.Length);
        SHA256.HashData(old).CopyTo(file.AsSpan(16));
        compressed.CopyTo(file.AsSpan(container));
        return file;
    }

    private static void H3()
    {
        string signature = ExpectedSignature(1, "2024_porsche_992_gt3_r", "mercedes_amg_gt3");
        if (signature != "m6|opp=550|2024_porsche_992_gt3_r:1,mercedes_amg_gt3:1" || ExpectedSignature(1) != "legacy")
            throw new InvalidOperationException($"H3 : forme de signature de référence incohérente avec C1 ({signature}).");
        Require(PhysicsModelSignature.Build([new("2024_porsche_992_gt3_r", 1), new("mercedes_amg_gt3", 1)]) == signature,
            "H3 : PhysicsModelSignature.Build s'écarte de la forme de C1");
        Require(PhysicsModelSignature.Build([]) == "legacy" && PhysicsModelSignature.Build([new("a", 0), new("b", 0)]) == "legacy",
            "H3 : une grille historique doit porter legacy");
        Require(PhysicsModelSignature.Build([new("a", 1), new("b", 0)]) == "m6|opp=550|a:1,b:0",
            "H3 : une grille mixte garde l'ordre de grille, joueur d'abord, et la révision 0 de l'historique");

        string sha = ReplayHash.Sha256Hex("v"u8.ToArray()), stageSha = ReplayHash.Sha256Hex("s"u8.ToArray());
        ReplayHeader Header(string signatureOf) => new()
        {
            VehicleId = "v", StageId = "s", PhysicsHz = 1000, VehicleConfigSha256 = sha, StageConfigSha256 = stageSha, PhysicsModelSignature = signatureOf
        };
        ReplayEnvironment Environment(string signatureOf) => ReplayEnvironment.Current("v", "s", sha, stageSha, 1000, signatureOf);
        foreach ((string recorded, string session) in new[] { (signature, "legacy"), ("legacy", signature), (signature, "m6|opp=550|2024_porsche_992_gt3_r:1") })
        {
            ReplayVerdict refusal = ReplayCompatibility.Check(Header(recorded), Environment(session));
            Require(refusal.Kind == ReplayVerdictKind.Refus && refusal.Message.Contains(recorded, StringComparison.Ordinal) &&
                    refusal.Message.Contains(session, StringComparison.Ordinal),
                $"H3 : « {recorded} » lu par « {session} » doit être refusé en nommant les deux signatures ({refusal.Kind} : {refusal.Message})");
        }
        Require(ReplayCompatibility.Check(Header(signature), Environment(signature)).Kind == ReplayVerdictKind.Exact &&
                ReplayCompatibility.Check(Header("legacy"), Environment("legacy")).Kind == ReplayVerdictKind.Exact,
            "H3 : deux signatures égales doivent être Exact");
        // Changer un paramètre du bloc (empreinte du véhicule) avertit ; changer de mode refuse même avec la même empreinte.
        ReplayVerdict warning = ReplayCompatibility.Check(Header(signature),
            Environment(signature) with { VehicleConfigSha256 = ReplayHash.Sha256Hex("w"u8.ToArray()) });
        Require(warning.Kind == ReplayVerdictKind.Avertissement, $"H3 : une empreinte de configuration différente doit avertir ({warning.Kind})");
    }

    /// <summary>
    /// Le chargeur refuse chaque manifeste et nomme le chemin JSON ; un bloc valide se charge, un bloc retiré rend l'historique.
    /// </summary>
    private static void H4(string porscheManifest)
    {
        string front = AxleJson, rear = AxleJson;
        List<(string Name, string Block, string Path, Action<JsonNode>? Mutate)> cases =
        [
            ("revision inconnue", "{\"revision\":99,\"front\":{},\"rear\":{}}", "physicsModel.revision", null),
            ("front absent", "{\"revision\":1,\"rear\":{}}", "physicsModel.front", null),
            ("paramètre dérivé saisi", "{\"revision\":1,\"front\":{\"peakSlipAngleDegrees\":8.0},\"rear\":{}}", "physicsModel.front.peakSlipAngleDegrees", null),
            ("revision nulle", "{\"revision\":0,\"front\":{},\"rear\":{}}", "physicsModel.revision", null),
            ("revision absente", $"{{\"front\":{front},\"rear\":{rear}}}", "physicsModel.revision", null),
            ("premier paramètre manquant", "{\"revision\":1,\"front\":{},\"rear\":{}}", "physicsModel.front.radialStiffnessNPerM", null),
            ("essieu arrière incomplet", $"{{\"revision\":1,\"front\":{front},\"rear\":{{}}}}", "physicsModel.rear.radialStiffnessNPerM", null),
            ("paramètre hors plage", $"{{\"revision\":1,\"front\":{front.Replace("300000", "5")},\"rear\":{rear}}}", "physicsModel.front.radialStiffnessNPerM", null),
            ("paramètre sans essai d'identification", $"{{\"revision\":1,\"front\":{front[..^1]},\"carcassLongitudinalDampingNsPerM\":1}},\"rear\":{rear}}}", "physicsModel.front.carcassLongitudinalDampingNsPerM", null),
            ("clé inconnue du bloc", $"{{\"revision\":1,\"front\":{front},\"rear\":{rear},\"gripFactor\":1}}", "physicsModel.gripFactor", null),
            ("producteur de liaisons non disponible", $"{{\"revision\":1,\"front\":{front},\"rear\":{rear},\"suspension\":{{\"producer\":\"linkage\"}}}}", "physicsModel.suspension.producer", null),
            ("tables de cinématique absentes", ValidBlock, "physicsModel.suspension",
                manifest => manifest["physics"]!["suspension"]!["front"]!.AsObject().Remove("kinematics"))
        ];
        foreach (string derived in new[] { "peakSlipAngleDegrees", "peakSlipAngleLoadExponent", "longitudinalRelaxationLengthMeters", "lateralRelaxationLengthMeters",
                     "staticGripMultiplier", "longitudinalSlipStiffness", "carcassLateralDampingRatio", "roadTorqueRetention" })
            cases.Add(($"dérivé {derived}", $"{{\"revision\":1,\"front\":{front},\"rear\":{rear[..^1]},\"{derived}\":1}}}}", $"physicsModel.rear.{derived}", null));

        List<string> failures = [];
        foreach ((string name, string block, string path, Action<JsonNode>? mutate) in cases)
        {
            JsonNode manifest = Manifest(porscheManifest, block);
            mutate?.Invoke(manifest);
            try
            {
                Load(manifest);
                failures.Add($"{name} : manifeste accepté");
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException or ArgumentException)
            {
                if (!ex.Message.Contains(path, StringComparison.Ordinal))
                    failures.Add($"{name} : refus sans le chemin {path} ({ex.Message.Split('\n')[0]})");
            }
        }
        if (failures.Count > 0)
            throw new InvalidOperationException($"H4 : {string.Join(" ; ", failures)}.");

        // Les trois premières erreurs sont distinctes, et un bloc valide ou absent se charge.
        string[] messages = [.. cases.Take(3).Select(c => { try { Load(Manifest(porscheManifest, c.Block)); return ""; } catch (InvalidDataException e) { return e.Message; } })];
        Require(messages.Distinct().Count() == 3 && messages[0].Contains("99", StringComparison.Ordinal) && messages[0].Contains(PhysicsModelRevision.Current.ToString(), StringComparison.Ordinal),
            $"H4 : les trois refus doivent être distincts et la révision refusée nommer la valeur lue et la révision connue ({string.Join(" | ", messages)})");
        VehiclePackageDefinition valid = Load(Manifest(porscheManifest, ValidBlock));
        PhysicsModelSpecs model = valid.Physics.ToVehicleSpecs().PhysicsModel ?? throw new InvalidOperationException("H4 : un bloc valide n'atteint pas VehicleSpecs.PhysicsModel.");
        Require(model.Revision == 1 && model.Front.RadialStiffnessNPerM == 300000f && model.Rear.CarcassTorsionalStiffnessNmPerRad == 600f &&
                model.Front.BrakeInboard == false && model.SuspensionProducer == PhysicsModelSuspensionProducer.Tables &&
                PhysicsModelConfiguration.RevisionOf(valid.Physics) == 1,
            "H4 : les paramètres lus du bloc ne sont pas ceux du manifeste");
        Require(Load(Manifest(porscheManifest, null)).Physics.ToVehicleSpecs().PhysicsModel is null &&
                Load(Manifest(porscheManifest, "{\"revision\":1,\"front\":" + front + ",\"rear\":" + rear + "}")).Physics.ToVehicleSpecs().PhysicsModel!.SuspensionProducer == PhysicsModelSuspensionProducer.Historical,
            "H4 : sans bloc le mode est historique, sans suspension le producteur est historique");
    }

    /// <summary>Plan 109, prompt 11 : le producteur « linkage » du manifeste.</summary>
    private static void H4Linkage(string porscheManifest)
    {
        static void Link(JsonNode manifest, string kind = "rigid", float massKg = 90f)
        {
            JsonObject linked = new() { ["kind"] = kind, ["trackMeters"] = 1.5f, ["axleMassKg"] = massKg, ["axleRollInertiaKgM2"] = 40f, ["guidance"] = "watt", ["bodyEndHeightMeters"] = .33f };
            manifest["physics"]!["suspension"]!["rear"]!["kinematics"]!["linked"] = linked;
        }
        string linkage = ValidBlock.Replace("\"tables\"", "\"linkage\"", StringComparison.Ordinal);
        JsonNode accepted = Manifest(porscheManifest, linkage);
        Link(accepted);
        VehiclePackageDefinition package = Load(accepted);
        VehicleSpecs specs = package.Physics.ToVehicleSpecs();
        Require(specs.PhysicsModel?.SuspensionProducer == PhysicsModelSuspensionProducer.Linkage && specs.RearSuspension?.Kinematics?.Linked is { Kind: Suspension.LinkedAxleKind.Rigid, AxleMassKg: 90f },
            "H4b : le producteur linkage et l'essieu lié doivent atteindre VehicleSpecs");
        Require(specs.FrontSuspension?.Kinematics?.Linked is null, "H4b : l'essieu avant reste indépendant");
        (string Name, JsonNode Manifest, string Path)[] refused =
        [
            ("linkage sans essieu lié", Manifest(porscheManifest, linkage), "physicsModel.suspension.producer"),
            ("tables avec un essieu lié", WithLink(Manifest(porscheManifest, ValidBlock)), "physicsModel.suspension.producer"),
            ("pont rigide sans masse", WithLink(Manifest(porscheManifest, linkage), massKg: 0f), "linked"),
            ("genre inconnu", WithLink(Manifest(porscheManifest, linkage), kind: "solid"), "linked.kind")
        ];
        foreach ((string name, JsonNode manifest, string path) in refused)
        {
            try
            {
                Load(manifest);
                throw new InvalidOperationException($"H4b : {name} : manifeste accepté");
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or ArgumentException)
            {
                Require(ex.Message.Contains(path, StringComparison.Ordinal), $"H4b : {name} : refus sans le chemin {path} ({ex.Message.Split('\n')[0]})");
            }
        }
        JsonNode WithLink(JsonNode manifest, string kind = "rigid", float massKg = 90f) { Link(manifest, kind, massKg); return manifest; }
    }

    private static void H5(string porscheManifest)
    {
        VehicleSpecs hist = SpecsOf(porscheManifest, false), modern = SpecsOf(porscheManifest, true);
        const int hz = 1000, ticks = 1500, cars = 9;
        // Joueur nouveau ; adversaires 0, 2, 4, 6 nouveaux, 1, 3, 5, 7 historiques (voitures 1 à 8 de la grille).
        VehicleSpecs[] mixed = [.. Enumerable.Range(0, cars).Select(car => car == 0 || car % 2 == 1 ? modern : hist)];
        VehicleSpecs[] allHistorical = [.. Enumerable.Repeat(hist, cars)];
        var maneuver = AdversairesScenarios.Find("acceleration-en-virage-antipatinage");
        IDriverCommandSource Driver(int car) => new AdversairesScenarios.ManeuverDriver(maneuver, hist.SteeringRatio);

        (List<string> Hashes, List<byte[]> Opponents, byte[] State, long Parallel, OpponentScheduler? Scheduler) Run(VehicleSpecs[] grid, int workers)
        {
            PhysicsSession session = BuildGrid(grid, hz, workers, Driver);
            List<string> hashes = [];
            List<byte[]> opponents = [];
            for (int tick = 0; tick < ticks; tick++)
            {
                PublishedStep step = session.Advance();
                hashes.Add(PasLegerScenarios.Hash(in step) + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
                opponents.Add(PasLegerScenarios.OpponentBytes(in step));
            }
            byte[] state = new byte[session.StateSizeBytes];
            session.SaveState(state);
            return (hashes, opponents, state, session.ParallelOpponentSteps, session.Scheduler);
        }

        var serial = Run(mixed, 0);
        var parallel = Run(mixed, 2);
        var reference = Run(allHistorical, 0);
        OpponentScheduler scheduler = serial.Scheduler ?? throw new InvalidOperationException("H5 : aucun adversaire planifié dans la grille mixte");
        for (int opponent = 0; opponent < cars - 1; opponent++)
            Require(scheduler.IsScheduled(opponent) == (opponent % 2 == 0), $"H5 : l'adversaire {opponent} est {(scheduler.IsScheduled(opponent) ? "planifié" : "historique")} contre le mode attendu");
        Require(reference.Scheduler is null, "H5 : une grille historique ne doit pas porter de planification");
        Require(parallel.Parallel > 0, "H5 : le passage à 2 travailleurs n'a fait aucun pas parallèle");
        for (int tick = 0; tick < ticks; tick++)
            Require(serial.Hashes[tick] == parallel.Hashes[tick], $"H5 : série et parallèle diffèrent au tick {tick + 1}");
        Require(serial.State.AsSpan().SequenceEqual(parallel.State), "H5 : état final différent entre série et parallèle");
        // Les voitures historiques d'une grille mixte donnent les bits d'une grille entièrement historique.
        int stride = serial.Opponents[0].Length / (cars - 1);
        bool modeDiffers = false;
        for (int tick = 0; tick < ticks; tick++)
            for (int opponent = 0; opponent < cars - 1; opponent++)
            {
                bool same = serial.Opponents[tick].AsSpan(opponent * stride, stride).SequenceEqual(reference.Opponents[tick].AsSpan(opponent * stride, stride));
                if (opponent % 2 == 1) Require(same, $"H5 : l'adversaire historique {opponent} diffère de la grille historique au tick {tick + 1}");
                else modeDiffers |= !same;
            }
        Require(modeDiffers, "H5 : les adversaires du mode nouveau avancent comme des historiques (planification à 550 Hz sans effet)");
    }

    /// <summary>Session d'une grille de voitures (joueur d'abord) espacées de 200 m, un pilote par voiture.</summary>
    private static PhysicsSession BuildGrid(VehicleSpecs[] cars, int hz, int workers, Func<int, IDriverCommandSource> driver)
    {
        PhysicsSession session = new(Solver(cars[0], opponent: false), driver(0), rate: new SimulationRate(hz));
        for (int car = 1; car < cars.Length; car++)
            session.AddOpponent(Solver(cars[car], opponent: true), driver(car), AdversairesScenarios.Pose(cars[car], 0f, 200f * car));
        session.ConfigureOpponentWorkers(workers);
        session.Reset(AdversairesScenarios.Pose(cars[0], 0f, 0f));
        return session;
    }

    private static void H6()
    {
        OptimalTrajectory Trajectory(string? signature) => new()
        {
            StageId = "sebring", VehicleId = Porsche, SourceHash = "0", LineOffsetsMeters = [0f], TargetSpeedMps = [10f],
            SteerFeedforwardRad = [0f], LongitudinalFeedforward = [0f], ReferenceCurvature = [0f],
            Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 50f), LocalOptimality = new OptimalLocalOptimality(1, 1f, 1f, 1f, 1f, 0d),
            ModelSignature = signature
        };
        string folder = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-h6-"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "old.optimal.json");
            OptimalTrajectoryFile.Save(path, Trajectory("legacy"));
            JsonNode written = JsonNode.Parse(File.ReadAllText(path))!;
            Require(written.AsObject().Remove("modelSignature"), "H6 : le fichier écrit ne porte pas modelSignature");
            File.WriteAllText(path, written.ToJsonString());
            OptimalTrajectory legacy = OptimalTrajectoryFile.Load(path);
            Require(OptimalTrajectoryFile.SignatureOf(legacy) == "legacy", "H6 : un fichier sans ModelSignature doit être lu legacy");

            string modern = PhysicsModelSignature.Build([new(Porsche, 1)]);
            Require(OptimalTrajectoryFile.IsUsable(legacy, "legacy", out string? none) && none is null, "H6 : le fichier legacy doit servir une voiture historique");
            Require(!OptimalTrajectoryFile.IsUsable(legacy, modern, out string? warning) && warning is not null &&
                    warning.Contains("legacy", StringComparison.Ordinal) && warning.Contains(modern, StringComparison.Ordinal) &&
                    warning.Contains("--ai-optimal-refine", StringComparison.Ordinal),
                $"H6 : un fichier sans ModelSignature doit être ignoré par une voiture du mode nouveau, avec l'avertissement nommant les deux modes ({warning})");
            // Le fichier régénéré pour la voiture basculée porte sa signature et ne sert plus l'historique.
            string regenerated = Path.Combine(folder, "new.optimal.json");
            OptimalTrajectoryFile.Save(regenerated, Trajectory(modern));
            OptimalTrajectory loaded = OptimalTrajectoryFile.Load(regenerated);
            Require(loaded.ModelSignature == modern && OptimalTrajectoryFile.IsUsable(loaded, modern, out _) && !OptimalTrajectoryFile.IsUsable(loaded, "legacy", out _),
                "H6 : la signature du fichier régénéré ne survit pas à l'écriture ou ne distingue pas les modes");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    private static void H7(string porscheManifest)
    {
        string original = Manifest(porscheManifest, null).ToJsonString();
        JsonNode withBlock = Manifest(porscheManifest, ValidBlock);
        Require(Load(withBlock).Physics.ToVehicleSpecs().PhysicsModel is not null, "H7 : le bloc n'est pas pris en compte avant le retour arrière");
        // Retour arrière : retirer le bloc, recomposer.
        Require(withBlock.AsObject().Remove("physicsModel") && withBlock.ToJsonString() == original, "H7 : le manifeste sans bloc n'est pas celui d'origine");
        VehiclePackageDefinition recomposed = Load(withBlock);
        VehicleSpecs specs = recomposed.Physics.ToVehicleSpecs();
        Require(specs.PhysicsModel is null && PhysicsModelConfiguration.RevisionOf(recomposed.Physics) == 0, "H7 : le mode n'est pas redevenu historique");
        JsonNode reference = JsonNode.Parse(File.ReadAllText(SolverFingerprintScenarios.ReferenceFile()))!;
        List<string> failures = [];
        foreach (int hz in SolverFingerprintScenarios.Rates)
            foreach (SolverFingerprintScenarios.Maneuver maneuver in SolverFingerprintScenarios.Maneuvers)
            {
                SolverFingerprintScenarios.Result result = SolverFingerprintScenarios.Fingerprint(specs, maneuver, hz);
                JsonNode? entry = reference["fingerprints"]?.AsArray().FirstOrDefault(e =>
                    (string?)e?["vehicle"] == Porsche && (int?)e?["hz"] == hz && (string?)e?["maneuver"] == maneuver.Name);
                if (entry is null || (string?)entry["sha256"] != result.Sha256 || (int?)entry["steps"] != result.Steps)
                    failures.Add($"{hz} Hz {maneuver.Name}");
            }
        Require(failures.Count == 0, $"H7 : après retour arrière, empreintes différentes de solver.json : {string.Join(", ", failures)}");
        Require(SolverRevision.Current == 11, $"H7 : SolverRevision {SolverRevision.Current} au lieu de 11");
    }

    private static void H8(string porscheManifest)
    {
        VehicleSpecs hist = SpecsOf(porscheManifest, false), modern = SpecsOf(porscheManifest, true);
        VehicleSimulator car = Solver(modern, opponent: false);
        VehicleSimulator twin = Solver(modern, opponent: false), old = Solver(hist, opponent: false);
        Require(car.ModelState is { Revision: 1 } && car.PhysicsModelRevision == 1 && old.ModelState is null && old.PhysicsModelRevision == 0,
            "H8 : le mode de chaque voiture n'est pas celui de son manifeste");
        VehicleSpawn spawn = AdversairesScenarios.Pose(modern, 0f, 0f);
        car.Reset(spawn); twin.Reset(spawn); old.Reset(AdversairesScenarios.Pose(hist, 0f, 0f));
        Simulation.PhysicsModelState state = car.ModelState!;
        Require(AllZero(state), "H8 : les états du mode nouveau ne sont pas à leur valeur initiale après Reset");

        // Un état non nul se sauve, se perd au Reset, se restaure au bit près.
        state.WheelTravelMeters[2] = .031f; state.WheelTravelRateMps[1] = -.4f; state.CarcassDeflectionMeters[5] = .0009f;
        state.CarcassTwistRadians[3] = .02f; state.MountCompliance[7] = 1.5e-4f; state.SubRateSeconds = .0031; state.SubRatePhase = 2;
        byte[] saved = new byte[car.StateSizeBytes];
        car.SaveState(saved);
        Require(car.StateSizeBytes == old.StateSizeBytes + state.SizeBytes, $"H8 : l'état du mode nouveau doit ajouter {state.SizeBytes} octets à celui de l'historique");
        car.Reset(spawn);
        Require(AllZero(car.ModelState!), "H8 : Reset ne remet pas les états du mode nouveau à zéro");
        car.LoadState(saved);
        byte[] restored = new byte[car.StateSizeBytes];
        car.SaveState(restored);
        Require(saved.AsSpan().SequenceEqual(restored) && car.ModelState!.WheelTravelMeters[2] == .031f && car.ModelState.SubRatePhase == 2,
            "H8 : LoadState ne restitue pas l'état du mode nouveau au bit près");
        twin.LoadState(saved);
        Require(twin.ModelState!.CarcassTwistRadians[3] == .02f, "H8 : une autre voiture du même mode doit pouvoir charger cet état");

        // Refus, sans écriture : état nouveau dans une voiture historique, état historique ou d'une autre révision dans une voiture nouvelle.
        byte[] oldBefore = new byte[old.StateSizeBytes];
        old.SaveState(oldBefore);
        ExpectInvalid(() => old.LoadState(saved), "H8 : une voiture historique doit refuser l'état d'une voiture du mode nouveau");
        byte[] oldAfter = new byte[old.StateSizeBytes];
        old.SaveState(oldAfter);
        Require(oldBefore.AsSpan().SequenceEqual(oldAfter), "H8 : le refus d'un état nouveau a modifié la voiture historique");
        Require(Throws<ArgumentException>(() => car.LoadState(oldBefore)), "H8 : une voiture nouvelle doit refuser un état trop court (historique)");
        ExpectInvalid(() => car.LoadState(new byte[car.StateSizeBytes]), "H8 : une voiture nouvelle doit refuser un état sans bloc du mode nouveau");
        byte[] otherRevision = (byte[])saved.Clone();
        BitConverter.TryWriteBytes(otherRevision.AsSpan(car.StateSizeBytes - state.SizeBytes + sizeof(int)), 2);
        ExpectInvalid(() => car.LoadState(otherRevision), "H8 : une révision différente du mode nouveau doit être refusée");
        Require(car.ModelState!.WheelTravelMeters[2] == .031f, "H8 : un refus a modifié l'état de la voiture");

        // Session : l'état du mode de chaque voiture et la planification se sauvent et se restaurent.
        VehicleSpecs[] grid = [modern, modern, hist, modern];
        var driver = new AdversairesScenarios.ConstantDriver(new DriverInputs { Throttle = .5f, RequestedGear = 1 });
        PhysicsSession session = BuildGrid(grid, 1000, 0, _ => driver);
        for (int i = 0; i < 300; i++) session.Advance();
        byte[] snapshot = new byte[session.StateSizeBytes];
        session.SaveState(snapshot);
        // Le compteur de ticks de la session n'est pas sauvegardé (compteur de course) : on compare les adversaires et l'état final.
        List<string> expected = [];
        for (int i = 0; i < 200; i++) { PublishedStep step = session.Advance(); expected.Add(Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step)))); }
        byte[] after = new byte[session.StateSizeBytes];
        session.SaveState(after);
        session.LoadState(snapshot);
        for (int i = 0; i < 200; i++)
        {
            PublishedStep step = session.Advance();
            Require(expected[i] == Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))),
                $"H8 : après LoadState de la session, le tick {i + 1} diffère (planification ou états non restaurés)");
        }
        byte[] replayed = new byte[session.StateSizeBytes];
        session.SaveState(replayed);
        Require(after.AsSpan().SequenceEqual(replayed), "H8 : l'état de la session après LoadState et 200 ticks diffère de l'état du premier passage");
    }

    internal static bool AllZero(Simulation.PhysicsModelState state) =>
        state.WheelTravelMeters.Concat(state.WheelTravelRateMps).Concat(state.CarcassDeflectionMeters).Concat(state.CarcassTwistRadians)
            .Concat(state.MountCompliance).All(value => value == 0f) && state.SubRateSeconds == 0d && state.SubRatePhase == 0;

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
    }

    private static void ExpectInvalid(Action action, string message) => Require(Throws<InvalidDataException>(action), message);

    // ---- C2 --------------------------------------------------------------------------------------------------------

    /// <summary>Solveur d'adversaire du mode nouveau qui note le pas de chaque appel à <see cref="Step"/>.</summary>
    private sealed class StepProbe(VehicleSimulator inner) : IVehicleSimulation, IPhysicsModelSource
    {
        public readonly List<float> Steps = [];
        public int PhysicsModelRevision => inner.PhysicsModelRevision;
        public VehicleFrame Reset(in VehicleSpawn spawn) { Steps.Clear(); return inner.Reset(in spawn); }
        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) { Steps.Add(fixedDeltaSeconds); return inner.Step(fixedDeltaSeconds, in command); }
    }

    /// <summary>Mesure la planification réelle de la session : appels de pas par tick, pas par adversaire, pas en ticks entiers.</summary>
    private static (int[] PerTick, int[] StepsPerCar, int[] Histogram, int MaxDt) MeasureSchedule(VehicleSpecs specs, int hz, int opponents, int ticks)
    {
        SimulationRate rate = new(hz);
        StepProbe[] probes = [.. Enumerable.Range(0, opponents).Select(_ => new StepProbe(Solver(specs, opponent: true)))];
        IDriverCommandSource still = new AdversairesScenarios.ConstantDriver(new DriverInputs { Brake = 1f, RequestedGear = 1 });
        PhysicsSession session = new(Solver(specs, opponent: false), still, rate: rate);
        for (int i = 0; i < opponents; i++) session.AddOpponent(probes[i], still, AdversairesScenarios.Pose(specs, 0f, 200f * (i + 1)));
        session.ConfigureOpponentWorkers(0);
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        Require(session.Scheduler is { } scheduler && Enumerable.Range(0, opponents).All(scheduler.IsScheduled),
            "la session ne planifie pas les adversaires du mode nouveau");
        int[] perTick = new int[ticks], histogram = new int[8];
        int calls = 0, maxDt = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            session.Advance();
            int total = probes.Sum(probe => probe.Steps.Count);
            perTick[tick] = total - calls;
            calls = total;
        }
        foreach (StepProbe probe in probes)
            foreach (float dt in probe.Steps)
            {
                int dtTicks = (int)MathF.Round(dt / rate.StepDeltaSeconds);
                Require(dt == dtTicks * rate.StepDeltaSeconds, $"pas {dt:R} s qui n'est pas un nombre entier de ticks de {rate.StepDeltaSeconds:R} s");
                histogram[Math.Min(dtTicks, histogram.Length - 1)]++;
                maxDt = Math.Max(maxDt, dtTicks);
            }
        return (perTick, [.. probes.Select(probe => probe.Steps.Count)], histogram, maxDt);
    }

    private static void S1(string porscheManifest)
    {
        (int[] perTick, int[] steps, int[] histogram, int maxDt) = PhysiqueAnalytique.Schedule(1000, 31, 4000);
        List<string> failures = [];
        if (steps.Any(s => s != 2200)) failures.Add($"pas par adversaire {steps.Min()}..{steps.Max()} au lieu de 2 200");
        if (perTick.Min() < 16 || perTick.Max() > 18) failures.Add($"voitures par tick {perTick.Min()}..{perTick.Max()} au lieu de 16 à 18");
        if (Math.Abs(perTick.Average() - 17.05) > 1e-9) failures.Add($"moyenne {perTick.Average():F4} au lieu de 17,05");
        if (histogram.Where((count, dt) => dt is not (1 or 2) && count > 0).Any() || maxDt != 2) failures.Add($"dt hors {{1, 2}} ms (maximum {maxDt})");
        // 4 000 ticks, 2 200 pas : dt moyen 4 000 / 2 200 ms par adversaire (la phase décale le premier dt d'un tick au plus).
        double meanDt = (histogram[1] + 2.0 * histogram[2]) / (histogram[1] + histogram[2]);
        if (Math.Abs(meanDt - 4000.0 / 2200) > .01) failures.Add($"dt moyen {meanDt:F4} ms au lieu de {4000.0 / 2200:F4}");
        if (failures.Count > 0) throw new InvalidOperationException($"S1 : référence de planification incohérente avec C2 : {string.Join(" ; ", failures)}.");

        // Mesure : la session du mode nouveau fait ce que la référence indépendante prédit, tick par tick.
        (int[] measuredPerTick, int[] measuredSteps, int[] measuredHistogram, int measuredMax) =
            MeasureSchedule(SpecsOf(porscheManifest, true), 1000, 31, 4000);
        if (!measuredPerTick.AsSpan().SequenceEqual(perTick)) failures.Add("voitures avancées par tick différentes de la référence");
        if (!measuredSteps.AsSpan().SequenceEqual(steps)) failures.Add($"pas par adversaire {measuredSteps.Min()}..{measuredSteps.Max()} au lieu de 2 200");
        if (!measuredHistogram.AsSpan().SequenceEqual(histogram) || measuredMax != 2) failures.Add($"dt mesurés hors {{1, 2}} ms ou histogramme différent (maximum {measuredMax} ms)");
        if (failures.Count > 0) throw new InvalidOperationException($"S1 : {string.Join(" ; ", failures)}.");
    }

    private static void S2(string porscheManifest, StageSetup dry)
    {
        const int hz = 1000;
        VehiclePackageDefinition package = Load(Manifest(porscheManifest, ValidBlock));
        VehicleSpecs specs = package.Physics.ToVehicleSpecs();
        (List<string> Publications, WaterBudget Budget, string RubberHash, long Parallel, long Serial, int Scheduled) Run(int workers)
        {
            StageSetup stage = dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
            DriverCapability capability = AiDriverScenarios.CapabilityOf(Porsche, in specs);
            RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
            IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, .8f);
            VehicleSpawn player = stage.GetSpawn(in specs, out _);
            float length = stage.Course.Road.Length;
            List<VehicleSpawn> spawns = [.. GridSpawns.Behind(stage, player, ParallelismeScenarios.GridOpponents)];
            spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 5f, 0f));
            spawns.Add(ParallelismeScenarios.OnRoad(stage, player, length - 5f, 0f));
            for (int k = 1; k <= 8; k++) spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 150f * k, k % 2 == 0 ? 2f : -2f));
            Require(spawns.Count == 31, $"S2 : {spawns.Count} poses au lieu de 31");
            OpponentRequest[] opponents = [.. spawns.Select(spawn => new OpponentRequest(package.Physics, specs, spawn, null))];
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(package.Physics, specs, stage, new SimulationRate(hz),
                DriverOverride: NewDriver(), RubberLevel: 1f, Opponents: opponents, OpponentDriverFactory: _ => NewDriver()));
            composed.Session.ConfigureOpponentWorkers(workers);
            composed.Session.Reset(composed.Spawn);
            PhysicsSession session = composed.Session;
            List<string> publications = [];
            for (long tick = 0; tick < 2L * hz;)
            {
                PublishedStep step = session.AdvanceBatch(out _);
                tick = step.Tick;
                publications.Add(PasLegerScenarios.Hash(in step) + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
            }
            Require(composed.Water is not null && composed.Rubber is not null, "S2 : la pluie et la gomme doivent être actives");
            int scheduled = session.Scheduler is { } scheduler ? Enumerable.Range(0, session.OpponentCount).Count(scheduler.IsScheduled) : 0;
            return (publications, composed.Water!.Budget, Convert.ToHexString(composed.Rubber!.Grid.ContentHash()), session.ParallelOpponentSteps, session.SerialOpponentSteps, scheduled);
        }

        var serial = Run(0);
        var parallel = Run(2);
        Require(serial.Scheduled == 31 && parallel.Scheduled == 31, $"S2 : {serial.Scheduled} adversaires planifiés sur 31");
        Require(parallel.Parallel > 0, "S2 : le passage à 2 travailleurs n'a fait aucun pas parallèle");
        Require(serial.Publications.Count == parallel.Publications.Count, $"S2 : {serial.Publications.Count} lots en série, {parallel.Publications.Count} en parallèle");
        for (int i = 0; i < serial.Publications.Count; i++)
            Require(serial.Publications[i] == parallel.Publications[i], $"S2 : publication différente au lot {i}");
        Require(serial.Budget == parallel.Budget, $"S2 : water.Budget différent ({serial.Budget} contre {parallel.Budget})");
        Require(serial.RubberHash == parallel.RubberHash, "S2 : grilles de gomme différentes en fin de parcours");
    }

    private static void S3(string porscheManifest)
    {
        VehicleSpecs[] grid = [.. Enumerable.Repeat(SpecsOf(porscheManifest, true), 32)];
        const int hz = 1000, warmUp = 5000, replay = 1000;
        var driver = new AdversairesScenarios.ConstantDriver(new DriverInputs { Throttle = .4f, RequestedGear = 1 });

        (List<string> Hashes, byte[] State, int[] Accumulators, int[] Since) RunReplay(PhysicsSession session)
        {
            List<string> hashes = [];
            for (int tick = 0; tick < replay; tick++)
            {
                PublishedStep step = session.Advance();
                hashes.Add(PasLegerScenarios.Hash(in step) + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
            }
            byte[] state = new byte[session.StateSizeBytes];
            session.SaveState(state);
            OpponentScheduler scheduler = session.Scheduler ?? throw new InvalidOperationException("S3 : session sans planification");
            return (hashes, state, [.. Enumerable.Range(0, 31).Select(scheduler.Accumulator)], [.. Enumerable.Range(0, 31).Select(scheduler.TicksSinceStep)]);
        }

        PhysicsSession first = BuildGrid(grid, hz, 0, _ => driver);
        var launch = RunReplay(first);

        PhysicsSession again = BuildGrid(grid, hz, 0, _ => driver);
        for (int tick = 0; tick < warmUp; tick++) again.Advance();
        // 5 000 ticks à 550 Hz valent 2 750 000 sur l'accumulateur, un multiple de 1 000 : l'accumulateur est revenu à sa phase, pas le compte de ticks.
        Require(Enumerable.Range(0, 31).Any(i => again.Scheduler!.TicksSinceStep(i) != 0), "S3 : la planification n'a pas avancé en 5 000 ticks");
        again.Reset(AdversairesScenarios.Pose(grid[0], 0f, 0f));
        Require(Enumerable.Range(0, 31).All(i => again.Scheduler!.Accumulator(i) == OpponentScheduler.InitialAccumulator(i, hz) && again.Scheduler.TicksSinceStep(i) == 0),
            "S3 : Reset ne remet pas les accumulateurs à (i × 618) mod F");
        var second = RunReplay(again);
        for (int tick = 0; tick < replay; tick++)
            Require(launch.Hashes[tick] == second.Hashes[tick], $"S3 : le rejeu après Reset diffère du premier lancement au tick {tick + 1}");
        Require(launch.State.AsSpan().SequenceEqual(second.State), "S3 : l'état final après Reset diffère de celui d'un premier lancement");
        Require(launch.Accumulators.AsSpan().SequenceEqual(second.Accumulators) && launch.Since.AsSpan().SequenceEqual(second.Since),
            "S3 : les accumulateurs après Reset diffèrent de ceux d'un premier lancement");
    }

    private static void S4(string porscheManifest)
    {
        List<string> failures = [];
        VehicleSpecs specs = SpecsOf(porscheManifest, true);
        foreach ((int hz, int effective, double maxDtMs) in new[] { (400, 400, 2.5), (1000, 550, 2.0), (2000, 550, 2.0) })
        {
            (_, int[] steps, _, int maxDt) = PhysiqueAnalytique.Schedule(hz, 1, hz);
            if (steps[0] != effective) failures.Add($"{hz} Hz : {steps[0]} pas par seconde au lieu de {effective}");
            double dtMs = maxDt * 1000.0 / hz;
            if (Math.Abs(dtMs - maxDtMs) > 1e-9) failures.Add($"{hz} Hz : dt maximal {dtMs} ms au lieu de {maxDtMs}");
            if (failures.Count > 0) throw new InvalidOperationException($"S4 : référence de planification incohérente avec C2 : {string.Join(" ; ", failures)}.");

            (_, int[] measuredSteps, _, int measuredMax) = MeasureSchedule(specs, hz, 1, hz);
            if (measuredSteps[0] != effective) failures.Add($"{hz} Hz : {measuredSteps[0]} pas par seconde mesurés au lieu de {effective}");
            double measuredMs = measuredMax * 1000.0 / hz;
            if (Math.Abs(measuredMs - maxDtMs) > 1e-9) failures.Add($"{hz} Hz : dt maximal mesuré {measuredMs} ms au lieu de {maxDtMs}");
        }
        if (failures.Count > 0) throw new InvalidOperationException($"S4 : {string.Join(" ; ", failures)}.");
    }
}
