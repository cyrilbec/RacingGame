using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RacingGame.Harness;

/// <summary>Paramètre libre du fichier d'entrée : chemins dans le manifeste, mode « set » (valeur écrite), « scale » (facteur appliqué à chaque chemin) ou « nuisance » (aucun chemin : facteur qui multiplie les mesures des cibles qui le citent par <c>scaleBy</c>, par exemple le rapport entre un temps théorique et un chrono réel).</summary>
public sealed record PublicFitParameterDef(string Id, string Mode, IReadOnlyList<string> Paths, double Initial, double Min, double Max,
    double PriorSigma, string Source, string Note);

/// <summary>Cible du fichier d'entrée ; <see cref="Kind"/> : <c>sourced</c> (source publique lue), <c>derived</c> (calculée ou source secondaire), <c>estimate</c> ; <see cref="HeldOut"/> : cible de contrôle, mesurée mais hors du calage.</summary>
public sealed record PublicFitTargetDef(string Id, string Measure, double Value, double Sigma, string Kind, string Unit, string Source, string Note, string ScaleBy = "", bool HeldOut = false);

/// <summary>Problème de calage d'une voiture, lu de <c>fit/&lt;véhicule&gt;.json</c> (schéma <c>fit/fit.schema.json</c>).</summary>
public sealed record PublicFitProblem(string Vehicle, FitSettings Settings, IReadOnlyList<PublicFitParameterDef> Parameters, IReadOnlyList<PublicFitTargetDef> Targets)
{
    public static readonly string[] Kinds = ["sourced", "derived", "estimate"];

