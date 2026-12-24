using System.Text;
using System.Text.Json;
using RacingGame.Harness;
using RacingGame.Harness.PhysicsView;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--physics-view [--vehicle id] [--only manœuvre[,manœuvre]] [--out dossier] [--vehicles dossier]</c> : joue les manœuvres de
/// <see cref="PhysicsViewManeuvers"/> avec le solveur du jeu et écrit, par véhicule, <c>vehicle.json</c> (fiche) et un JSON par manœuvre
/// dans <c>artifacts/physics-view/</c>. Avec <c>--lap circuit[,circuit]</c> : à la place des manœuvres, un tour lancé de l'IA du jeu
/// (<c>tour-&lt;circuit&gt;.json</c>) et le circuit vu par le solveur (<c>stages/&lt;circuit&gt;.json</c>). Données de la page <c>tools/physics_view/</c>, aucun verdict.
/// </summary>
internal static class PhysicsViewTool
{
    public const string Flag = "--physics-view";
    public const string Usage = "         RacingGame.DevTools --physics-view [--vehicle id] [--only manœuvre[,manœuvre] | --lap circuit[,circuit]] [--out dossier] [--vehicles dossier] [--stages dossier]";

    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static int Run(string[] args)
    {
        string? vehicle = null, packages = null, stages = null, output = null;
        List<string> only = [], laps = [];
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Flag: break;
                case "--vehicle" when vehicle is null && i + 1 < args.Length: vehicle = args[++i]; break;
                case "--vehicles" when packages is null && i + 1 < args.Length: packages = args[++i]; break;
                case "--stages" when stages is null && i + 1 < args.Length: stages = args[++i]; break;
                case "--lap" when i + 1 < args.Length: laps.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
                case "--out" when output is null && i + 1 < args.Length: output = args[++i]; break;
                case "--only" when i + 1 < args.Length: only.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
                default:
                    Console.Error.WriteLine($"Argument inattendu « {args[i]} ».\n{Usage}");
                    return 2;
            }
        }
        packages ??= DevToolsOptions.DefaultPackagesDirectory();
        output = Path.GetFullPath(output ?? Path.Combine("artifacts", "physics-view"));
        string[] ids = VehiclePackages.PackageFolders(packages).Select(folder => Path.GetFileName(folder)).Where(id => vehicle is null || id == vehicle).ToArray();
        if (ids.Length == 0)
        {
            Console.Error.WriteLine($"Véhicule introuvable sous « {packages} » : {vehicle ?? "aucun package"}.");
            return 2;
        }
        if (laps.Count > 0)
        {
            if (only.Count == 0) return RunLaps(ids, laps, Path.GetFullPath(packages), stages ?? Path.Combine(Path.GetFullPath(packages), "..", "stages"), output);
            Console.Error.WriteLine($"--only et --lap ne vont pas ensemble.\n{Usage}");
            return 2;
        }
        PhysicsViewManeuver[] maneuvers;
        try { maneuvers = only.Count == 0 ? [.. PhysicsViewManeuvers.All] : [.. only.Select(PhysicsViewManeuvers.Find)]; }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        List<(string Id, VehicleSpecs Specs, PhysicsViewManeuver Maneuver)> work = [];
        foreach (string id in ids)
        {
            string manifest = HarnessLoader.VehicleManifest(packages, id);
            VehicleSpecs specs = HarnessLoader.LoadSpecs(manifest);
            Directory.CreateDirectory(Path.Combine(output, id));
            File.WriteAllText(Path.Combine(output, id, "vehicle.json"), JsonSerializer.Serialize(Sheet(VehicleConfigLoader.LoadPackage(manifest), in specs), Json), new UTF8Encoding(false));
            work.AddRange(maneuvers.Select(maneuver => (id, specs, maneuver)));
        }
        int failures = 0;
        // La moitié des processeurs : la machine reste utilisable pendant l'enregistrement.
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, item =>
        {
            try
            {
                PhysicsViewClip clip = PhysicsViewRecorder.Record(item.Id, item.Specs, item.Maneuver);
                Save(Path.Combine(output, item.Id, item.Maneuver.Id + ".json"), clip.Write);
            }
            catch (InvalidOperationException ex)
            {
                Interlocked.Increment(ref failures);
                Console.Error.WriteLine($"ECHEC {item.Id}, {item.Maneuver.Id} : {ex.Message}");
            }
        });
        Console.WriteLine($"Visualisation : {work.Count - failures} manœuvres sur {work.Count} dans {output}");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Un tour de l'IA par véhicule et par circuit, l'un après l'autre.</summary>
    private static int RunLaps(string[] ids, List<string> laps, string packages, string stages, string output)
    {
        string content = Path.GetFullPath(Path.Combine(stages, ".."));
        // Une ligne ou une enveloppe recalculée va avec les autres sorties de l'outil, pas dans le cache du jeu.
        AiLineSource lines = new(relative => Path.Combine(content, relative.Replace('/', Path.DirectorySeparatorChar)) is var path && File.Exists(path) ? path : null,
            Path.Combine(output, "ai-lines"), message => Console.Error.WriteLine($"AVERT {message}"));
        int failures = 0;
        foreach (string stageId in laps)
        {
            string manifest = Path.Combine(stages, stageId, "stage.json");
            if (!File.Exists(manifest))
            {
                Console.Error.WriteLine($"Circuit introuvable : {manifest}.");
                return 2;
            }
            StageSetup stage = HarnessLoader.LoadStage(stages, stageId);
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifest), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            string name = document.RootElement.GetProperty("displayName").GetString() ?? stageId;
            Directory.CreateDirectory(Path.Combine(output, "stages"));
            Save(Path.Combine(output, "stages", stageId + ".json"), file => PhysicsViewStage.Write(stage, stageId, name, file));
            foreach (string id in ids)
            {
                try
                {
                    PhysicsViewClip clip = PhysicsViewLap.Record(id, HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(packages, id)), stageId, stage, lines);
                    Directory.CreateDirectory(Path.Combine(output, id));
                    Save(Path.Combine(output, id, PhysicsViewLap.Prefix + stageId + ".json"), clip.Write);
                    Console.WriteLine($"Tour de l'IA : {id}, {stageId}, {clip.Lap!.Value.Seconds:F3} s, {clip.Steps.Count(step => step.Mark is not null)} virages, pilote {(clip.Lap.Value.Careful ? "prudent" : "à la limite")}");
                }
                catch (InvalidOperationException ex)
                {
                    failures++;
                    Console.Error.WriteLine($"ECHEC {id}, {stageId} : {ex.Message}");
                }
            }
        }
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Écrit à côté puis remplace : la page ne lit jamais un fichier incomplet.</summary>
    private static void Save(string path, Action<Stream> write)
    {
        using (FileStream file = File.Create(path + ".tmp")) write(file);
        File.Move(path + ".tmp", path, overwrite: true);
    }

    /// <summary>Fiche du véhicule lue par la page : cotes, moteur, boîte et liste des manœuvres.</summary>
    private static object Sheet(VehiclePackageDefinition package, in VehicleSpecs specs)
    {
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        return new
        {
            version = PhysicsViewClip.Version,
            id = package.Id,
            name = package.DisplayName,
            massKg = specs.MassKg,
            wheelbase = specs.WheelbaseMeters,
            frontWeight = specs.FrontWeightDistribution,
            centerOfMassHeight = specs.CenterOfMassHeightMeters,
            wheelRadius = new[] { specs.WheelRadius(true), specs.WheelRadius(false) },
            tireWidth = specs.TireWidthMeters ?? specs.WheelRadiusMeters * .64f,
            suspensionTravel = new[] { specs.GetSuspension(true).TravelMeters, specs.GetSuspension(false).TravelMeters },
            fuelCapacityKg = specs.FuelCapacityKg,
            masses = (package.Physics.MassComponents ?? []).Select(item => new { name = item.Name, massKg = item.MassKg, position = item.PositionMeters }),
            idleRpm = specs.EngineIdleRpm,
            redlineRpm = specs.EngineRedlineRpm,
            gears = specs.ForwardGearRatios?.Length ?? 0,
            turbo = specs.Turbo.MaximumBoostAbsoluteBar > 1f,
            drivetrain = specs.Drivetrain.ToString(),
            hasAbs = specs.Abs is not null,
            hasTractionControl = specs.TractionControl is not null,
            hasAntiRollBar = new[] { specs.GetSuspension(true).AntiRollRateNPerMeter > 0f, specs.GetSuspension(false).AntiRollRateNPerMeter > 0f },
            tireWindow = new[] { front.OptimalMinC, front.OptimalMaxC, rear.OptimalMinC, rear.OptimalMaxC },
            torqueCurve = (specs.EngineTorqueCurveNm ?? []).Select(point => new[] { point.EngineRpm, point.TorqueNm }),
            maneuvers = PhysicsViewManeuvers.All.Select(item => new { id = item.Id, title = item.Title, summary = item.Summary, seconds = item.Seconds }),
        };
    }
}
