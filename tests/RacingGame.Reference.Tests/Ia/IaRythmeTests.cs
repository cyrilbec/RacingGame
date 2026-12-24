using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Scénarios S1 à S6 du rythme des IA (plan 141, contrat-scenarios.md). S3 et S6 dépendent du style branché au prompt 05.</summary>
public sealed class IaRythmeTests
{
    internal static readonly Lazy<IaRythmeScenarios> Scenarios = new(() => IaRythmeScenarios.Load(TestPaths.Content));

    private static string Describe(StintRun run) =>
        $"[{string.Join("; ", run.LapSeconds.Select(t => t.ToString("F3")))}] perdu={run.Lost} ({run.LossReason}, nœud {run.LostAtNode})";

    /// <summary>Résultats de S1, mémorisés pour S2 (le relais de 8 emplacements dure plusieurs minutes).</summary>
    private static readonly Lazy<double[]> NiveauCentBest = new(() =>
    {
        IaRythmeScenarios s = Scenarios.Value;
        double[] best = new double[8];
        Parallel.For(0, 8, slot =>
        {
            StintRun run = s.Stint(DriverPersonality.Draw(1, slot), slot, 100, 1, 3);
            best[slot] = run.Lost || run.LapSeconds.Count < 3 ? double.NaN : run.LapSeconds.Min();
            if (run.Lost) throw new Xunit.Sdk.XunitException($"S1 emplacement {slot} : relais perdu {Describe(run)}");
        });
        return best;
    });

    [Fact(DisplayName = "IA rythme S1 : huit emplacements au niveau 100 bouclent à 1,010 × le tour de référence")]
    public void NiveauCent()
    {
        double limit = 1.010 * Scenarios.Value.ReferenceLapSeconds;
        double[] best = NiveauCentBest.Value;
        for (int slot = 0; slot < best.Length; slot++)
            Assert.True(best[slot] <= limit, $"emplacement {slot} : {best[slot]:F3} s > {limit:F3} s (T_ref {Scenarios.Value.ReferenceLapSeconds:F3} s)");
    }

    [Fact(DisplayName = "IA rythme S2 : les meilleurs tours des huit emplacements s'étalent d'au moins 0,3 %")]
    public void Etalement()
    {
        double[] best = NiveauCentBest.Value;
        double spread = (best.Max() - best.Min()) / best.Min();
        Assert.True(spread >= .003, $"étalement {spread:P3} ; meilleurs tours [{string.Join("; ", best.Select(t => t.ToString("F3")))}]");
    }

    [Fact(DisplayName = "IA rythme S3 : les niveaux 50, 80 et 100 sont ordonnés et à l'écart visé (±0,5 %)")]
    public void OrdreDesNiveaux()
    {
        IaRythmeScenarios s = Scenarios.Value;
        double[] best = new double[3];
        int[] levels = [50, 80, 100];
        Parallel.For(0, 3, i =>
        {
            StintRun run = s.Stint(DriverPersonality.Neutral, 0, levels[i], 1, 2);
            Assert.False(run.Lost, $"niveau {levels[i]} : {Describe(run)}");
            best[i] = run.LapSeconds.Min();
        });
        string chiffres = $"T50 {best[0]:F3} ; T80 {best[1]:F3} ; T100 {best[2]:F3}";
        Console.WriteLine($"IA S3 : {chiffres} ; écarts {best[0] / best[2] - 1:F4} et {best[1] / best[2] - 1:F4}");
        Assert.True(best[0] > best[1] && best[1] > best[2], chiffres);
        Assert.InRange(best[0] / best[2] - 1, AiLevel.GapOf(50) - .005, AiLevel.GapOf(50) + .005);
        Assert.InRange(best[1] / best[2] - 1, AiLevel.GapOf(80) - .005, AiLevel.GapOf(80) + .005);
    }

    [Fact(DisplayName = "IA rythme S8 : sous la pluie, l'IA liée à l'eau ne perd pas son relais et tourne à plus de 1,02 × le sec")]
    public void Pluie()
    {
        IaRythmeScenarios s = Scenarios.Value;
        StintRun[] runs = new StintRun[2];
        Parallel.For(0, 2, i => runs[i] = i == 0 ? s.Stint(DriverPersonality.Neutral, 0, 100, 1, 2) : s.WetStint(DriverPersonality.Neutral, 0, 100, 1, 3));
        Assert.False(runs[0].Lost, $"sec : {Describe(runs[0])}");
        Assert.False(runs[1].Lost, $"pluie : {Describe(runs[1])}");
        double dry = runs[0].LapSeconds.Min(), wet = runs[1].LapSeconds.Min();
        Console.WriteLine($"IA S8 : sec {dry:F3} s ; pluie {wet:F3} s ({wet / dry:F4} x) ; {Describe(runs[1])}");
        Assert.True(wet > 1.02 * dry, $"pluie {wet:F3} s <= 1,02 x sec {dry:F3} s");
    }

    [Fact(DisplayName = "IA rythme S4 : dix tours au niveau 100 avec 3 % d'erreurs, sans relais perdu")]
    public void DixTours()
    {
        DriverPersonality drawn = DriverPersonality.Draw(1, 3);
        StintRun run = Scenarios.Value.Stint(drawn with { MistakeRate = .03f }, 3, 100, 1, 10);
        Assert.False(run.Lost, Describe(run));
        Assert.Equal(10, run.LapSeconds.Count);
        Console.WriteLine($"IA S4 : {run.LimitExcessLaps} tour(s) hors limites sur 10 ; {Describe(run)}");
    }

    [Fact(DisplayName = "IA rythme S5 : même graine, mêmes temps au bit près ; une autre graine tire une autre personnalité")]
    public void MemeGraine()
    {
        IaRythmeScenarios s = Scenarios.Value;
        StintRun[] runs = new StintRun[2];
        Parallel.For(0, 2, i => runs[i] = s.Stint(DriverPersonality.Draw(1, 2), 2, 100, 1, 2));
        Assert.False(runs[0].Lost, Describe(runs[0]));
        Assert.Equal(runs[0].LapSeconds, runs[1].LapSeconds);
        Assert.NotEqual(DriverPersonality.Draw(1, 2), DriverPersonality.Draw(2, 2));
    }
}

/// <summary>S6, hors collection du reste : l'allocation se mesure sans autre test en parallèle.</summary>
[Collection("Allocations")]
public sealed class IaRythmeAllocationTests
{
    [Fact(DisplayName = "IA rythme S6 : 30 s de GetCommand avec un style n'allouent rien")]
    public void ZeroAllocation()
    {
        long bytes = IaRythmeTests.Scenarios.Value.MeasureGetCommandAllocations(DriverPersonality.Draw(1, 1), 1, 100, 1, 30f);
        Assert.True(bytes == 0, $"{bytes} octets alloués en 30 s simulées");
    }
}
