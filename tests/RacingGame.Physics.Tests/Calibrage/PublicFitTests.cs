using System.Text;
using RacingGame.Harness;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Calage sur données publiques (<c>--fit-public</c>) : problème synthétique à solution connue, paramètre non identifiable, déterminisme, garde-fous et fichiers livrés. Aucune simulation.</summary>
public sealed class PublicFitTests
{
    private static readonly string[] Shipped = ["2024_porsche_992_gt3_r", "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

    /// <summary>Trois mesures de (a, b) et un paramètre c que rien ne mesure ; solution connue a = 2, b = 1.</summary>
    private static double[] Model(double[] theta) => [theta[0] + 2.0 * theta[1], theta[0] * theta[1], theta[0] - theta[1]];

    private static (IReadOnlyList<FitParameter> Parameters, IReadOnlyList<FitTarget> Targets) Problem(bool sourcedFirst = false)
    {
        FitParameter[] parameters =
        [
            new("a", 1.5, 0.0, 5.0, 10.0), new("b", 1.5, 0.0, 5.0, 10.0), new("c", 7.0, 0.0, 20.0, 3.0),
        ];
        FitTarget[] targets = [new("t0", 4.0, 0.01, sourcedFirst), new("t1", 2.0, 0.01, false), new("t2", 1.0, 0.01, false)];
        return (parameters, targets);
    }

    [Fact(DisplayName = "calage : un problème synthétique à solution connue est retrouvé, le coût baisse")]
    public void Synthetic_problem_recovers_the_known_solution()
    {
        (IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets) = Problem();
        FitResult result = PublicFitSolver.Solve(parameters, targets, Model, new FitSettings { Threads = 2 });
        Assert.InRange(result.Parameters[0].After, 1.995, 2.005);
        Assert.InRange(result.Parameters[1].After, 0.995, 1.005);
        Assert.True(result.CostAfter < result.CostBefore * 1e-3, $"coût {result.CostBefore} -> {result.CostAfter}");
        Assert.True(result.Accepted, string.Join(" ; ", result.Violations));
        Assert.All(result.Parameters.Take(2), p => Assert.True(p.Identifiable, $"{p.Id} doit être identifiable"));
        Assert.All(result.Parameters.Take(2), p => Assert.True(p.PosteriorSigma < 0.05 * p.PriorSigma));
    }

    [Fact(DisplayName = "calage : un paramètre que rien ne mesure est signalé non identifiable et garde son écart type a priori")]
    public void Unmeasured_parameter_is_reported_non_identifiable()
    {
        (IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets) = Problem();
        FitResult result = PublicFitSolver.Solve(parameters, targets, Model, new FitSettings());
        FitParameterResult c = result.Parameters[2];
        Assert.False(c.Identifiable);
        Assert.Equal(0.0, c.InformationFraction, 9);
        Assert.Equal(c.PriorSigma, c.PosteriorSigma, 9);
        Assert.Equal(7.0, c.After, 9);
        Assert.Contains(result.WeakDirections, d => d.Loadings.Any(l => l.Key == "c" && Math.Abs(l.Value) > 0.99));
    }

    [Fact(DisplayName = "calage : le résultat est identique au bit près quel que soit le nombre de fils")]
    public void Result_does_not_depend_on_thread_count()
    {
        (IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets) = Problem();
        FitResult one = PublicFitSolver.Solve(parameters, targets, Model, new FitSettings { Threads = 1, Starts = 3, Seed = 7 });
        FitResult many = PublicFitSolver.Solve(parameters, targets, Model, new FitSettings { Threads = 8, Starts = 3, Seed = 7 });
        Assert.Equal(one.Evaluations, many.Evaluations);
        Assert.Equal(one.CostAfter, many.CostAfter);
        for (int i = 0; i < one.Parameters.Count; i++)
        {
            Assert.Equal(one.Parameters[i].After, many.Parameters[i].After);
            Assert.Equal(one.Parameters[i].PosteriorSigma, many.Parameters[i].PosteriorSigma);
        }
    }

    [Fact(DisplayName = "calage : une solution qui dégrade une cible sourced est rejetée")]
    public void Degrading_a_sourced_target_is_rejected()
    {
        FitParameter[] parameters = [new("a", 1.0, 0.0, 5.0, 10.0)];
        FitTarget[] targets = [new("sourced", 1.0, 0.1, true), new("derived", 3.0, 0.01, false)];
        FitResult result = PublicFitSolver.Solve(parameters, targets, theta => [theta[0], theta[0]], new FitSettings());
        Assert.False(result.Accepted);
        Assert.Contains(result.Violations, v => v.Contains("sourced", StringComparison.Ordinal));
        Assert.True(result.Targets[0].Degraded);
    }

    [Fact(DisplayName = "calage : un déplacement d'une cible sourced dans son incertitude n'est pas une dégradation")]
    public void Sourced_target_moving_inside_its_uncertainty_is_not_degraded()
    {
        FitParameter[] parameters = [new("a", 1.0, 0.0, 5.0, 10.0)];
        FitTarget[] targets = [new("sourced", 1.0, 1.0, true), new("derived", 1.4, 0.01, false)];
        FitResult result = PublicFitSolver.Solve(parameters, targets, theta => [theta[0], theta[0]], new FitSettings());
        Assert.False(result.Targets[0].Degraded);
        Assert.InRange(result.Targets[0].ZAfter, 0.1, 0.5);
        Assert.True(result.Accepted, string.Join(" ; ", result.Violations));
    }

    [Fact(DisplayName = "calage : la solution reste dans les bornes physiques")]
    public void Solution_stays_inside_bounds()
    {
        FitParameter[] parameters = [new("a", 1.0, 0.0, 1.5, 10.0)];
        FitTarget[] targets = [new("t", 4.0, 0.01, false)];
        FitResult result = PublicFitSolver.Solve(parameters, targets, theta => [theta[0]], new FitSettings());
        Assert.InRange(result.Parameters[0].After, 0.0, 1.5);
        Assert.Equal("max", result.Parameters[0].Bound);
    }

    /// <summary>Le paramètre d agit si peu (fraction de variance retirée de 2 %, sous le seuil de 5 %) qu une régularisation seule le déplacerait.</summary>
    private static double[] WeakModel(double[] theta) => [theta[0] + 2.0 * theta[1], theta[0] * theta[1], theta[0] - theta[1], 0.0005 * theta[2]];

    [Fact(DisplayName = "calage : un paramètre faiblement déterminé est figé à sa valeur initiale et le rapport évalue l'état écrit")]
    public void Weakly_determined_parameter_is_frozen_and_the_reported_state_is_the_written_one()
    {
        FitParameter[] parameters = [new("a", 1.5, 0.0, 5.0, 10.0), new("b", 1.5, 0.0, 5.0, 10.0), new("d", 1.0, 0.0, 9.0, 3.0)];
        FitTarget[] targets = [new("t0", 4.0, 0.01, false), new("t1", 2.0, 0.01, false), new("t2", 1.0, 0.01, false), new("t3", 0.004, 0.01, false)];
        FitResult result = PublicFitSolver.Solve(parameters, targets, WeakModel, new FitSettings());
        FitParameterResult d = result.Parameters[2];
        Assert.False(d.Identifiable);
        Assert.Equal(1.0, d.After);
        Assert.InRange(d.InformationFraction, 0.001, 0.05);
        double[] written = WeakModel([result.Parameters[0].After, result.Parameters[1].After, d.After]);
        for (int i = 0; i < written.Length; i++) Assert.Equal(written[i], result.Targets[i].MeasureAfter, 9);
        Assert.InRange(result.Parameters[0].After, 1.995, 2.005);
    }

    [Fact(DisplayName = "calage : une cible de contrôle hors calage n'entre pas dans l'ajustement mais fait rejeter une dérive")]
    public void Held_out_target_is_excluded_from_the_fit_and_guards_against_drift()
    {
        FitParameter[] parameters = [new("a", 1.0, 0.0, 5.0, 10.0)];
        FitTarget[] fitOnly = [new("fit", 3.0, 0.01, false)];
        FitTarget[] withControl = [new("fit", 3.0, 0.01, false), new("control", 1.0, 0.1, false, HeldOut: true)];
        FitResult alone = PublicFitSolver.Solve(parameters, fitOnly, theta => [theta[0]], new FitSettings());
        FitResult controlled = PublicFitSolver.Solve(parameters, withControl, theta => [theta[0], theta[0]], new FitSettings());
        Assert.Equal(alone.Parameters[0].After, controlled.Parameters[0].After, 9);
        Assert.Equal(alone.CostAfter, controlled.CostAfter, 9);
        Assert.True(controlled.Targets[1].HeldOut);
        Assert.True(controlled.Targets[1].Degraded);
        Assert.False(controlled.Accepted);
        Assert.Contains(controlled.Violations, v => v.Contains("contrôle", StringComparison.Ordinal));
        FitResult consistent = PublicFitSolver.Solve(parameters, [new("fit", 3.0, 0.01, false), new("control", 3.0, 0.1, false, HeldOut: true)], theta => [theta[0], theta[0]], new FitSettings());
        Assert.True(consistent.Accepted, string.Join(" ; ", consistent.Violations));
    }

    [Fact(DisplayName = "calage : zéro itération donne les sensibilités sans rien ajuster")]
    public void Zero_iterations_report_sensitivities_without_adjusting()
    {
        (IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets) = Problem();
        FitResult result = PublicFitSolver.Solve(parameters, targets, Model, new FitSettings { MaxIterations = 0 });
        Assert.All(result.Parameters, p => Assert.Equal(p.Before, p.After));
        Assert.Equal(parameters.Count, result.Sensitivity.Count);
        Assert.Equal(targets.Count, result.Sensitivity[0].Count);
        Assert.NotEqual(0.0, result.Sensitivity[0][0]);
        Assert.Equal(0.0, result.Sensitivity[2][0]);
    }

    [Fact(DisplayName = "calage : une mesure en escalier ne trompe pas le jacobien (différences centrées à pas large)")]
    public void Staircase_measure_does_not_blind_the_jacobian()
    {
        FitParameter[] parameters = [new("a", 1.0, 0.0, 5.0, 1.0)];
        FitTarget[] targets = [new("t", 2.0, 0.05, false)];
        FitResult result = PublicFitSolver.Solve(parameters, targets, theta => [Math.Round(theta[0] * 4.0) / 4.0], new FitSettings());
        Assert.True(result.Parameters[0].Identifiable);
        Assert.InRange(result.Parameters[0].After, 1.85, 2.15);
        Assert.InRange(result.Targets[0].ZAfter, 0.0, 0.5);
    }

    [Fact(DisplayName = "calage : le jacobien du point de départ est évalué une seule fois")]
    public void Start_point_jacobian_is_computed_once()
    {
        (IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets) = Problem();
        FitResult result = PublicFitSolver.Solve(parameters, targets, Model, new FitSettings { MaxIterations = 0 });
        Assert.Equal(1 + 2 * parameters.Count, result.Evaluations);
    }

    [Fact(DisplayName = "calage : la masse de la voiture sans pilote ni carburant est mesurable (IndyCar : châssis et ballast)")]
    public void Car_mass_without_driver_and_fuel_is_a_measure()
    {
        Assert.Null(PublicFitMeasures.Validate("mass.carWithoutDriverFuelKg"));
        var configuration = RacingGame.Physics.Configuration.VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest("indycar_2026_road")).Physics;
        double[] values = PublicFitMeasures.Evaluate(configuration, ["mass.carWithoutDriverFuelKg", "mass.totalKg"], new Dictionary<string, RacingGame.Session.StageSetup>());
        Assert.Equal(809.6624 + 3.9146, values[0], 2);
        Assert.Equal(values[0] + 80.0 + 27.662, values[1], 2);
    }

