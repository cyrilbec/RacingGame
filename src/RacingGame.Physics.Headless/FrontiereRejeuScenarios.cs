using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;
using HostStageCatalog = RacingGame.Frontend.Content.StageCatalog;
using HostVehicleCatalog = RacingGame.Frontend.Content.VehicleCatalog;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence du rejeu et des catalogues : <see cref="HostSettings.Vehicles"/>, <see cref="HostSettings.Stages"/>,
/// <see cref="HostSettings.StageVisual"/> et <see cref="HostCoordinates"/> égalent les catalogues et <see cref="EngineCoordinates"/> que
/// le client appelait ; <see cref="HostReplays.TryPrepare"/> égale le verdict que calculait <c>ReplayLauncher</c> (cas exact, empreinte
/// de circuit, version du solveur, fréquence, véhicule absent, identifiant invalide, fichier absent ou illisible). Valeurs relevées
/// avant migration puis figées en constantes.
/// </summary>
internal static class FrontiereRejeuScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";

    // Valeurs relevées sur les catalogues du client avant migration, puis figées.
    private const int VehicleCountReference = 4;
    private const int StageCountReference = 4;
    private const string VehicleNamesReference = "IndyCar 2026 Road|Mercedes-AMG GT3 Evo|Porsche 911 GT3 Cup (992)|Porsche 911 GT3 R (992) 2024";
    private const string StageIdsReference = "daytona|long_beach|road_atlanta|sebring";
    private const int PorscheGearsReference = 6;

    private const string WarningStageReference =
        "Rejeu possible, mais le résultat peut différer : la configuration du circuit a changé depuis l'enregistrement (empreinte SHA-256 différente).";
    private const string RefusalSolverReference =
        "Rejeu refusé : le replay a été enregistré avec la révision 99.0.0.0 du solveur, le jeu utilise la révision {0}.";
    private const string RefusalRateReference =
        "Rejeu refusé : le replay est indexé à 123 Hz, la session tourne à 1000 Hz.";

    public static void Verify()
    {
        string clientRoot = FindClientRoot();
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-frontiere-rejeu-"));
        Directory.CreateDirectory(root);
        try
        {
            DirectoryHostContent content = new(clientRoot, root);
            VerifyCatalogs(content);
            VerifyCoordinates();
            VerifyReplay(content, clientRoot, root);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void VerifyCatalogs(DirectoryHostContent content)
    {
        IContentStore store = content.AsContentStore();
        HostVehicleCatalog.Entry[] direct = HostVehicleCatalog.Discover(store);
        VehicleOption[] options = HostSettings.Vehicles(content);
        Require(options.Length == direct.Length && options.Length == VehicleCountReference, $"véhicules : {options.Length} au lieu de {VehicleCountReference}");
        for (int i = 0; i < direct.Length; i++)
        {
            HostVehicleCatalog.Entry a = direct[i];
            VehicleOption b = options[i];
            Require(a.DisplayName == b.DisplayName && a.ManifestPath == b.ManifestPath && a.ModelPath == b.ModelPath
                    && a.ForwardGearCount == b.ForwardGearCount && a.DefaultTireCompound == b.DefaultTireCompound
                    && a.FuelSimulated == b.FuelSimulated
                    && Same(a.FuelCapacityKg, b.FuelCapacityKg) && Same(a.DefaultFuelKg, b.DefaultFuelKg)
                    && Same(a.FuelDensityKgPerLiter, b.FuelDensityKgPerLiter) && Same(a.DefaultDriverKg, b.DefaultDriverKg),
                $"véhicule {i} ({a.DisplayName}) : champs différents");
            Require(a.TireCompounds.Length == b.TireCompounds.Count
                    && a.TireCompounds.Select(c => (c.Name, c.Label)).SequenceEqual(b.TireCompounds.Select(c => (c.Name, c.Label))),
                $"véhicule {i} : composés différents");
        }
        Require(string.Join("|", options.Select(o => o.DisplayName)) == VehicleNamesReference,
            $"noms des véhicules « {string.Join("|", options.Select(o => o.DisplayName))} »");
        Require(options.Single(o => o.ManifestPath == $"vehicles/{VehicleId}/vehicle.json").ForwardGearCount == PorscheGearsReference, "rapports de la Porsche");

        // Le filtre de scène et l'avertissement passent au catalogue.
        List<string> warnings = [];
        Require(HostSettings.Vehicles(content, _ => false, warnings.Add).Length == 0 && warnings.Count == VehicleCountReference,
            "véhicules : scène refusée, ni entrée ni avertissement attendu");

        HostStageCatalog.Entry[] directStages = HostStageCatalog.Discover(store);
        StageOption[] stages = HostSettings.Stages(content);
        Require(stages.Length == directStages.Length && stages.Length == StageCountReference, $"spéciales : {stages.Length} au lieu de {StageCountReference}");
        for (int i = 0; i < directStages.Length; i++)
            Require(directStages[i].Id == stages[i].Id && directStages[i].DisplayName == stages[i].DisplayName
                    && directStages[i].HasRubberMap == stages[i].HasRubberMap, $"spéciale {i} : champs différents");
        Require(string.Join("|", stages.Select(s => s.Id)) == StageIdsReference, "identifiants des spéciales");

        StageVisualLocation visual = HostSettings.StageVisual(content, StageId);
        StagePackage package = HostStageCatalog.ReadPackage(store, StageId);
        Require(visual.ScenePath == HostStageCatalog.VisualPath(StageId, package) && visual.PackageDirectory == HostStageCatalog.PackageDirectory(StageId)
                && visual.Shared == package.Visual.StartsWith("shared:", StringComparison.Ordinal), "scène visuelle de la spéciale");

        var definition = HostSettings.ReadVehiclePackage(content, $"vehicles/{VehicleId}/vehicle.json");
        var reference = HostVehicleCatalog.ReadManifest(store, $"vehicles/{VehicleId}/vehicle.json");
        Require(definition.DisplayName == reference.Definition.DisplayName && definition.Visual.Scene == reference.Definition.Visual.Scene,
            "manifeste du véhicule");


        Console.WriteLine($"  Catalogues : {options.Length} véhicules, {stages.Length} spéciale, scène « {visual.ScenePath} »");
    }

    private static void VerifyCoordinates()
    {
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        Vector3[] positions = [new(1f, 2f, 3f), new(-4.5f, 0.25f, 9f), Vector3.Zero, new(100f, -50f, 0.001f)];
        Quaternion[] rotations = [Quaternion.Identity, Quaternion.CreateFromYawPitchRoll(0.3f, -0.2f, 0.7f), new(0f, 0f, 0f, 0f),
            Quaternion.Normalize(new Quaternion(0.1f, 0.5f, -0.3f, 0.8f))];
        foreach (Vector3 p in positions)
        {
            Require(HostCoordinates.ToGodotPosition(p) == coordinates.Position(p), $"position {p}");
            Require(HostCoordinates.ToIsoPosition(p) == coordinates.ToIsoPosition(p), $"position inverse {p}");
        }
        foreach (Quaternion q in rotations)
            Require(HostCoordinates.ToGodotRotation(q) == coordinates.Rotation(q), $"rotation {q}");
        // Aller-retour du repère de Godot : (x avant, y gauche, z haut) devient (-y, z, -x).
        Require(HostCoordinates.ToGodotPosition(new Vector3(1f, 2f, 3f)) == new Vector3(-2f, 3f, -1f), "valeur figée de la conversion");
    }

    private static void VerifyReplay(DirectoryHostContent content, string clientRoot, string root)
    {
        string vehicleSha = ReplayHash.Sha256Hex(File.ReadAllBytes(Path.Combine(clientRoot, "vehicles", VehicleId, "vehicle.json")));
        string stageSha = ReplayHash.Sha256Hex(File.ReadAllBytes(Path.Combine(clientRoot, "stages", StageId, "stage.json")));
        string solver = ReplayHeader.CurrentSolverVersion;

        // Cas : exact.
        HostReplayPlayback exact = Prepare(content, root, "exact", Header(VehicleId, StageId, 400, vehicleSha, stageSha, solver), 10);
        Require(exact.Verdict == HostReplayVerdict.Exact && exact.VerdictMessage.Length == 0, $"exact : {exact.Verdict} « {exact.VerdictMessage} »");
        Require(exact.VehicleId == VehicleId && exact.StageId == StageId && exact.PhysicsHz == 400 && exact.StepCount == 10
                && exact.DurationSeconds == 10d / 400d, "exact : en-tête, pas et durée");
        Same(content, exact, vehicleSha, stageSha, 400);

        // Cas : avertissements.
        HostReplayPlayback stage = Prepare(content, root, "circuit", Header(VehicleId, StageId, 400, vehicleSha, ReplayHash.Sha256Hex("autre"), solver), 4);
        Require(stage.Verdict == HostReplayVerdict.Avertissement && stage.VerdictMessage == WarningStageReference, $"circuit : « {stage.VerdictMessage} »");

        // Démarrage d'un client (--replay) : l'hôte rend la requête complète, ou refuse.
        IHostStartup startup = new HostFactory().Startup;
        SessionStart Load(params string[] arguments) =>
            startup.LoadSessionRequest(clientRoot, content.UserDataDirectory, content.Engine, arguments);
        SessionStart started = Load("--replay", stage.FilePath);
        Require(started.ReplayPath == stage.FilePath && started.VehicleId == VehicleId && started.StageId == StageId
                && started.ReplayStartsPaused && started.ReplayVerdictMessage == WarningStageReference, "--replay : requête de la partie");
        Require(!Load("--replay", exact.FilePath).ReplayStartsPaused, "--replay exact : sans pause");
        try
        {
            Load("--replay");
            Require(false, "--replay sans fichier : refus attendu");
        }
        catch (InvalidDataException exception)
        {
            Require(exception.Message == "Aucun fichier de replay indiqué (--replay <fichier.rgreplay>).", $"--replay sans fichier : « {exception.Message} »");
        }
        string solverRefused = WriteReplay(root, "solveur", Header(VehicleId, StageId, 400, vehicleSha, stageSha, "99.0.0.0"), 4);
        Require(!HostReplays.TryPrepare(content, solverRefused, solverRefused, out HostReplayPlayback? noSolver, out string solverError) && noSolver is null
                && solverError == string.Format(RefusalSolverReference, solver), $"solveur : « {solverError} »");
        HostReplayPlayback unknown = Prepare(content, root, "inconnu", Header(VehicleId, StageId, 400, "", stageSha, solver), 4);
        Require(unknown.Verdict == HostReplayVerdict.Avertissement && unknown.VerdictMessage.Contains("non vérifiable"), "empreinte absente : avertissement");

        // Cas : refus et erreurs, qui laissent le menu en place.
        string rate = WriteReplay(root, "frequence", Header(VehicleId, StageId, 123, vehicleSha, stageSha, solver), 4);
        Require(!HostReplays.TryPrepare(content, rate, rate, out HostReplayPlayback? none, out string error) && none is null && error == RefusalRateReference,
            $"fréquence : « {error} »");
        Fails("véhicule absent", content, WriteReplay(root, "vehicule", Header("absent_x", StageId, 400, vehicleSha, stageSha, solver), 4),
            "Rejeu impossible : le véhicule « absent_x » du replay n'est pas installé dans le jeu.");
        Fails("circuit absent", content, WriteReplay(root, "absent", Header(VehicleId, "absent_y", 400, vehicleSha, stageSha, solver), 4),
            "Rejeu impossible : le circuit « absent_y » du replay n'est pas installé dans le jeu.");
        Fails("identifiant invalide", content, WriteReplay(root, "invalide", Header("..", StageId, 400, vehicleSha, stageSha, solver), 4),
            "Replay invalide : identifiant de véhicule ou de circuit illisible.");
        Fails("aucun fichier", content, "  ", "Aucun fichier de replay indiqué (--replay <fichier.rgreplay>).");
        string missing = Path.Combine(root, "manquant.rgreplay");
        Fails("fichier manquant", content, missing, $"Replay introuvable : {missing}.");
        string garbage = Path.Combine(root, "illisible.rgreplay");
        File.WriteAllBytes(garbage, [1, 2, 3, 4, 5]);
        Require(!HostReplays.TryPrepare(content, garbage, garbage, out _, out error) && error.StartsWith("Replay illisible « illisible.rgreplay » : ", StringComparison.Ordinal),
            $"fichier illisible : « {error} »");
        Console.WriteLine($"  Rejeu : exact, 2 avertissements (circuit, empreinte), 2 refus (fréquence, solveur), 5 erreurs ; exemple : {stage.VerdictMessage}");
    }

    /// <summary>Le verdict de l'hôte égale celui que calculait <c>ReplayLauncher</c> : <c>ReplayCompatibility</c> sur les empreintes des fichiers.</summary>
    /// <summary>Rejeu refusé au lancement du launcher : <see cref="EngineSession.ReplayPath"/> rend l'erreur de <see cref="HostReplays.TryPrepare"/>, sans processus ni requête.</summary>
    public static void LancementRefuse()
    {
        string clientRoot = FindClientRoot();
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-frontiere-lancement-"));
        Directory.CreateDirectory(root);
        string? previous = Environment.GetEnvironmentVariable(HostPaths.UserDataVariable);
        Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, root);
        try
        {
            string vehicleSha = ReplayHash.Sha256Hex(File.ReadAllBytes(Path.Combine(clientRoot, "vehicles", VehicleId, "vehicle.json")));
            string stageSha = ReplayHash.Sha256Hex(File.ReadAllBytes(Path.Combine(clientRoot, "stages", StageId, "stage.json")));
            string rate = WriteReplay(root, "lancement", Header(VehicleId, StageId, 123, vehicleSha, stageSha, ReplayHeader.CurrentSolverVersion), 4);
            string exe = Path.Combine(root, "moteur.exe");
            File.WriteAllText(exe, "");
            int started = 0;
            using HostUserData data = HostUserData.Open(new DirectoryHostContent(clientRoot, root), 0);
            using EngineSession session = new(data, new EngineLaunchSettings(HostEngine.Godot, exe, "--session {session}", clientRoot),
                (_, _) => { started++; return new NoProcess(); });
            session.ReplayPath = rate;
            Require(!session.Launch(), "rejeu refusé : Launch rend faux");
            Require(session.Error == RefusalRateReference, $"rejeu refusé : erreur publiée « {session.Error} »");
            Require(started == 0 && session.State == EngineSessionState.Ready, "rejeu refusé : aucun processus démarré, toujours prêt");
        }
        finally
        {
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, previous);
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class NoProcess : IEngineProcess
    {
        public bool HasExited => false;
        public void Dispose() { }
    }

    private static void Same(DirectoryHostContent content, HostReplayPlayback playback, string vehicleSha, string stageSha, int hz)
    {
        ReplayFile file = ReplayFile.Load(playback.FilePath);
        ReplayVerdict reference = ReplayCompatibility.Check(file.Header, ReplayEnvironment.Current(VehicleId, StageId, vehicleSha, stageSha, hz, SessionSignature(VehicleId)));
        Require((int)reference.Kind == (int)playback.Verdict && reference.Message == playback.VerdictMessage, "verdict égal à ReplayCompatibility");
        Require(content.Exists($"vehicles/{VehicleId}/vehicle.json"), "contenu : manifeste présent");
    }

    private static void Fails(string label, HostContent content, string path, string expected)
    {
        Require(!HostReplays.TryPrepare(content, path, path, out HostReplayPlayback? playback, out string error) && playback is null && error == expected,
            $"{label} : « {error} » au lieu de « {expected} »");
    }

    /// <summary>Révision du bloc <c>physicsModel</c> du manifeste de la Porsche, distincte de la révision du modèle.</summary>
    private const int PorscheBlockRevision = 1;

    /// <summary>Mode de calcul de la session de la voiture : la Porsche est en mode nouveau (plan 109, prompt 13).</summary>
    private static string SessionSignature(string vehicle) => PhysicsModelSignature.Build([new PhysicsModelCar(vehicle, PorscheBlockRevision)]);

    private static ReplayHeader Header(string vehicle, string stage, int hz, string vehicleSha, string stageSha, string solver) => new()
    {
        VehicleId = vehicle, StageId = stage, PhysicsHz = hz, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha, SolverVersion = solver,
        PhysicsModelSignature = SessionSignature(vehicle)
    };

    private static string WriteReplay(string root, string name, ReplayHeader header, int steps)
    {
        string path = Path.Combine(root, name + ".rgreplay");
        new ReplayFile(header, default, new DriverInputs[steps]).Save(path);
        return path;
    }

    private static HostReplayPlayback Prepare(HostContent content, string root, string name, ReplayHeader header, int steps)
    {
        string path = WriteReplay(root, name, header, steps);
        Require(HostReplays.TryPrepare(content, path, path, out HostReplayPlayback? playback, out string error) && playback is not null,
            $"{name} : replay refusé « {error} »");
        return playback!;
    }

    private static bool Same(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    private static string FindClientRoot()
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
