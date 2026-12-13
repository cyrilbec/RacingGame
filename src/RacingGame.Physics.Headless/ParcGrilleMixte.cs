using System.Numerics;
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
/// Les quatre voitures livrées (bloc <c>physicsModel</c>) : signatures des fichiers de trajectoire optimale et grille du banc du peloton.
/// </summary>
internal static class ParcGrilleMixte
{
    private static readonly string[] Cars = ["indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup", "2024_porsche_992_gt3_r"];

    internal static void Register(Action<string, Action> run, string packagesDirectory, Func<StageSetup> sebring)
    {
        run("parc : grille mixte trajectoires optimales : signature par voiture, fichier d'un autre mode ignoré avec AVERT, aucun fichier livré périmé",
            () => Trajectoires(packagesDirectory));
    }

    private static string Manifest(string packagesDirectory, string id) => Path.Combine(packagesDirectory, id, "vehicle.json");

    private static VehicleConfiguration Configuration(string path) => VehicleConfigLoader.LoadPackage(path).Physics;

    private static (VehicleConfiguration Configuration, VehicleSpecs Specs) Load(string packagesDirectory, string id, string? compound = null)
    {
        VehicleConfiguration configuration = Configuration(Manifest(packagesDirectory, id));
        return (configuration, configuration.ToVehicleSpecs(tireCompound: compound));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("parc : grille mixte : " + message);
    }

    private static string Short(string id) => id switch
    {
        "indycar_2026_road" => "IndyCar",
        "mercedes_amg_gt3" => "AMG",
        "porsche_992_gt3_cup" => "Cup",
        _ => "GT3 R"
    };

    // ---- trajectoires optimales ------------------------------------------------------------------------------------------

    private static void Trajectoires(string packagesDirectory)
    {
        string stagesDirectory = Path.Combine(Path.GetDirectoryName(packagesDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))!, "stages");
        string[] shipped = Directory.Exists(stagesDirectory) ? Directory.GetFiles(stagesDirectory, "*.optimal.json", SearchOption.AllDirectories) : [];
        Console.WriteLine($"  trajectoires optimales livrées : {shipped.Length} fichier(s) ; aucun générateur d'écriture dans le dépôt (--ai-optimal-refine absent), donc rien à régénérer");
        foreach (string path in shipped)
        {
            OptimalTrajectory file = OptimalTrajectoryFile.Load(path);
            string manifest = Manifest(packagesDirectory, file.VehicleId);
            string current = PhysicsModelSignature.Build([new PhysicsModelCar(file.VehicleId, PhysicsModelConfiguration.RevisionOf(Configuration(manifest)))]);
            Require(OptimalTrajectoryFile.IsUsable(file, current, out string? warning), $"{path} : fichier ignoré à la lecture ({warning})");
        }
        string folder = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-grille-"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string id in Cars)
            {
                string modern = PhysicsModelSignature.Build([new(id, PhysicsModelRevision.Current)]);
                OptimalTrajectory Trajectory(string? signature) => new()
                {
                    StageId = "sebring", VehicleId = id, SourceHash = "0", LineOffsetsMeters = [0f], TargetSpeedMps = [10f],
                    SteerFeedforwardRad = [0f], LongitudinalFeedforward = [0f], ReferenceCurvature = [0f],
                    Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 50f), LocalOptimality = new OptimalLocalOptimality(1, 1f, 1f, 1f, 1f, 0d),
                    ModelSignature = signature
                };
                string oldPath = Path.Combine(folder, id + ".old.json"), newPath = Path.Combine(folder, id + ".new.json");
                OptimalTrajectoryFile.Save(oldPath, Trajectory("legacy"));
                OptimalTrajectoryFile.Save(newPath, Trajectory(modern));
                OptimalTrajectory legacyFile = OptimalTrajectoryFile.Load(oldPath), modernFile = OptimalTrajectoryFile.Load(newPath);
                Require(!OptimalTrajectoryFile.IsUsable(legacyFile, modern, out string? warning) && warning is not null && warning.Contains("--ai-optimal-refine", StringComparison.Ordinal) &&
                        warning.Contains("legacy", StringComparison.Ordinal) && warning.Contains(modern, StringComparison.Ordinal),
                    $"{Short(id)} : un tour conduit en mode d'origine doit être ignoré par la voiture livrée avec un AVERT nommant les deux modes ({warning})");
                Require(OptimalTrajectoryFile.IsUsable(modernFile, modern, out _) && !OptimalTrajectoryFile.IsUsable(modernFile, PhysicsModelSignature.Legacy, out _),
                    $"{Short(id)} : le tour régénéré en mode livré doit servir la voiture livrée seulement");
                Require(OptimalTrajectoryFile.IsUsable(legacyFile, PhysicsModelSignature.Legacy, out _),
                    $"{Short(id)} : après retour arrière, le tour d'origine doit servir de nouveau la voiture");
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    // ---- circuit mouillé -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Session de 31 adversaires IA des quatre voitures sur Sebring sous pluie, gomme active, joueur GT3 R livré : voitures livrées. Partagée avec le banc temps réel du peloton.
    /// </summary>
    internal static ComposedSession ComposePack(string packagesDirectory, StageSetup dry, int hz, int workers, bool wet)
    {
        StageSetup stage = wet ? dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null) : dry;
        (VehicleConfiguration configuration, VehicleSpecs specs) = Load(packagesDirectory, Cars[3]);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver(string id, in VehicleSpecs of) => new AiDriver(in of, line, AiDriverScenarios.CapabilityOf(id, in of), .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        float length = stage.Course.Road.Length;
        List<VehicleSpawn> spawns = [.. GridSpawns.Behind(stage, player, ParallelismeScenarios.GridOpponents)];
        spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 5f, 0f));
        spawns.Add(ParallelismeScenarios.OnRoad(stage, player, length - 5f, 0f));
        for (int k = 1; k <= 8; k++) spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 150f * k, k % 2 == 0 ? 2f : -2f));
        Require(spawns.Count == ParallelismeScenarios.OpponentTotal, $"{spawns.Count} poses au lieu de {ParallelismeScenarios.OpponentTotal}");
        string[] ids = new string[spawns.Count];
        VehicleSpecs[] opponentSpecs = new VehicleSpecs[spawns.Count];
        OpponentRequest[] opponents = new OpponentRequest[spawns.Count];
        for (int i = 0; i < spawns.Count; i++)
        {
            ids[i] = Cars[i % Cars.Length];
            (VehicleConfiguration opponentConfiguration, opponentSpecs[i]) = Load(packagesDirectory, ids[i]);
            opponents[i] = new OpponentRequest(opponentConfiguration, opponentSpecs[i], spawns[i], null);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: NewDriver(Cars[3], in specs), RubberLevel: 1f, Opponents: opponents,
            OpponentDriverFactory: index => NewDriver(ids[index], in opponentSpecs[index])));
        composed.Session.ConfigureOpponentWorkers(workers);
        composed.Session.Reset(composed.Spawn);
        return composed;
    }

}