    [Fact(DisplayName = "calage : fils par défaut au plus 4, valeur du fichier ou de la ligne de commande prioritaire")]
    public void Default_threads_are_capped_and_overridable()
    {
        string json = "{\"vehicle\":\"v\",\"parameters\":[{\"id\":\"p\",\"paths\":[\"p\"],\"initial\":1,\"min\":0,\"max\":2,\"sigma\":1,\"source\":\"estimation\"}],"
            + "\"targets\":[{\"id\":\"t\",\"measure\":\"mass.totalKg\",\"value\":1,\"sigma\":1,\"kind\":\"estimate\",\"heldOut\":true,\"source\":\"x\"}]%S}";
        Assert.InRange(PublicFitProblem.Parse(json.Replace("%S", "")).Settings.Threads, 1, 4);
        Assert.Equal(2, PublicFitProblem.Parse(json.Replace("%S", ",\"settings\":{\"threads\":2}")).Settings.Threads);
        Assert.Equal(3, PublicFitProblem.Parse(json.Replace("%S", ",\"settings\":{\"threads\":2}"), threads: 3).Settings.Threads);
        PublicFitProblem parsed = PublicFitProblem.Parse(json.Replace("%S", ",\"settings\":{\"maxIterations\":0}"));
        Assert.Equal(0, parsed.Settings.MaxIterations);
        Assert.True(parsed.Targets[0].HeldOut);
    }

