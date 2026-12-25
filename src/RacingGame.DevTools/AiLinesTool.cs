using System.Collections.Concurrent;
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
/// <c>content/stages/&lt;circuit&gt;/ai/&lt;véhicule&gt;.line.json</c>. Mêmes entrées, même fichier, octet pour octet : les couples calculés de front n'y changent rien.
/// Une ligne à jour, ou un échec déjà constaté sur les mêmes entrées, n'est pas recalculé sans <c>--force</c>.
/// </summary>
internal static class AiLinesTool
{
    public const string Flag = "--ai-lines";
    public const string Usage = "         RacingGame.DevTools --ai-lines [--content <dossier content>] [--stage <id>] [--vehicle <id>] [--iterations N] [--parallel N] [--pairs N] [--force] [--couples <circuit>/<véhicule>,...] [--work <dossier>]";
    internal const int DefaultIterations = 30, ValidationLaps = 5;

    /// <param name="campaign">Avancement du recalcul complet dont cet outil est une étape ; nul : lancé seul.</param>
    public static int Run(string[] args, AiCampaign? campaign = null)
    {
        string? content = Option(args, "--content") ?? FindContent();
        if (content is null || !Directory.Exists(Path.Combine(content, "vehicles")) || !Directory.Exists(Path.Combine(content, "stages")))
        { Console.Error.WriteLine($"Dossier content introuvable.\n{Usage}"); return 2; }
        if (!AiRecomputeTool.TryCouples(args, content, out HashSet<(string Stage, string Vehicle)>? couples, out string? unknown)) { Console.Error.WriteLine($"{unknown}\n{Usage}"); return 2; }
        string? onlyStage = Option(args, "--stage"), onlyVehicle = Option(args, "--vehicle");
        int iterations = int.TryParse(Option(args, "--iterations"), CultureInfo.InvariantCulture, out int n) && n >= 0 ? n : DefaultIterations;
        int parallel = int.TryParse(Option(args, "--parallel"), CultureInfo.InvariantCulture, out int p) && p >= 0 ? p : 0;
        int pairs = int.TryParse(Option(args, "--pairs"), CultureInfo.InvariantCulture, out int c) && c > 0 ? c : Environment.ProcessorCount;
        bool force = args.Contains("--force");
        string failures = Path.Combine(Option(args, "--work") ?? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "ia-lignes"), "echecs");
        string stagesDirectory = Path.Combine(content, "stages"), vehiclesDirectory = Path.Combine(content, "vehicles");

        string[] stages = Directory.GetDirectories(stagesDirectory).Select(Path.GetFileName).OfType<string>()
            .Where(id => File.Exists(Path.Combine(stagesDirectory, id, "stage.json")) && (onlyStage is null || id == onlyStage)).Order(StringComparer.Ordinal).ToArray();
        string[] vehicles = Directory.GetDirectories(vehiclesDirectory).Select(Path.GetFileName).OfType<string>()
            .Where(id => File.Exists(Path.Combine(vehiclesDirectory, id, "vehicle.json")) && (onlyVehicle is null || id == onlyVehicle)).Order(StringComparer.Ordinal).ToArray();
        if (stages.Length == 0 || vehicles.Length == 0) { Console.Error.WriteLine("Aucun couple circuit et véhicule à traiter."); return 2; }

