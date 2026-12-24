using System.Text;
using System.Text.Json;
using RacingGame.Harness;
using RacingGame.Harness.PhysicsView;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--physics-view [--vehicle id] [--only manœuvre[,manœuvre]] [--out dossier] [--vehicles dossier]</c> : joue les manœuvres de
/// <see cref="PhysicsViewManeuvers"/> avec le solveur du jeu et écrit, par véhicule, <c>vehicle.json</c> (fiche) et un JSON par manœuvre
/// dans <c>artifacts/physics-view/</c>. Données de la page <c>tools/physics_view/</c>, aucun verdict.
/// </summary>
internal static class PhysicsViewTool
{
    public const string Flag = "--physics-view";
    public const string Usage = "         RacingGame.DevTools --physics-view [--vehicle id] [--only manœuvre[,manœuvre]] [--out dossier] [--vehicles dossier]";

    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static int Run(string[] args)
    {
        string? vehicle = null, packages = null, output = null;
        List<string> only = [];
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Flag: break;
                case "--vehicle" when vehicle is null && i + 1 < args.Length: vehicle = args[++i]; break;
                case "--vehicles" when packages is null && i + 1 < args.Length: packages = args[++i]; break;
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
                string path = Path.Combine(output, item.Id, item.Maneuver.Id + ".json");
                using (FileStream file = File.Create(path + ".tmp")) clip.Write(file);
                File.Move(path + ".tmp", path, overwrite: true);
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
