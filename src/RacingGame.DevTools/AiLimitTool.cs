using System.Diagnostics;
using System.Globalization;
using System.Text;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-limit</c> (plan 143, prompt 04) : génère le bloc « pilote à la limite » de chaque couple circuit et véhicule dans
/// <c>content/stages/&lt;circuit&gt;/ai/&lt;véhicule&gt;.line.json</c>, par <see cref="AiLimitGenerator"/>. L'état de chaque couple est dans
/// <c>artifacts/ia-limite/&lt;circuit&gt;-&lt;véhicule&gt;/state.json</c> : relancer la commande reprend où elle s'est arrêtée. <c>--import</c> part de réglages
/// <c>.tune</c> déjà affinés ; <c>--report</c> relit les fichiers livrés et écrit le tableau.
/// </summary>
internal static class AiLimitTool
{
    public const string Flag = "--ai-limit";
    public const string Usage = "         RacingGame.DevTools --ai-limit [--content <dossier content>] [--stage <id>] [--vehicle <id>] [--couples <circuit>/<véhicule>,...] [--force] [--seed N] [--threads N] [--pairs N] [--from-scratch] [--work <dossier>] [--import <dossier .tune>] [--observe [--generations N]] | --report <fichier.md> | --courses <dossier> --work <dossier>";

    /// <summary>Poles de référence, en secondes (contrat-generation.md, § 4).</summary>
    private static readonly Dictionary<(string Stage, string Vehicle), double> Poles = new()
    {
        [("sebring", "porsche_992_gt3_cup")] = 121.667,
        [("long_beach", "indycar_2026_road")] = 66.192,
    };

    /// <summary>Réglages des relais de <c>docs/mesures/ia-rythme-reel.md</c>, § 8.5 : parts, couloir et cible de glissement par couple, et le suffixe du fichier de réglages.</summary>
    private static readonly Dictionary<(string Stage, string Vehicle), (LimitUse Use, LimitCorridor Search, float Slip, float Hybrid, string Suffix)> ImportTable = new()
    {
        [("sebring", "porsche_992_gt3_cup")] = (new(.97f, .65f, 1f, .70f), new(.1f, .4f, .08f, .10f, true), .08f, 0f, ""),
        [("long_beach", "indycar_2026_road")] = (new(.92f, .72f, 1f, .72f), new(.1f, .3f, .08f, .05f, true), .06f, 245f, "-course"),
        [("road_atlanta", "2024_porsche_992_gt3_r")] = (new(.95f, .70f, 1f, .60f), new(.1f, .3f, .08f, .07f, true), .08f, 0f, ""),
        [("road_atlanta", "mercedes_amg_gt3")] = (new(.92f, .70f, 1f, .60f), new(.1f, .3f, .08f, .07f, true), .08f, 0f, ""),
    };