    /// <summary>Fils par défaut : la moitié des cœurs, au plus 4 (la machine de calcul est partagée) ; <c>--threads</c> ou <c>settings.threads</c> le remplacent.</summary>
    public static int DefaultThreads => Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    /// <summary>Chemin d'un fichier de <c>fit/</c>, résolu comme <see cref="CalibrationTargets.TargetsPath"/>.</summary>
    public static string InputPath(string file, [CallerFilePath] string source = "")
    {
        string relative = Path.Combine("fit", file);
        string fromRoot = Path.Combine(Directory.GetCurrentDirectory(), "src", "RacingGame.Harness", relative);
        if (File.Exists(fromRoot)) return fromRoot;
        string beside = Path.Combine(Path.GetDirectoryName(source) ?? "", relative);
        if (File.Exists(beside)) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "RacingGame.Harness", relative);
            if (File.Exists(candidate)) return candidate;
        }
        return beside;
    }

    /// <summary>Véhicules qui ont un fichier de calage, par ordre alphabétique.</summary>
    public static IReadOnlyList<string> VehiclesWithInput()
    {
        string directory = Path.GetDirectoryName(InputPath("fit.schema.json"))!;
        if (!Directory.Exists(directory)) return [];
        return Directory.GetFiles(directory, "*.json").Select(Path.GetFileNameWithoutExtension)
            .Where(name => name is not null && name != "fit.schema").Select(name => name!).Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>Lit et valide un fichier d'entrée ; <paramref name="threads"/> et <paramref name="seed"/> (si donnés) remplacent ceux du fichier.</summary>
    public static PublicFitProblem Parse(string json, int? threads = null, int? seed = null, int? maxIterations = null)
    {
        JsonNode root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })
            ?? throw new InvalidDataException("Fichier de calage vide.");
        string vehicle = Text(root, "vehicle");
        JsonNode? settingsNode = root["settings"];
        FitSettings settings = new()
        {
            MaxIterations = maxIterations ?? Int(settingsNode, "maxIterations", 15),
            StepFraction = Number(settingsNode, "stepFraction", 0.3),
            IdentifiabilityThreshold = Number(settingsNode, "identifiabilityThreshold", 0.05),
            SourcedToleranceSigma = Number(settingsNode, "sourcedToleranceSigma", 0.1),
            Starts = Int(settingsNode, "starts", 1),
            Seed = seed ?? Int(settingsNode, "seed", 1),
            Threads = threads ?? Int(settingsNode, "threads", DefaultThreads),
            Tolerance = Number(settingsNode, "tolerance", 1e-8),
            SourcedFloorSigma = Number(settingsNode, "sourcedFloorSigma", 0.5),
            HeldOutToleranceSigma = Number(settingsNode, "heldOutToleranceSigma", 0.5),
        };
        List<PublicFitParameterDef> parameters = [];
        foreach (JsonNode? node in (root["parameters"] as JsonArray) ?? throw new InvalidDataException("parameters manquant."))
        {
            string id = Text(node, "id");
            string mode = (string?)node?["mode"] ?? "set";
            if (mode is not ("set" or "scale" or "nuisance")) throw new InvalidDataException($"Paramètre {id} : mode « {mode} » inconnu (set, scale ou nuisance).");
            string[] paths = ((node!["paths"] as JsonArray) ?? [])
                .Select(p => (string?)p ?? "").Where(p => p.Length > 0).ToArray();
            if ((paths.Length == 0) != (mode == "nuisance")) throw new InvalidDataException($"Paramètre {id} : un paramètre nuisance n'a aucun chemin, les autres en ont au moins un.");
            double initial = Number(node, "initial", double.NaN), min = Number(node, "min", double.NaN), max = Number(node, "max", double.NaN), sigma = Number(node, "sigma", double.NaN);
            if (mode == "scale" && Math.Abs(initial - 1.0) > 1e-12) throw new InvalidDataException($"Paramètre {id} : en mode scale, initial vaut 1 (la valeur du manifeste).");
            if (!(min <= initial && initial <= max && min < max && sigma > 0.0))
                throw new InvalidDataException($"Paramètre {id} : il faut min <= initial <= max, min < max et sigma > 0.");
            if (parameters.Any(p => p.Id == id)) throw new InvalidDataException($"Paramètre {id} en double.");
            parameters.Add(new PublicFitParameterDef(id, mode, paths, initial, min, max, sigma, Text(node, "source"), (string?)node["note"] ?? ""));
        }
        List<PublicFitTargetDef> targets = [];
        foreach (JsonNode? node in (root["targets"] as JsonArray) ?? throw new InvalidDataException("targets manquant."))
        {
            string id = Text(node, "id"), kind = Text(node, "kind");
            if (!Kinds.Contains(kind)) throw new InvalidDataException($"Cible {id} : kind « {kind} » inconnu (sourced, derived, estimate).");
            double value = Number(node, "value", double.NaN), sigma = Number(node, "sigma", double.NaN);
            if (!double.IsFinite(value) || !(sigma > 0.0)) throw new InvalidDataException($"Cible {id} : value ou sigma invalide.");
            if (targets.Any(t => t.Id == id)) throw new InvalidDataException($"Cible {id} en double.");
            string source = Text(node, "source");
            if (kind != "estimate" && source.Trim().Length < 10) throw new InvalidDataException($"Cible {id} : une cible {kind} cite sa source.");
            targets.Add(new PublicFitTargetDef(id, Text(node, "measure"), value, sigma, kind, (string?)node?["unit"] ?? "", source, (string?)node?["note"] ?? "", (string?)node?["scaleBy"] ?? "", node?["heldOut"]?.GetValue<bool>() ?? false));
        }
        if (parameters.Count == 0 || targets.Count == 0) throw new InvalidDataException("Au moins un paramètre et une cible sont requis.");
        foreach (PublicFitTargetDef target in targets.Where(t => t.ScaleBy.Length > 0))
            if (!parameters.Any(p => p.Id == target.ScaleBy && p.Mode == "nuisance"))
                throw new InvalidDataException($"Cible {target.Id} : scaleBy « {target.ScaleBy} » n'est pas un paramètre nuisance.");
        return new PublicFitProblem(vehicle, settings, parameters, targets);
    }

    private static string Text(JsonNode? node, string key)
        => (string?)node?[key] is { Length: > 0 } text ? text : throw new InvalidDataException($"Champ « {key} » manquant.");

    private static double Number(JsonNode? node, string key, double fallback)
        => node?[key] is JsonNode value ? (double)value : fallback;

    private static int Int(JsonNode? node, string key, int fallback)
        => node?[key] is JsonNode value ? (int)value : fallback;

    /// <summary>Les paramètres du solveur, dans l'ordre du fichier.</summary>
    public IReadOnlyList<FitParameter> SolverParameters() => Parameters.Select(p => new FitParameter(p.Id, p.Initial, p.Min, p.Max, p.PriorSigma)).ToList();

    public IReadOnlyList<FitTarget> SolverTargets() => Targets.Select(t => new FitTarget(t.Id, t.Value, t.Sigma, t.Kind == "sourced", t.HeldOut)).ToList();

    public static string Format(double value) => value.ToString("G7", CultureInfo.InvariantCulture);
}
