using System.Globalization;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-recompute</c> : met à jour les IA du jeu, sans fenêtre, en enchaînant les trois outils qui les calculent : lignes apprises (<see cref="AiLinesTool"/>), enveloppes des voitures
/// (<see cref="AiEnvelopesTool"/>), pilote à la limite (<see cref="AiLimitTool"/>). Ce qui est à jour est sauté, sauf <c>--force</c> ; relancer la commande reprend où elle s'est
/// arrêtée. <c>--status</c> relève seulement ce qui est à refaire. L'avancement est dans <c>artifacts/ia-limite/campagne.json</c> (<see cref="AiCampaign"/>), montré par <c>tools/ai_learning</c>.
/// </summary>
internal static class AiRecomputeTool
{
    public const string Flag = "--ai-recompute";
    public const string Usage = "         RacingGame.DevTools --ai-recompute [--status] [--content <dossier content>] [--couples <circuit>/<véhicule>,...] [--force] [--threads N] [--work <dossier>]";

    public static int Run(string[] args)
    {
        string? content = Option(args, "--content") ?? FindContent();
        if (content is null) { Console.Error.WriteLine($"Dossier content introuvable.\n{Usage}"); return 2; }
        content = Path.GetFullPath(content);
        string stages = Path.Combine(content, "stages"), vehicles = Path.Combine(content, "vehicles");
        if (!TryCouples(args, content, out HashSet<(string Stage, string Vehicle)>? wanted, out string? unknown)) { Console.Error.WriteLine($"{unknown}\n{Usage}"); return 2; }
        int threads = int.TryParse(Option(args, "--threads"), CultureInfo.InvariantCulture, out int n) && n > 0 ? n : Math.Max(1, Environment.ProcessorCount - 1);
        string work = Path.GetFullPath(Option(args, "--work") ?? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "ia-limite"));
        bool force = args.Contains("--force");

        using AiCampaign? campaign = AiCampaign.Open(work, threads);
        if (campaign is null) { Console.Error.WriteLine($"Un autre calcul travaille déjà dans {work}."); return 3; }
        List<(string Stage, string Vehicle)> loops = Survey(stages, vehicles, wanted, threads, campaign, out HashSet<(string, string)> lines, out HashSet<(string, string)> limits);
        if (args.Contains("--status")) return 0;
        List<(string Stage, string Vehicle)> todo = [.. loops.Where(p => force || lines.Contains(p) || limits.Contains(p))];
        foreach ((string Stage, string Vehicle) pair in todo) campaign.Set(pair, limit: "waiting", asked: true);
        if (todo.Count == 0) { Console.WriteLine("Tout est à jour (--force pour recalculer)."); return 0; }

