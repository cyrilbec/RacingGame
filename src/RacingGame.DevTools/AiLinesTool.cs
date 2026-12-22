using System.Diagnostics;
using System.Globalization;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-lines</c> (plan 141, prompt 02) : cherche puis valide la ligne apprise de chaque couple circuit et véhicule, et l'écrit dans
/// <c>content/stages/&lt;circuit&gt;/ai/&lt;véhicule&gt;.line.json</c>. Mêmes entrées, même fichier, octet pour octet.
/// </summary>
internal static class AiLinesTool
{
    public const string Flag = "--ai-lines";
    public const string Usage = "         RacingGame.DevTools --ai-lines [--content <dossier content>] [--stage <id>] [--vehicle <id>] [--iterations N] [--parallel N]";
    internal const int DefaultIterations = 30, ValidationLaps = 5;

    public static int Run(string[] args)
    {
        string? content = Option(args, "--content") ?? FindContent();
        if (content is null || !Directory.Exists(Path.Combine(content, "vehicles")) || !Directory.Exists(Path.Combine(content, "stages")))
        { Console.Error.WriteLine($"Dossier content introuvable.\n{Usage}"); return 2; }
        string? onlyStage = Option(args, "--stage"), onlyVehicle = Option(args, "--vehicle");
        int iterations = int.TryParse(Option(args, "--iterations"), CultureInfo.InvariantCulture, out int n) && n >= 0 ? n : DefaultIterations;
        int parallel = int.TryParse(Option(args, "--parallel"), CultureInfo.InvariantCulture, out int p) && p >= 0 ? p : 0;
        string stagesDirectory = Path.Combine(content, "stages"), vehiclesDirectory = Path.Combine(content, "vehicles");

        string[] stages = Directory.GetDirectories(stagesDirectory).Select(Path.GetFileName).OfType<string>()
            .Where(id => File.Exists(Path.Combine(stagesDirectory, id, "stage.json")) && (onlyStage is null || id == onlyStage)).Order(StringComparer.Ordinal).ToArray();
        string[] vehicles = Directory.GetDirectories(vehiclesDirectory).Select(Path.GetFileName).OfType<string>()
            .Where(id => File.Exists(Path.Combine(vehiclesDirectory, id, "vehicle.json")) && (onlyVehicle is null || id == onlyVehicle)).Order(StringComparer.Ordinal).ToArray();
        if (stages.Length == 0 || vehicles.Length == 0) { Console.Error.WriteLine("Aucun couple circuit et véhicule à traiter."); return 2; }

        Stopwatch total = Stopwatch.StartNew();
        int written = 0;
        foreach (string stageId in stages)
        {
            StageSetup stage;
            try { stage = HarnessLoader.LoadStage(stagesDirectory, stageId); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { Console.WriteLine($"{stageId} - illisible : {ex.Message}"); continue; }
            if (!new DrivableCorridor(stage).IsLoop) { Console.WriteLine($"{stageId} - saute : spéciale ouverte"); continue; }
            foreach (string vehicleId in vehicles)
            {
                Stopwatch watch = Stopwatch.StartNew();
                try
                {
                    string vehicleJson = Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json"), stageJson = Path.Combine(stagesDirectory, stageId, "stage.json");
                    VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
                    VehicleSpecs specs = configuration.ToVehicleSpecs();
                    AiLineGenerator.Outcome outcome = AiLineGenerator.Generate(stage, stageId, vehicleId, in specs, OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, stageJson),
                        AiLineGenerator.ModelSignatureOf(vehicleId, configuration), iterations, parallel, ValidationLaps);
                    if (outcome.Line is { } line)
                    {
                        LearnedLineFile.Save(LearnedLineFile.PathFor(stagesDirectory, stageId, vehicleId), line);
                        written++;
                        Console.WriteLine(Format($"{stageId} {vehicleId} écrit {line.SearchLapSeconds:F3} {line.ValidationLapSeconds.Min():F3} {line.Pace:F3} {1 - line.Pace / line.SearchPace:P1} {line.Iterations} {watch.Elapsed.TotalSeconds:F0}"));
                    }
                    else Console.WriteLine(Format($"{stageId} {vehicleId} échec ({outcome.Reason}) - - - - {outcome.Search?.Iterations ?? 0} {watch.Elapsed.TotalSeconds:F0}"));
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
                { Console.WriteLine($"{stageId} {vehicleId} échec ({ex.Message})"); }
            }
        }
        Console.WriteLine(Format($"Total : {written} ligne(s) écrite(s) en {total.Elapsed.TotalSeconds:F0} s"));
        return 0;
    }

    private static string Format(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string? Option(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string? FindContent()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "content");
                if (Directory.Exists(Path.Combine(candidate, "vehicles")) && Directory.Exists(Path.Combine(candidate, "stages"))) return candidate;
            }
        return null;
    }
}
