using System.Globalization;
using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--fit-public &lt;véhicule&gt;</c> : cherche les paramètres inconnus qui collent le mieux à toutes les cibles publiques à la fois
/// (<c>src/RacingGame.Harness/fit/&lt;véhicule&gt;.json</c>, moindres carrés pondérés régularisés par l'a priori), rapporte les valeurs avant et après,
/// les incertitudes a posteriori et les paramètres que les données publiques ne déterminent pas. N'écrit jamais <c>vehicle.json</c> :
/// <c>--out</c> écrit une proposition, <c>--apply proposition.json</c> l'applique (seule voie d'écriture).
/// </summary>
internal static class PublicFitTool
{
    public const string Flag = "--fit-public";
    public const string Usage = "         RacingGame.DevTools --fit-public vehicule [--input fit.json] [--threads n] [--seed n] [--max-iter n (0 : sensibilités seules)] [--out proposition.json] [--stages dossier] [--vehicles dossier]\n"
        + "         RacingGame.DevTools --fit-public vehicule --apply proposition.json [--vehicles dossier]";

    public static int Run(string[] args)
    {
        string? vehicle = null, input = null, output = null, stages = null, packages = null, apply = null;
        int? threads = null, seed = null, maxIterations = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Flag when vehicle is null && i + 1 < args.Length: vehicle = args[++i]; break;
                case "--input" when input is null && i + 1 < args.Length: input = args[++i]; break;
                case "--out" when output is null && i + 1 < args.Length: output = args[++i]; break;
                case "--stages" when stages is null && i + 1 < args.Length: stages = args[++i]; break;
                case "--vehicles" when packages is null && i + 1 < args.Length: packages = args[++i]; break;
                case "--apply" when apply is null && i + 1 < args.Length: apply = args[++i]; break;
                case "--threads" when threads is null && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int t) && t >= 1:
                    threads = t; i++; break;
                case "--seed" when seed is null && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int s):
                    seed = s; i++; break;
                case "--max-iter" when maxIterations is null && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int m):
                    maxIterations = m; i++; break;
                default:
                    Console.Error.WriteLine($"Argument inattendu « {args[i]} ».\n{Usage}");
                    return 2;
            }
        }
        if (vehicle is null) { Console.Error.WriteLine(Usage); return 2; }
        packages ??= DevToolsOptions.DefaultPackagesDirectory();
        string manifestPath = HarnessLoader.VehicleManifest(packages, vehicle);
        if (!File.Exists(manifestPath))
        {
            Console.Error.WriteLine($"Manifeste introuvable : {manifestPath}. Indiquez le dossier avec --vehicles.");
            return 2;
        }
        if (apply is not null)
        {
            if (input is not null || output is not null || threads is not null || seed is not null || maxIterations is not null || stages is not null)
            {
                Console.Error.WriteLine("--apply ne se combine avec aucune option de calcul.\n" + Usage);
                return 2;
            }
            if (!File.Exists(apply)) { Console.Error.WriteLine($"Proposition introuvable : {apply}."); return 2; }
            return PublicFitReport.Apply(vehicle, manifestPath, apply, Console.Out);
        }

        string inputPath = input ?? PublicFitProblem.InputPath(vehicle + ".json");
        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"Fichier de calage introuvable : {inputPath} (disponibles : {string.Join(", ", PublicFitProblem.VehiclesWithInput())}).");
            return 2;
        }
        PublicFitProblem problem;
        PublicFitManifest manifest;
        try
        {
            problem = PublicFitProblem.Parse(File.ReadAllText(inputPath), threads, seed, maxIterations);
            if (problem.Vehicle != vehicle) throw new InvalidDataException($"le fichier est pour « {problem.Vehicle} », pas pour « {vehicle} »");
            foreach (PublicFitTargetDef target in problem.Targets)
                if (PublicFitMeasures.Validate(target.Measure) is { } error) throw new InvalidDataException($"cible {target.Id} : {error}");
            manifest = new PublicFitManifest(File.ReadAllBytes(manifestPath), problem.Parameters);
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or FormatException or InvalidOperationException)
        {
            Console.Error.WriteLine($"Fichier de calage invalide : {ex.Message}");
            return 2;
        }

        string stagesDirectory = stages ?? Path.GetFullPath(Path.Combine(packages, "..", "stages"));
        IReadOnlyDictionary<string, RacingGame.Session.StageSetup> loaded;
        try { loaded = PublicFitReport.LoadStages(problem, stagesDirectory); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Impossible de charger les circuits sous « {stagesDirectory} ». {ex.Message}");
            return 2;
        }

        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        FitResult result = PublicFitReport.Run(problem, manifest, loaded);
        Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Durée du calcul : {clock.Elapsed.TotalSeconds:F0} s ({result.Evaluations} évaluations, {problem.Settings.Threads} fils)."));
        Console.Write(PublicFitReport.Text(problem, result));
        if (output is not null)
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(output, PublicFitReport.ProposalJson(problem, result, manifest), new System.Text.UTF8Encoding(false));
            Console.WriteLine($"Proposition écrite : {output} (vehicle.json inchangé ; appliquer avec --fit-public {vehicle} --apply {output}).");
        }
        return result.Accepted ? 0 : 1;
    }
}