        int code = 0;
        string[] Common(IEnumerable<(string Stage, string Vehicle)> pairs) =>
            ["--content", content, "--couples", string.Join(',', pairs.Select(p => $"{p.Stage}/{p.Vehicle}")), "--threads", $"{threads}", .. force ? new[] { "--force" } : []];
        List<(string Stage, string Vehicle)> toSearch = [.. todo.Where(p => force || lines.Contains(p))];
        if (toSearch.Count > 0)
        {
            Console.WriteLine($"Étape 1 sur 3 : {toSearch.Count} ligne(s) apprise(s)");
            campaign.Phase("lines");
            int pairs = Math.Min(threads, toSearch.Count);
            code |= AiLinesTool.Run([AiLinesTool.Flag, .. Common(toSearch), "--pairs", $"{pairs}", "--parallel", $"{Math.Max(1, threads / pairs)}"], campaign);
        }
        string[] cars = [.. todo.Select(p => p.Vehicle).Distinct().Where(id => force || !EnvelopesAreCurrent(vehicles, id))];
        if (cars.Length > 0 && !campaign.Stop.IsCancellationRequested)
        {
            Console.WriteLine($"Étape 2 sur 3 : enveloppe de {cars.Length} voiture(s)");
            campaign.Phase("envelopes");
            foreach (string car in cars)
                if (!campaign.Stop.IsCancellationRequested) code |= AiEnvelopesTool.Run([AiEnvelopesTool.Flag, "--content", content, "--vehicle", car, "--threads", $"{threads}"]);
        }
        if (campaign.Stop.IsCancellationRequested) { Console.WriteLine("Interrompu : relancer la commande reprend où elle s'est arrêtée."); return 0; }
        Console.WriteLine($"Étape 3 sur 3 : pilote à la limite, {todo.Count} couple(s)");
        campaign.Phase("limit");
        return code | AiLimitTool.Run([AiLimitTool.Flag, .. Common(todo), "--work", work], campaign);
    }

    /// <summary>État de chaque couple demandé, sans rien simuler ; rend les couples calculables (circuit bouclé), ceux dont la ligne est à chercher et ceux dont le pilote à la limite est à refaire.</summary>
    private static List<(string Stage, string Vehicle)> Survey(string stagesDirectory, string vehiclesDirectory, HashSet<(string Stage, string Vehicle)>? wanted, int threads, AiCampaign campaign, out HashSet<(string, string)> lines, out HashSet<(string, string)> limits)
    {
        string[] vehicles = Ids(vehiclesDirectory, "vehicle.json");
        List<(string, string)> loops = [], missingLines = [], staleLimits = [];
        object gate = new();
        // Un circuit chargé une seule fois et jamais modifié, partagé par ses voitures.
        Parallel.ForEach(Ids(stagesDirectory, "stage.json"), new ParallelOptions { MaxDegreeOfParallelism = threads }, stageId =>
        {
            (string, string)[] pairs = [.. vehicles.Select(v => (stageId, v)).Where(p => wanted is null || wanted.Contains(p))];
            if (pairs.Length == 0) return;
            StageSetup stage;
            DrivableCorridor corridor;
            try { stage = HarnessLoader.LoadStage(stagesDirectory, stageId); corridor = new DrivableCorridor(stage); }
            catch (Exception ex) when (IsUnreadable(ex))
            {
                Console.WriteLine($"{stageId} - illisible : {ex.Message}");
                foreach (var pair in pairs) campaign.Set(pair, limit: "impossible", detail: ex.Message);
                return;
            }
            foreach ((string Stage, string Vehicle) pair in pairs)
            {
                if (!corridor.IsLoop) { campaign.Set(pair, limit: "impossible", detail: "spéciale ouverte"); continue; }
                string line, limit;
                string? detail;
                double? lap;
                try
                {
                    (limit, lap, detail) = AiLimitTool.StateOf(stagesDirectory, vehiclesDirectory, stage, pair.Stage, pair.Vehicle);
                    line = AiLinesTool.StateOf(stagesDirectory, vehiclesDirectory, stage, pair.Stage, pair.Vehicle, limit);
                }
                catch (Exception ex) when (IsUnreadable(ex)) { (line, limit, lap, detail) = ("stale", "stale", null, ex.Message); }
                campaign.Set(pair, line, limit, detail, lap, corridor.LengthMeters / 1000d);
                lock (gate)
                {
                    loops.Add(pair);
                    if (line != "current") missingLines.Add(pair);
                    if (limit is not ("current" or "fallback")) staleLimits.Add(pair);
                    Console.WriteLine($"{pair.Stage} {pair.Vehicle} : ligne {Word(line)}, limite {Word(limit)}{(detail is null ? "" : $" ({detail})")}");
                }
            }
        });
        (lines, limits) = ([.. missingLines], [.. staleLimits]);
        return [.. loops.Order()];
    }

    private static string Word(string state) => state switch { "current" => "à jour", "fallback" => "à jour, sans ligne valide", "missing" => "jamais calculée", _ => "à refaire" };

    internal static bool IsUnreadable(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException;

    /// <summary>Toutes les gommes de la voiture ont-elles une enveloppe de contenu utilisable.</summary>
    internal static bool EnvelopesAreCurrent(string vehiclesDirectory, string vehicleId)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json")).Physics;
        return configuration.TireCompoundOptions.All(o => EnvelopeOf(vehiclesDirectory, vehicleId, configuration, configuration.ToVehicleSpecs(null, null, o.Name)) is not null);
    }

    /// <summary>Enveloppe de contenu de la voiture, ou nul si elle manque ou ne vaut plus ; rien n'est mesuré.</summary>
    internal static LimitEnvelopeRecord? EnvelopeOf(string vehiclesDirectory, string vehicleId, VehicleConfiguration configuration, in VehicleSpecs specs)
    {
        string compound = specs.TireCompoundName ?? "slick", path = LimitEnvelopeFile.PathFor(vehiclesDirectory, vehicleId, compound);
        if (!File.Exists(path)) return null;
        try
        {
            LimitEnvelopeRecord record = LimitEnvelopeFile.Load(path);
            string signature = PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, PhysicsModelConfiguration.RevisionOf(configuration))]);
            return record.IsUsableFor(LimitFingerprint.Physics(Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json")), signature, compound, specs.MassKg) ? record : null;
        }
        catch (Exception ex) when (IsUnreadable(ex)) { return null; }
    }

    internal static string[] Ids(string directory, string manifest) => [.. Directory.GetDirectories(directory).Select(d => Path.GetFileName(d)!).Where(id => File.Exists(Path.Combine(directory, id, manifest))).Order(StringComparer.Ordinal)];

    /// <summary>Lit <c>--couples circuit/véhicule,…</c> ; faux si un couple n'existe pas dans le contenu. Nul : tous.</summary>
    internal static bool TryCouples(string[] args, string content, out HashSet<(string Stage, string Vehicle)>? couples, out string? error)
    {
        (couples, error) = (null, null);
        if (!args.Contains("--couples")) return true;
        couples = [];
        foreach (string couple in (Option(args, "--couples") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = couple.Split('/');
            if (parts.Length != 2 || !File.Exists(Path.Combine(content, "stages", parts[0], "stage.json")) || !File.Exists(Path.Combine(content, "vehicles", parts[1], "vehicle.json"))) { error = $"Couple inconnu : {couple}"; return false; }
            couples.Add((parts[0], parts[1]));
        }
        if (couples.Count == 0) error = "--couples attend <circuit>/<véhicule>.";
        return error is null;
    }

    private static string? Option(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string? FindContent()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "content", "vehicles")) && Directory.Exists(Path.Combine(dir.FullName, "content", "stages"))) return Path.Combine(dir.FullName, "content");
        return null;
    }
}