    [Fact(DisplayName = "calage : le rapport nomme les paramètres figés, les cibles de contrôle et les sensibilités")]
    public void Report_names_frozen_parameters_and_control_targets()
    {
        string json = "{\"vehicle\":\"v\",\"parameters\":[{\"id\":\"a\",\"paths\":[\"a\"],\"initial\":1,\"min\":0,\"max\":5,\"sigma\":10,\"source\":\"estimation\"},{\"id\":\"c\",\"paths\":[\"c\"],\"initial\":7,\"min\":0,\"max\":20,\"sigma\":3,\"source\":\"estimation\"}],"
            + "\"targets\":[{\"id\":\"t\",\"measure\":\"mass.totalKg\",\"value\":3,\"sigma\":0.01,\"kind\":\"estimate\",\"source\":\"x\"},{\"id\":\"k\",\"measure\":\"mass.totalKg\",\"value\":3,\"sigma\":0.1,\"kind\":\"estimate\",\"heldOut\":true,\"source\":\"x\"}]}";
        PublicFitProblem problem = PublicFitProblem.Parse(json);
        FitResult result = PublicFitSolver.Solve(problem.SolverParameters(), problem.SolverTargets(), theta => [theta[0], theta[0]], problem.Settings);
        string text = PublicFitReport.Text(problem, result);
        Assert.Contains("FIGÉ", text, StringComparison.Ordinal);
        Assert.Contains("CONTRÔLE hors calage", text, StringComparison.Ordinal);
        Assert.Contains("Sensibilités", text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "calage : le manifeste est édité en texte, mise en forme et autres clés intactes, jokers étendus")]
    public void Manifest_is_patched_textually()
    {
        string json = "{\n  \"physics\": {\n    \"mass\": 1160,   \"curve\": [[1000, 200.5], [2000, 300]],\n    \"efficiency\": 0.95\n  }\n}\n";
        PublicFitParameterDef[] definitions =
        [
            new("mass", "set", ["physics/mass"], 1160, 1000, 1300, 30, "estimation", ""),
            new("torque", "scale", ["physics/curve/*/1"], 1.0, 0.9, 1.1, 0.03, "estimation", ""),
        ];
        PublicFitManifest manifest = new(Encoding.UTF8.GetBytes(json), definitions);
        Assert.Equal(2, manifest.SlotsOf(1).Count);
        string patched = Encoding.UTF8.GetString(manifest.Build([1200.0, 1.1]));
        Assert.Contains("\"mass\": 1200,   \"curve\"", patched, StringComparison.Ordinal);
        Assert.Contains("\"efficiency\": 0.95\n", patched, StringComparison.Ordinal);
        Assert.Contains("[1000, 220.5", patched, StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => new PublicFitManifest(Encoding.UTF8.GetBytes(json),
            [new PublicFitParameterDef("x", "set", ["physics/mass"], 1100, 1000, 1300, 30, "estimation", "")]));
        Assert.Throws<InvalidDataException>(() => new PublicFitManifest(Encoding.UTF8.GetBytes(json),
            [new PublicFitParameterDef("x", "set", ["physics/absent"], 1, 0, 2, 1, "estimation", "")]));
    }

