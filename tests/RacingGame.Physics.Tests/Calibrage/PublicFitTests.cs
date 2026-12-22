using System.Text;
using RacingGame.Harness;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Calage sur données publiques (<c>--fit-public</c>) : problème synthétique à solution connue, paramètre non identifiable, déterminisme, garde-fous et fichiers livrés. Aucune simulation.</summary>
public sealed class PublicFitTests
{
    private static readonly string[] Shipped = ["2024_porsche_992_gt3_r", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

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

    [Fact(DisplayName = "calage : la solution reste dans les bornes physiques")]
    public void Solution_stays_inside_bounds()
    {
        FitParameter[] parameters = [new("a", 1.0, 0.0, 1.5, 10.0)];
        FitTarget[] targets = [new("t", 4.0, 0.01, false)];
        FitResult result = PublicFitSolver.Solve(parameters, targets, theta => [theta[0]], new FitSettings());
        Assert.InRange(result.Parameters[0].After, 0.0, 1.5);
        Assert.Equal("max", result.Parameters[0].Bound);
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
            Assert.Contains(problem.Targets, t => t.Kind == "sourced");
            _ = new PublicFitManifest(File.ReadAllBytes(Path.Combine(TestPaths.Vehicles, vehicle, "vehicle.json")), problem.Parameters);
        }
    }
}