    /// <param name="given">Avancement du recalcul complet dont cet outil est une étape ; nul : lancé seul, il ouvre le sien.</param>
    public static int Run(string[] args, AiCampaign? given = null)
    {
        string? content = Option(args, "--content") ?? FindContent();
        if (content is null || !Directory.Exists(Path.Combine(content, "vehicles")) || !Directory.Exists(Path.Combine(content, "stages")))
        { Console.Error.WriteLine($"Dossier content introuvable.\n{Usage}"); return 2; }
        if (Option(args, "--report") is { } report) return Report(content, report);
        // Sans fichier, l'option serait ignorée et lancerait des heures de génération.
        if (args.Contains("--report")) { Console.Error.WriteLine($"--report attend un fichier .md.\n{Usage}"); return 2; }
        if (Option(args, "--courses") is { } courses && Option(args, "--work") is { } states) return WriteCourses(Path.Combine(content, "stages"), Path.Combine(content, "vehicles"), states, courses);
        if (args.Contains("--courses")) { Console.Error.WriteLine($"--courses attend un dossier, et --work le dossier des états.\n{Usage}"); return 2; }
        if (!AiRecomputeTool.TryCouples(args, content, out HashSet<(string Stage, string Vehicle)>? couples, out string? unknown)) { Console.Error.WriteLine($"{unknown}\n{Usage}"); return 2; }
        // Observation : le couple apprend de zéro dans son propre dossier de travail et rien n'est livré dans content/.
        bool observe = args.Contains("--observe");
        int generations = 0;
        if (args.Contains("--generations") && (!observe || !int.TryParse(Option(args, "--generations"), CultureInfo.InvariantCulture, out generations) || generations < 2))
        { Console.Error.WriteLine($"--generations attend un nombre d'au moins 2, avec --observe : une ligne livrée garde les réglages complets.\n{Usage}"); return 2; }
        string work = Option(args, "--work") ?? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", observe ? "ia-apprentissage" : "ia-limite");
        string? only = Option(args, "--stage"), onlyVehicle = Option(args, "--vehicle"), import = Option(args, "--import");
        string stagesDirectory = Path.Combine(content, "stages"), vehiclesDirectory = Path.Combine(content, "vehicles");
        AiLimitOptions options = new()
        {
            Seed = ulong.TryParse(Option(args, "--seed"), CultureInfo.InvariantCulture, out ulong seed) ? seed : 1,
            Threads = int.TryParse(Option(args, "--threads"), CultureInfo.InvariantCulture, out int threads) && threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount - 1),
            FromScratch = observe || args.Contains("--from-scratch"),
        };
        if (generations > 0) options = options with { CoarseGenerations = generations, FineGenerations = Math.Max(1, generations / 2) };
        // Couples de front : ils se partagent les --threads fils (un seul budget), la durée affichée est celle de chacun.
        int pairs = int.TryParse(Option(args, "--pairs"), CultureInfo.InvariantCulture, out int requested) && requested > 0 ? requested : 2;
        bool force = observe || args.Contains("--force");
        LimitEnvelopeSource envelopes = new(rel => Path.Combine(content, rel.Replace('/', Path.DirectorySeparatorChar)), Path.Combine(work, "cache"), warn: Console.WriteLine);
        FileStore store = new(work, observe);

        // Deux calculs du même dossier sur des couples différents restent permis : le second tourne alors sans avancement.
        using AiCampaign? own = given is null ? AiCampaign.Open(work, options.Threads) : null;
        AiCampaign? campaign = given ?? own;
        if (campaign is null) Console.WriteLine($"Un autre calcul travaille déjà dans {work} : celui-ci n'écrit pas son avancement.");

        IEnumerable<AiLimitJob> Jobs()
        {
            string[] stages = Directory.GetDirectories(stagesDirectory).Select(Path.GetFileName).OfType<string>()
                .Where(id => File.Exists(Path.Combine(stagesDirectory, id, "stage.json")) && (only is null || id == only)).Order(StringComparer.Ordinal).ToArray();
            string[] vehicles = Directory.GetDirectories(vehiclesDirectory).Select(Path.GetFileName).OfType<string>()
                .Where(id => File.Exists(Path.Combine(vehiclesDirectory, id, "vehicle.json")) && (onlyVehicle is null || id == onlyVehicle)).Order(StringComparer.Ordinal).ToArray();
            foreach (string stageId in stages)
                foreach (string vehicleId in vehicles)
                    if (couples is null || couples.Contains((stageId, vehicleId))) campaign?.Set((stageId, vehicleId), limit: "waiting", asked: true);
            foreach (string stageId in stages)
                foreach (string vehicleId in vehicles)
                {
                    if (couples is not null && !couples.Contains((stageId, vehicleId))) continue;
                    if (import is not null && !ImportTable.ContainsKey((stageId, vehicleId))) continue;
                    AiLimitJob? job = null;
                    try { job = MakeJob(stagesDirectory, vehiclesDirectory, stageId, vehicleId, envelopes, options, force, import); }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
                    {
                        Console.WriteLine($"{stageId} {vehicleId} - illisible : {ex.Message}");
                        campaign?.Set((stageId, vehicleId), limit: "impossible", detail: ex.Message);
                    }
                    if (job is null) continue;
                    campaign?.Set((stageId, vehicleId), kilometers: new DrivableCorridor(job.Stage).LengthMeters / 1000d);
                    string folder = Path.Combine(work, $"{stageId}-{vehicleId}");
                    yield return job with { Trace = new AiLimitTrace(folder, Console.WriteLine), Live = campaign is null ? null : new AiLimitLive(folder), Started = () => campaign?.Set((stageId, vehicleId), limit: "running") };
                }
        }

