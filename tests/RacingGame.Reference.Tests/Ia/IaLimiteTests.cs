using RacingGame.Harness;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Scénarios H1 à H6 du pilote à la limite hors de sa ligne (plan 143, prompt 05, contrat-scenarios.md). Seuils intouchables.</summary>
public sealed class IaLimiteTests
{
    private static readonly Dictionary<(string, string), IaLimiteScenarios> Loaded = [];

    private static IaLimiteScenarios Scenario(string stage, string vehicle)
    {
        lock (Loaded)
        {
            if (!Loaded.TryGetValue((stage, vehicle), out IaLimiteScenarios? scenario))
                Loaded[(stage, vehicle)] = scenario = IaLimiteScenarios.Load(TestPaths.Content, stage, vehicle);
            return scenario;
        }
    }

    private static string Show(IEnumerable<IaLimiteScenarios.Trial> trials) => "\n" + string.Join("\n", trials.Select(t => t.ToString()));

    private static readonly Dictionary<string, IReadOnlyList<IaLimiteScenarios.Trial>> Memo = [];

    /// <summary>Résultats d'un scénario, mémorisés : H5 relit ceux de H3 et H4.</summary>
    private static IReadOnlyList<IaLimiteScenarios.Trial> Results(string key, Func<IReadOnlyList<IaLimiteScenarios.Trial>> run)
    {
        lock (Memo)
        {
            if (!Memo.TryGetValue(key, out IReadOnlyList<IaLimiteScenarios.Trial>? results)) Memo[key] = results = run();
            return results;
        }
    }

    private static IReadOnlyList<IaLimiteScenarios.Trial> Both(string key, Func<IaLimiteScenarios, IReadOnlyList<IaLimiteScenarios.Trial>> run) =>
        Results(key, () => [.. IaLimiteScenarios.Couples.SelectMany(c => run(Scenario(c.Stage, c.Vehicle)).Select(t => t with { Name = $"{c.Stage} {t.Name}" }))]);

    [Fact(DisplayName = "IA limite H1 : départ de grille, aucune perte ni mur, ligne rejointe en 200 m")]
    public void DepartGrille()
    {
        IReadOnlyList<IaLimiteScenarios.Trial> trials = Both("H1", s => s.DepartGrille());
        Assert.True(trials.All(t => !t.Lost && t.Contacts == 0 && t.Joined && t.JoinMeters <= 200 && t.LapClosed), Show(trials));
    }

    [Fact(DisplayName = "IA limite H2 : départ décalé de 4 m depuis huit stations, ligne rejointe en 200 m, tour bouclé")]
    public void DepartDecale()
    {
        IReadOnlyList<IaLimiteScenarios.Trial> trials = Both("H2", s => s.DepartDecale());
        Assert.True(trials.All(t => !t.Lost && t.Joined && t.JoinMeters <= 200 && t.LapClosed), Show(trials));
    }

    [Fact(DisplayName = "IA limite H3 : à contre-sens, ligne rejointe en 40 s")]
    public void ContreSens()
    {
        IReadOnlyList<IaLimiteScenarios.Trial> trials = Both("H3", s => s.ContreSens());
        Assert.True(trials.All(t => t.Joined && t.JoinSeconds <= 40), Show(trials));
    }

    [Fact(DisplayName = "IA limite H4 : IndyCar nez au mur, ligne rejointe en 40 s")]
    public void NezAuMur()
    {
        IReadOnlyList<IaLimiteScenarios.Trial> trials = Results("H4", () => Scenario("long_beach", "indycar_2026_road").NezAuMur());
        Assert.True(trials.All(t => t.Joined && t.JoinSeconds <= 40), Show(trials));
    }

    [Fact(DisplayName = "IA limite H5 : jamais plus de 3 reculs par essai de H3 et H4")]
    public void SansBoucle()
    {
        IReadOnlyList<IaLimiteScenarios.Trial> trials = [.. Both("H3", s => s.ContreSens()), .. Results("H4", () => Scenario("long_beach", "indycar_2026_road").NezAuMur())];
        Assert.True(trials.All(t => t.Recoveries <= 3), Show(trials));
    }

    [Fact(DisplayName = "IA limite H6 : décalage et plafond imposés, écart au chemin décalé de 1,5 m au plus, vitesse sous le plafond")]
    public void Consignes()
    {
        IaLimiteScenarios.SetpointRun run = Scenario("sebring", "porsche_992_gt3_cup").Consignes();
        Assert.True(run.Finished && !run.Lost && run.MaxPathErrorMeters <= 1.5 && run.MaxSpeedAfterBrakingMps <= 31, run.ToString());
    }

    [Fact(DisplayName = "IA limite : les quatre voitures atteignent la fenêtre des pneus avant D_f, à 20 °C sans couvertures")]
    public void PneusFroids()
    {
        string[] cars = ["porsche_992_gt3_cup", "indycar_2026_road", "2024_porsche_992_gt3_r", "mercedes_amg_gt3"];
        double[] meters = new double[cars.Length];
        Parallel.For(0, cars.Length, i => meters[i] = IaLimiteScenarios.WarmUpDistance(TestPaths.Content, "sebring", cars[i], new RacingGame.AI.Limit.LimitUse(.8f, .6f, 1f, .6f), 900f, true));
        Assert.True(meters.All(m => m is > 0 and <= RacingGame.AI.Limit.LimitControl.ColdTireMeters), $"[{string.Join("; ", meters.Select(m => m.ToString("F0")))}] m pour D_f = {RacingGame.AI.Limit.LimitControl.ColdTireMeters:F0} m");
    }
}