    [Fact(DisplayName = "calage : les fichiers livrés sont lisibles, ont des mesures du catalogue, des sources et des chemins existants à la valeur du manifeste")]
    public void Shipped_input_files_match_the_manifests()
    {
        Assert.Equal(Shipped.Order(StringComparer.Ordinal), PublicFitProblem.VehiclesWithInput());
        foreach (string vehicle in Shipped)
        {
            PublicFitProblem problem = PublicFitProblem.Parse(File.ReadAllText(PublicFitProblem.InputPath(vehicle + ".json")));
            Assert.Equal(vehicle, problem.Vehicle);
            Assert.All(problem.Targets, t => Assert.Null(PublicFitMeasures.Validate(t.Measure)));
            Assert.All(problem.Targets.Where(t => t.Kind != "estimate"), t => Assert.True(t.Source.Length >= 10, $"{vehicle} {t.Id} : source"));
            Assert.Contains(problem.Targets, t => t.Kind == "sourced" || vehicle == "indycar_2026_road");
            Assert.Contains(problem.Targets, t => t.HeldOut);
            Assert.Contains(problem.Targets, t => !t.HeldOut);
            Assert.All(problem.Targets.Where(t => t.Kind != "estimate"), t => Assert.True(t.Source.Contains("https://", StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(t.Source, @"20\d\d-\d\d-\d\d"),
                $"{vehicle} {t.Id} : URL et date de consultation"));
            Assert.All(problem.Targets.Where(t => PublicFitMeasures.StageOf(t.Measure) is not null), t => Assert.True(t.Sigma >= 0.03 * t.Value * 0.99, $"{vehicle} {t.Id} : σ d'au moins 3 % du chrono (conditions de course inconnues)"));
            Assert.All(problem.Parameters, p => Assert.True(p.Min < p.Max && p.Min <= p.Initial && p.Initial <= p.Max && p.Source.Length > 0));
            _ = new PublicFitManifest(File.ReadAllBytes(Path.Combine(TestPaths.Vehicles, vehicle, "vehicle.json")), problem.Parameters);
        }
    }
}