        campaign?.Phase(observe ? "observe" : "limit");
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(campaign?.Stop ?? CancellationToken.None);
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        Stopwatch total = Stopwatch.StartNew();
        int delivered = 0, verdicts = 0, skipped = 0, errors = 0;
        try
        {
            AiLimitGenerator.RunAll(Jobs(), store, (job, result) =>
            {
                string path = LearnedLineFile.PathFor(stagesDirectory, job.StageId, job.VehicleId);
                if (!observe && result.Line is { } line) LearnedLineFile.Save(path, line);
                switch (result.Outcome)
                {
                    case AiLimitOutcome.Delivered: delivered++; break;
                    case AiLimitOutcome.Verdict: verdicts++; break;
                    case AiLimitOutcome.Skipped: skipped++; break;
                    default: errors++; break;
                }
                (string outcome, string? detail) = result.Outcome switch
                {
                    AiLimitOutcome.Delivered => ("done", null), AiLimitOutcome.Skipped => job.Existing?.Limit is null ? ("fallback", job.Existing?.LimitVerdict) : ("skipped", null), AiLimitOutcome.Verdict => ("fallback", result.Reason), _ => ("failed", result.Reason),
                };
                campaign?.Set((job.StageId, job.VehicleId), limit: outcome, detail: detail, lap: result.Line?.Limit is { ValidationLapSeconds.Length: > 0 } block ? block.ValidationLapSeconds.Min() : null);
                Console.WriteLine(Format($"{job.StageId} {job.VehicleId} {result.Outcome} {Summary(result.Line)} {result.Reason} {result.Elapsed.TotalSeconds:F0} s"));
            }, Console.WriteLine, stop.Token, pairs, options.Threads);
        }
        catch (OperationCanceledException) { Console.WriteLine("Interrompu : relancer la commande reprend à la dernière génération."); }
        Console.WriteLine(Format($"Total : {delivered} livré(s), {verdicts} verdict(s), {skipped} sauté(s), {errors} erreur(s) en {total.Elapsed.TotalSeconds:F0} s"));
        return errors == 0 ? 0 : 1;
    }

    /// <summary>État du pilote à la limite d'un couple, sans calcul : <c>current</c>, <c>fallback</c> (à jour, mais aucune ligne à la limite valide : l'ancien pilote conduit), <c>stale</c> ou <c>missing</c>, avec son meilleur tour validé et ce qu'il faut en savoir.</summary>
    internal static (string State, double? Lap, string? Detail) StateOf(string stagesDirectory, string vehiclesDirectory, StageSetup stage, string stageId, string vehicleId)
    {
        string path = LearnedLineFile.PathFor(stagesDirectory, stageId, vehicleId);
        if (!File.Exists(path)) return ("missing", null, null);
        LearnedLine existing = LearnedLineFile.Load(path);
        double? lap = existing.Limit is { ValidationLapSeconds.Length: > 0 } block ? block.ValidationLapSeconds.Min() : null;
        if (existing.Limit is null && existing.LimitVerdict is null) return ("missing", null, null);
        string vehicleJson = Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json");
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        if (AiRecomputeTool.EnvelopeOf(vehiclesDirectory, vehicleId, configuration, in specs) is not { } envelope) return ("stale", lap, "la voiture a changé");
        AiLimitJob job = new()
        {
            StageId = stageId, VehicleId = vehicleId, Stage = stage, Specs = specs, PhysicsHash = LimitFingerprint.Physics(vehicleJson), ModelSignature = AiLineGenerator.ModelSignatureOf(vehicleId, configuration),
            Envelope = envelope, Historical = existing, Existing = existing,
        };
        return AiLimitGenerator.IsCurrent(job) ? existing.Limit is null ? ("fallback", (double?)null, existing.LimitVerdict) : ("current", lap, (string?)null) : ("stale", lap, "la voiture, le circuit ou le pilote a changé");
    }

    private static string Summary(LearnedLine? line) => line?.Limit is { } l && l.ValidationLapSeconds.Length > 0
        ? Format($"{l.Kind} meilleur {l.ValidationLapSeconds.Min():F3} moyenne {l.ValidationLapSeconds.Average():F3} chauds {(l.HotLapSeconds.Length > 0 ? l.HotLapSeconds.Min().ToString("F3", CultureInfo.InvariantCulture) : "-")}") : "";

    private static AiLimitJob MakeJob(string stagesDirectory, string vehiclesDirectory, string stageId, string vehicleId, LimitEnvelopeSource envelopes, AiLimitOptions options, bool force, string? import)
    {
        StageSetup stage = HarnessLoader.LoadStage(stagesDirectory, stageId);
        if (!new DrivableCorridor(stage).IsLoop) throw new InvalidOperationException("spéciale ouverte");
        string vehicleJson = Path.Combine(vehiclesDirectory, vehicleId, "vehicle.json"), stageJson = Path.Combine(stagesDirectory, stageId, "stage.json");
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        string physicsHash = LimitFingerprint.Physics(vehicleJson), signature = AiLineGenerator.ModelSignatureOf(vehicleId, configuration);
        LimitEnvelopeRecord envelope = envelopes.Resolve(vehicleId, in specs, configuration, out _) ?? throw new InvalidOperationException("enveloppe introuvable");
        string sourceHash = OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, stageJson), path = LearnedLineFile.PathFor(stagesDirectory, stageId, vehicleId);
        LearnedLine? existing = null;
        if (File.Exists(path))
        {
            try { existing = LearnedLineFile.Load(path); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException) { Console.WriteLine($"{stageId} {vehicleId} : fichier illisible ({ex.Message}), repli"); }
        }
        LearnedLine historical = existing is not null && LearnedLineFile.Check(existing, stage, in specs, sourceHash, signature) == LineStatus.Usable
            ? existing with { Limit = null, LimitVerdict = null }
            : AiLineSource.Fallback(stage, stageId, vehicleId, in specs, sourceHash, signature);
        AiLimitImport? imported = null;
        if (import is not null)
        {
            (LimitUse use, LimitCorridor search, float slip, float hybrid, string suffix) = ImportTable[(stageId, vehicleId)];
            string tune = Path.Combine(import, $"{vehicleId}-{stageId}{suffix}.tune");
            if (!File.Exists(tune)) throw new FileNotFoundException("réglages introuvables", tune);
            imported = new AiLimitImport(LimitLabTool.ReadTuning(tune), use, search, search with { InsetMeters = 0f }, slip, hybrid);
        }
        return new AiLimitJob
        {
            StageId = stageId, VehicleId = vehicleId, Stage = stage, Specs = specs, PhysicsHash = physicsHash, ModelSignature = signature, Envelope = envelope, Historical = historical,
            Existing = existing, Import = imported, Options = options, Force = force,
        };
    }

    /// <summary>État de chaque couple dans <c>&lt;dossier&gt;/&lt;circuit&gt;-&lt;véhicule&gt;/state.json</c>.</summary>
    /// <param name="replay">Observation : un apprentissage fini recommence de zéro au lieu d'être seulement revalidé ; interrompu, il reprend.</param>
    private sealed class FileStore(string work, bool replay) : IAiLimitStore
    {
        private string PathOf(AiLimitJob job) => Path.Combine(work, $"{job.StageId}-{job.VehicleId}", "state.json");

        public AiLimitState? LoadState(AiLimitJob job)
        {
            string path = PathOf(job);
            if (!File.Exists(path)) return null;
            try
            {
                AiLimitState state = AiLimitStateFile.Load(path);
                return replay && state.Step >= 4 ? null : state;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException)
            {
                Console.WriteLine($"{job.StageId} {job.VehicleId} : état illisible ({ex.Message}), le couple repart de zéro");
                return null;
            }
        }

        public void SaveState(AiLimitJob job, AiLimitState state) => AiLimitStateFile.Save(PathOf(job), state);
    }

    /// <summary>Écrit le tracé des couples calculés avant l'enregistrement des générations, d'après le couloir gardé dans leur état ; rien n'est simulé.</summary>
    private static int WriteCourses(string stagesDirectory, string vehiclesDirectory, string states, string output)
    {
        foreach (IGrouping<string, string> stage in Directory.GetDirectories(stagesDirectory).Select(d => Path.GetFileName(d)!).Where(id => File.Exists(Path.Combine(stagesDirectory, id, "stage.json")))
            .SelectMany(id => Directory.GetDirectories(states, $"{id}-*").Select(d => (id, d))).GroupBy(p => p.id, p => p.d))
        {
            StageSetup? setup = null;
            foreach (string directory in stage)
            {
                string name = Path.GetFileName(directory), vehicle = name[(stage.Key.Length + 1)..], state = Path.Combine(directory, "state.json"), manifest = Path.Combine(vehiclesDirectory, vehicle, "vehicle.json");
                if (!File.Exists(state) || !File.Exists(manifest) || File.Exists(Path.Combine(directory, AiLimitTrace.CourseFile)) || File.Exists(Path.Combine(output, name, AiLimitTrace.CourseFile))) continue;
                try
                {
                    if (AiLimitStateFile.Load(state).DriveCorridor is not { } corridor) continue;
                    setup ??= HarnessLoader.LoadStage(stagesDirectory, stage.Key);
                    VehicleSpecs specs = VehicleConfigLoader.LoadPackage(manifest).Physics.ToVehicleSpecs();
                    new AiLimitTrace(Path.Combine(output, name), Console.WriteLine).WriteCourse(new DrivableCorridor(setup, corridor.ToOptions(specs)), corridor);
                    Console.WriteLine($"{name} : tracé écrit");
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
                { Console.WriteLine($"{name} : tracé impossible ({ex.Message})"); }
            }
        }
        return 0;
    }

    /// <summary>Relit les fichiers livrés, sans simuler, et écrit le tableau du contrat (§ 4).</summary>
    private static int Report(string content, string output)
    {
        string stagesDirectory = Path.Combine(content, "stages");
        Dictionary<(string, string), double> old = ReadOldTimes(Path.Combine(FindRoot(content), "docs", "mesures", "ia-lignes.md"));
        StringBuilder text = new();
        LimitRevisions r = LimitRevisions.Current;
        text.Append(Format($"# Pilote à la limite : couples générés\n\nRévisions : sonde {r.Probe}, optimiseur {r.Optimizer}, pilote {r.Pilot}.\n\n"));
        text.Append("| Circuit | Véhicule | Cran | Meilleur (10 tours) | Moyenne | Meilleur à pneus chauds | Ancien | Écart à l'ancien | Pole | Écart à la pole | Pluie | Parts | Raison du repli | Durée du calcul |\n");
        text.Append("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (string file in Directory.GetFiles(stagesDirectory, "*.line.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            LearnedLine line;
            try { line = LearnedLineFile.Load(file); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException) { continue; }
            if (line.Limit is null && line.LimitVerdict is null) continue;
            (string stage, string vehicle) = (line.StageId, line.VehicleId);
            LimitLine? block = line.Limit;
            double? oldTime = old.TryGetValue((stage, vehicle), out double o) ? o : null;
            double? best = block is { ValidationLapSeconds.Length: > 0 } ? block.ValidationLapSeconds.Min() : null;
            double? mean = block is { ValidationLapSeconds.Length: > 0 } ? block.ValidationLapSeconds.Average() : null;
            double? hot = block is { HotLapSeconds.Length: > 0 } ? block.HotLapSeconds.Min() : null;
            Poles.TryGetValue((stage, vehicle), out double pole);
            string Cell(double? v) => v is { } x ? x.ToString("F3", CultureInfo.InvariantCulture) : "-";
            string cran = block is null ? "historique" : block.Kind == LimitKind.Refined ? "affiné" : "optimisé";
            string Gap(double? v, double? reference) => v is { } a && reference is { } b && b > 0 ? Format($"{(a / b - 1) * 100:+0.0;-0.0} %") : "-";
            text.Append(Format($"| {stage} | {vehicle} | {cran} | {Cell(best)} | {Cell(mean)} | {Cell(hot)} | {Cell(oldTime)} | {Gap(best, oldTime)} | {(pole > 0 ? Cell(pole) : "-")} | {Gap(hot ?? best, pole > 0 ? pole : null)} | {(block is null ? "-" : block.WetValidated ? "validée" : "non validée")} | {(block is null ? "-" : AiLimitOptions.Show(block.Use))} | {line.LimitVerdict ?? "-"} | n/d |\n"));
        }
        File.WriteAllText(output, text.ToString());
        Console.WriteLine($"Tableau écrit : {output}");
        return 0;
    }

    private static Dictionary<(string, string), double> ReadOldTimes(string path)
    {
        Dictionary<(string, string), double> times = [];
        if (!File.Exists(path)) return times;
        foreach (string row in File.ReadLines(path))
        {
            string[] cells = row.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (cells.Length >= 5 && double.TryParse(cells[4].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)) times[(cells[0], cells[1])] = seconds;
        }
        return times;
    }

    private static string FindRoot(string content) => Path.GetDirectoryName(Path.GetFullPath(content.TrimEnd(Path.DirectorySeparatorChar))) ?? ".";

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