        Stopwatch total = Stopwatch.StartNew();
        // Chargés depuis ce seul fil, un circuit par couple : rien n'est partagé entre les calculs.
        List<Job> jobs = [];
        int upToDate = 0, knownFailures = 0;
        foreach (string stageId in stages)
        {
            if (couples is not null && !couples.Any(p => p.Stage == stageId)) continue;
            StageSetup probe;
            try { probe = HarnessLoader.LoadStage(stagesDirectory, stageId); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { Console.WriteLine($"{stageId} - illisible : {ex.Message}"); continue; }
            if (!new DrivableCorridor(probe).IsLoop) { Console.WriteLine($"{stageId} - saute : spéciale ouverte"); continue; }
            foreach (string vehicleId in vehicles)
            {
                if (couples is not null && !couples.Contains((stageId, vehicleId))) continue;
                try
                {
                    string vehicleJson = Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json"), stageJson = Path.Combine(stagesDirectory, stageId, "stage.json");
                    VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
                    VehicleSpecs specs = configuration.ToVehicleSpecs();
                    Job job = new(HarnessLoader.LoadStage(stagesDirectory, stageId), stageId, vehicleId, specs,
                        OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, stageJson), AiLineGenerator.ModelSignatureOf(vehicleId, configuration),
                        LearnedLineFile.PathFor(stagesDirectory, stageId, vehicleId), Path.Combine(failures, $"{stageId}.{vehicleId}.txt"));
                    if (!force && IsUpToDate(job)) upToDate++;
                    else if (!force && File.Exists(job.Failure) && File.ReadLines(job.Failure).FirstOrDefault() == Key(job, iterations))
                    { knownFailures++; campaign?.Set((stageId, vehicleId), lines: "failed"); Console.WriteLine($"{stageId} {vehicleId} sauté : échec déjà constaté ({File.ReadLines(job.Failure).Skip(1).FirstOrDefault()})"); }
                    else { jobs.Add(job); campaign?.Set((stageId, vehicleId), lines: "waiting"); }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
                { Console.WriteLine($"{stageId} {vehicleId} échec ({ex.Message})"); }
            }
        }

        object gate = new();
        int written = 0;
        Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = pairs }, job =>
        {
            // Arrêt demandé : les couples en cours finissent, les suivants ne partent pas.
            if (campaign is { Stop.IsCancellationRequested: true }) return;
            campaign?.Set((job.StageId, job.VehicleId), lines: "running");
            bool learned = false;
            Stopwatch watch = Stopwatch.StartNew();
            string report;
            try
            {
                VehicleSpecs specs = job.Specs;
                AiLineGenerator.Outcome outcome = AiLineGenerator.Generate(job.Stage, job.StageId, job.VehicleId, in specs, job.SourceHash, job.Signature, iterations, parallel, ValidationLaps);
                if (outcome.Line is { } line)
                {
                    LearnedLineFile.Save(job.Path, KeepLimit(job, line, stagesDirectory, vehiclesDirectory));
                    learned = true;
                    File.Delete(job.Failure);
                    Interlocked.Increment(ref written);
                    report = Format($"{job.StageId} {job.VehicleId} écrit {line.SearchLapSeconds:F3} {line.ValidationLapSeconds.Min():F3} {line.Pace:F3} {1 - line.Pace / line.SearchPace:P1} {line.Iterations} {watch.Elapsed.TotalSeconds:F0}");
                }
                else
                {
                    Directory.CreateDirectory(failures);
                    File.WriteAllLines(job.Failure, [Key(job, iterations), outcome.Reason ?? ""]);
                    report = Format($"{job.StageId} {job.VehicleId} échec ({outcome.Reason}) - - - - {outcome.Search?.Iterations ?? 0} {watch.Elapsed.TotalSeconds:F0}");
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
            { report = $"{job.StageId} {job.VehicleId} échec ({ex.Message})"; }
            campaign?.Set((job.StageId, job.VehicleId), lines: learned ? "done" : "failed");
            lock (gate) Console.WriteLine(report);
        });
        Console.WriteLine(Format($"Total : {written} ligne(s) écrite(s), {upToDate} à jour et {knownFailures} échec(s) connu(s) sauté(s) (--force pour recalculer, à faire si le code de l'IA a changé), en {total.Elapsed.TotalSeconds:F0} s"));
        return 0;
    }

    private sealed record Job(StageSetup Stage, string StageId, string VehicleId, VehicleSpecs Specs, string SourceHash, string Signature, string Path, string Failure);

    /// <summary>La ligne à écrire, avec le bloc « pilote à la limite » du fichier remplacé s'il vaut encore : il ne dépend pas de la ligne apprise et coûte des heures.</summary>
    private static LearnedLine KeepLimit(Job job, LearnedLine line, string stagesDirectory, string vehiclesDirectory)
    {
        if (!File.Exists(job.Path) || AiLimitTool.StateOf(stagesDirectory, vehiclesDirectory, job.Stage, job.StageId, job.VehicleId).State is not ("current" or "fallback")) return line;
        LearnedLine before = LearnedLineFile.Load(job.Path);
        return line with { SchemaVersion = LearnedLine.CurrentSchemaVersion, Limit = before.Limit, LimitVerdict = before.LimitVerdict };
    }

    /// <summary>
    /// État de la ligne apprise d'un couple, sans calcul : <c>current</c>, <c>stale</c> ou <c>missing</c>. Une ligne de repli suffit sous un bloc « pilote à la limite » à jour et validé
    /// sous la pluie (<paramref name="limit"/> : son état) : c'est lui qui conduit, et la recherche a déjà échoué.
    /// </summary>
    internal static string StateOf(string stagesDirectory, string vehiclesDirectory, StageSetup stage, string stageId, string vehicleId, string limit)
    {
        string vehicleJson = Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json"), path = LearnedLineFile.PathFor(stagesDirectory, stageId, vehicleId);
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        Job job = new(stage, stageId, vehicleId, configuration.ToVehicleSpecs(), OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, Path.Combine(stagesDirectory, stageId, "stage.json")),
            AiLineGenerator.ModelSignatureOf(vehicleId, configuration), path, "");
        if (!File.Exists(path)) return "missing";
        return IsUpToDate(job) || limit == "current" && LearnedLineFile.Load(path) is { Learned: false, Limit.WetValidated: true } ? "current" : "stale";
    }

    /// <summary>Une ligne apprise, faite avec ces entrées. Une ligne de repli (<c>Learned</c> faux) reste à chercher.</summary>
    private static bool IsUpToDate(Job job)
    {
        if (!File.Exists(job.Path)) return false;
        try
        {
            LearnedLine line = LearnedLineFile.Load(job.Path);
            VehicleSpecs specs = job.Specs;
            return line.Learned && LearnedLineFile.Check(line, job.Stage, in specs, job.SourceHash, job.Signature) == LineStatus.Usable;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException) { return false; }
    }

    /// <summary>Ce qui peut changer le verdict d'un échec sans changer le code.</summary>
    private static string Key(Job job, int iterations) =>
        Format($"{job.SourceHash} {job.Signature} {iterations} {ValidationLaps} {AiLineGenerator.MaxValidationAttempts}");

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
