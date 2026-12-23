using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Exécution d'un calage (<see cref="PublicFitSolver"/> sur le manifeste d'une voiture), rapport lisible, proposition JSON et application de la proposition.</summary>
public static class PublicFitReport
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Circuits cités par les mesures <c>lap.*</c> du problème, chargés une fois et partagés en lecture seule par tous les fils.</summary>
    public static IReadOnlyDictionary<string, StageSetup> LoadStages(PublicFitProblem problem, string stagesDirectory)
    {
        Dictionary<string, StageSetup> stages = new(StringComparer.Ordinal);
        foreach (string? stage in problem.Targets.Select(t => PublicFitMeasures.StageOf(t.Measure)).Where(s => s is not null).Distinct())
            stages[stage!] = HarnessLoader.LoadStage(stagesDirectory, stage!);
        return stages;
    }

    /// <summary>Lance le calage. Une valeur que le chargeur refuse donne des mesures non finies : le pas est écarté.</summary>
    public static FitResult Run(PublicFitProblem problem, PublicFitManifest manifest, IReadOnlyDictionary<string, StageSetup> stages)
    {
        string[] measures = problem.Targets.Select(t => t.Measure).ToArray();
        int[] scaleIndex = problem.Targets.Select(t => t.ScaleBy.Length == 0 ? -1 : problem.Parameters.ToList().FindIndex(p => p.Id == t.ScaleBy)).ToArray();
        double[] Measure(double[] theta)
        {
            VehicleConfiguration? configuration = manifest.Configuration(theta);
            if (configuration is null) return measures.Select(_ => double.NaN).ToArray();
            double[] values = PublicFitMeasures.Evaluate(configuration, measures, stages);
            for (int i = 0; i < values.Length; i++)
                if (scaleIndex[i] >= 0) values[i] *= theta[scaleIndex[i]];
            return values;
        }
        return PublicFitSolver.Solve(problem.SolverParameters(), problem.SolverTargets(), Measure, problem.Settings);
    }

    public static string Text(PublicFitProblem problem, FitResult result)
    {
        StringBuilder text = new();
        int sourced = problem.Targets.Count(t => t.Kind == "sourced"), derived = problem.Targets.Count(t => t.Kind == "derived"), heldOut = problem.Targets.Count(t => t.HeldOut);
        text.AppendLine(string.Create(C, $"Calage sur données publiques : {problem.Vehicle}"));
        text.AppendLine(string.Create(C, $"Paramètres libres {problem.Parameters.Count}, cibles {problem.Targets.Count} (sourced {sourced}, derived {derived}, estimate {problem.Targets.Count - sourced - derived}) dont {heldOut} de contrôle hors calage."));
        text.AppendLine(string.Create(C, $"Graine {problem.Settings.Seed}, fils {problem.Settings.Threads}, départs {problem.Settings.Starts}, itérations {result.Iterations}, évaluations {result.Evaluations}, convergé {(result.Converged ? "oui" : "non")}."));
        text.AppendLine(string.Create(C, $"Coût (demi-somme des carrés, a priori compris) : {result.CostBefore:F3} avant, {result.CostAfter:F3} après."));
        text.AppendLine();
        text.AppendLine("Paramètres (valeur écrite dans le manifeste ; un paramètre que les cibles ne déterminent pas est FIGÉ à sa valeur initiale, jamais ajusté ni présenté comme une mesure)");
        text.AppendLine("id | avant | après | σ a priori | σ a posteriori | variance retirée | statut");
        for (int j = 0; j < result.Parameters.Count; j++)
        {
            FitParameterResult p = result.Parameters[j];
            PublicFitParameterDef def = problem.Parameters[j];
            string status = p.Identifiable ? "AJUSTÉ (déterminé par les cibles)" : "FIGÉ : non identifiable, valeur initiale conservée";
            if (def.Mode == "nuisance") status += " (facteur de nuisance, pas une valeur du manifeste)";
            if (p.Bound.Length > 0) status += $" ; à la borne {p.Bound}";
            text.AppendLine(string.Create(C, $"{p.Id} ({def.Mode}) | {p.Before:G6} | {p.After:G6} | {p.PriorSigma:G3} | {p.PosteriorSigma:G3} | {p.InformationFraction:P0} | {status}"));
        }
        text.AppendLine();
        text.AppendLine("Cibles");
        text.AppendLine("id mesure | cible ± σ | avant (écart en σ) | après (écart en σ) | nature | verdict");
        for (int i = 0; i < result.Targets.Count; i++)
        {
            FitTargetResult t = result.Targets[i];
            PublicFitTargetDef def = problem.Targets[i];
            text.AppendLine(string.Create(C, $"{t.Id} {def.Measure} | {t.Value:G6} ± {t.Sigma:G3} {def.Unit} | {t.MeasureBefore:G6} ({t.ZBefore:F2}) | {t.MeasureAfter:G6} ({t.ZAfter:F2}) | {def.Kind}{(t.HeldOut ? " CONTRÔLE hors calage" : "")} | {(t.Degraded ? "DÉGRADÉE" : "ok")}"));
        }
        if (result.Sensitivity.Count == result.Parameters.Count && result.Sensitivity.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("Sensibilités : effet d'un σ a priori du paramètre (ligne) sur chaque cible (colonne), en σ de la cible, au point final");
            text.AppendLine("paramètre | " + string.Join(" | ", problem.Targets.Select(t => t.Id)));
            for (int j = 0; j < result.Parameters.Count; j++)
                text.AppendLine(result.Parameters[j].Id + " | " + string.Join(" | ", result.Sensitivity[j].Select(v => v.ToString("+0.00;-0.00;0.00", C))));
        }
        if (result.WeakDirections.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("Combinaisons de paramètres que les données ne déterminent pas (seuil de variance retirée atteint ou non) :");
            foreach (FitDirection direction in result.WeakDirections)
                text.AppendLine(string.Create(C, $"- information {direction.Eigenvalue:G3} (variance retirée {direction.InformationFraction:P1}) : {string.Join(" ", direction.Loadings.Select(l => string.Create(C, $"{l.Value:+0.00;-0.00} {l.Key}")))}"));
        }
        foreach (string warning in result.Warnings) text.AppendLine("AVERTISSEMENT : " + warning);
        text.AppendLine();
        text.AppendLine(result.Accepted ? "Verdict : proposition ACCEPTÉE (aucun garde-fou violé). --apply écrit les seuls paramètres AJUSTÉS ; les figés gardent leur valeur, et les cibles « après » sont celles de cet état."
            : "Verdict : proposition REJETÉE : " + string.Join(" ; ", result.Violations));
        return text.ToString();
    }

    /// <summary>Proposition à écrire (jamais appliquée seule) : par paramètre, chaque nombre du manifeste avant et après, et le drapeau <c>apply</c> (vrai si identifiable).</summary>
    public static string ProposalJson(PublicFitProblem problem, FitResult result, PublicFitManifest manifest)
    {
        JsonArray parameters = [];
        for (int j = 0; j < result.Parameters.Count; j++)
        {
            FitParameterResult p = result.Parameters[j];
            JsonArray changes = [];
            for (int s = 0; s < manifest.SlotsOf(j).Count; s++)
            {
                PublicFitManifest.Slot slot = manifest.SlotsOf(j)[s];
                changes.Add(new JsonObject
                {
                    ["path"] = slot.Path,
                    ["before"] = slot.Original,
                    ["after"] = double.Parse(PublicFitProblem.Format(manifest.WrittenValue(j, s, p.After)), C),
                });
            }
            parameters.Add(new JsonObject
            {
                ["id"] = p.Id,
                ["apply"] = p.Identifiable && problem.Parameters[j].Mode != "nuisance",
                ["identifiable"] = p.Identifiable,
                ["before"] = p.Before,
                ["after"] = double.Parse(PublicFitProblem.Format(p.After), C),
                ["sigmaPosterior"] = double.Parse(PublicFitProblem.Format(p.PosteriorSigma), C),
                ["changes"] = changes,
            });
        }
        JsonObject root = new()
        {
            ["schemaVersion"] = 1,
            ["vehicle"] = problem.Vehicle,
            ["seed"] = problem.Settings.Seed,
            ["accepted"] = result.Accepted,
            ["violations"] = new JsonArray(result.Violations.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
            ["parameters"] = parameters,
        };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
    }

    /// <summary>
    /// Applique une proposition à <paramref name="manifestPath"/> : seulement si elle est acceptée, du bon véhicule et que chaque nombre vaut encore sa valeur « avant »,
    /// pour les paramètres dont <c>apply</c> est vrai. Écrit le fichier d'un bloc ; code 0 si appliquée, 1 si refusée.
    /// </summary>
    public static int Apply(string vehicle, string manifestPath, string proposalPath, TextWriter output)
    {
        JsonNode proposal = JsonNode.Parse(File.ReadAllText(proposalPath)) ?? throw new InvalidDataException("Proposition vide.");
        if ((string?)proposal["vehicle"] != vehicle) { output.WriteLine($"Proposition pour « {(string?)proposal["vehicle"]} », pas pour « {vehicle} » : refusée."); return 1; }
        if (proposal["accepted"]?.GetValue<bool>() != true) { output.WriteLine("Proposition rejetée par les garde-fous : refusée."); return 1; }
        List<(string Path, double Expected, double Value)> changes = [];
        List<string> applied = [];
        foreach (JsonNode? parameter in proposal["parameters"]!.AsArray())
        {
            if (parameter!["apply"]?.GetValue<bool>() != true) continue;
            applied.Add((string)parameter["id"]!);
            foreach (JsonNode? change in parameter["changes"]!.AsArray())
                changes.Add(((string)change!["path"]!, (double)change["before"]!, (double)change["after"]!));
        }
        if (changes.Count == 0) { output.WriteLine("Aucun paramètre à appliquer."); return 1; }
        byte[] updated = PublicFitManifest.Replace(File.ReadAllBytes(manifestPath), changes, out IReadOnlyList<string> mismatches);
        if (mismatches.Count > 0)
        {
            output.WriteLine("Le manifeste a changé depuis la proposition ; refusée : " + string.Join(" ; ", mismatches));
            return 1;
        }
        File.WriteAllBytes(manifestPath, updated);
        output.WriteLine(string.Create(C, $"Appliqué à {manifestPath} : {string.Join(", ", applied)} ({changes.Count} valeurs)."));
        return 0;
    }
}
