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

    /// <summary>Un chiffre de scénario : à la console et dans <c>artifacts/ia-limite-tests/mesures.txt</c> (la console d'un test réussi n'est pas affichée).</summary>
    private static void Note(string line)
    {
        Console.WriteLine(line);
        string directory = Path.Combine(TestPaths.Repository, "artifacts", "ia-limite-tests");
        Directory.CreateDirectory(directory);
        lock (Memo) File.AppendAllText(Path.Combine(directory, "mesures.txt"), line + "\n");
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

    // ---- Rythme et intégration (prompt 06) : pilotes fabriqués par AiRoster ----

    private static string Show(IEnumerable<IaLimiteScenarios.RosterStint> stints) => "\n" + string.Join("\n", stints.Select(t => t.ToString()));

    [Fact(DisplayName = "IA limite L1 : huit emplacements au niveau 100 par AiRoster, aucune perte, meilleur tour à 1,010 × T_ref")]
    public void RosterNiveauCent()
    {
        IaLimiteScenarios s = Scenario("sebring", "porsche_992_gt3_cup");
        IaLimiteScenarios.RosterStint[] stints = s.NiveauCent();
        double limit = 1.010 * s.ReferenceLapSeconds;
        Note($"IA L1 : T_ref {s.ReferenceLapSeconds:F3} s, limite {limit:F3} s, meilleurs tours [{string.Join("; ", stints.Select(t => t.Best.ToString("F3")))}]");
        Assert.Empty(s.Warnings);
        Assert.True(stints.All(t => !t.Lost && t.Run.LapSeconds.Count == 3 && t.Best <= limit), $"T_ref {s.ReferenceLapSeconds:F3} s, limite {limit:F3} s" + Show(stints));
    }

    [Fact(DisplayName = "IA limite L2 : niveaux 50, 80 et 100 ordonnés, écart à T100 égal à l'écart visé à ±0,005")]
    public void RosterOrdreDesNiveaux()
    {
        foreach ((string stage, string vehicle) in IaLimiteScenarios.Couples)
        {
            IaLimiteScenarios s = Scenario(stage, vehicle);
            IaLimiteScenarios.RosterStint[] stints = s.OrdreDesNiveaux();
            Assert.True(stints.All(t => !t.Lost && t.Run.LapSeconds.Count == 2), $"{stage}" + Show(stints));
            double t50 = stints[0].Best, t80 = stints[1].Best, t100 = stints[2].Best;
            string numbers = $"{stage} : T50 {t50:F3} ; T80 {t80:F3} ; T100 {t100:F3} ; écarts {t50 / t100 - 1:F4} (visé {RacingGame.AI.AiLevel.GapOf(50):F4}) et {t80 / t100 - 1:F4} (visé {RacingGame.AI.AiLevel.GapOf(80):F4})";
            Note("IA L2 : " + numbers);
            Assert.True(t50 > t80 && t80 > t100, numbers);
            Assert.InRange(t50 / t100 - 1, RacingGame.AI.AiLevel.GapOf(50) - .005, RacingGame.AI.AiLevel.GapOf(50) + .005);
            Assert.InRange(t80 / t100 - 1, RacingGame.AI.AiLevel.GapOf(80) - .005, RacingGame.AI.AiLevel.GapOf(80) + .005);
        }
    }

    [Fact(DisplayName = "IA limite L3 : dix tours avec 3 % d'erreurs au niveau 100, ni perte, ni mur, ni sortie")]
    public void RosterDixTours()
    {
        foreach ((string stage, string vehicle) in IaLimiteScenarios.Couples)
        {
            IaLimiteScenarios.RosterStint stint = Scenario(stage, vehicle).DixTours();
            Note($"IA L3 : {stage} {stint}");
            Assert.True(!stint.Lost && stint.Run.LapSeconds.Count == 10 && stint.Contacts == 0 && stint.Offences == 0, $"{stage} {stint}");
        }
    }

    [Fact(DisplayName = "IA limite L4 : même graine, mêmes temps au bit près")]
    public void RosterMemeGraine()
    {
        IaLimiteScenarios.RosterStint[] stints = Scenario("sebring", "porsche_992_gt3_cup").MemeGraine();
        Assert.True(stints.All(t => !t.Lost && t.Run.LapSeconds.Count == 2), Show(stints));
        Assert.Equal(stints[0].Run.LapSeconds, stints[1].Run.LapSeconds);
    }

    [Fact(DisplayName = "IA limite L6 : le pilote historique de AiRoster est identique au bit à celui du plan 141 (spéciale ouverte, ligne de version 1)")]
    public void RosterHistoriqueIdentique()
    {
        foreach (bool open in new[] { true, false })
        {
            IaLimiteScenarios.HistoricalRun run = IaLimiteScenarios.HistoriqueIdentique(TestPaths.Content, open);
            Assert.True(run.Commands > 1000 && run.Identical, $"{(open ? "spéciale ouverte" : "ligne de version 1")} : {run.Commands} commandes, identiques={run.Identical}\n{string.Join("\n", run.Warnings)}");
        }
    }

    [Fact(DisplayName = "IA limite : l'IndyCar de la grille reçoit l'hybride du bloc (245 kJ) et tient le bouton de déploiement")]
    public void RosterHybride()
    {
        (float kilojoules, int boosted) = Scenario("long_beach", "indycar_2026_road").Hybrid();
        Assert.True(kilojoules == 245f && boosted > 0, $"{kilojoules} kJ, {boosted} stations avec déploiement");
    }

    [Fact(DisplayName = "IA limite : la ligne apprise périmée de l'IndyCar à Road Atlanta donne un avertissement et un repli, jamais une lecture silencieuse")]
    public void RosterFichierPerime()
    {
        string cache = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ia-perime-"));
        try
        {
            IaLimiteScenarios.CompositionRig rig = new(TestPaths.Content, "road_atlanta", "indycar_2026_road", cache);
            // Le contenu porte une ligne à jour depuis la régénération à la physique 22 : le fichier périmé se fabrique dans le cache.
            rig.MakeLineStale();
            RacingGame.AI.LearnedLine line = rig.ResolveHistorical(out RacingGame.Race.Server.LineOrigin origin);
            Assert.Equal(RacingGame.Race.Server.LineOrigin.Computed, origin);
            Assert.False(line.Learned);
            Assert.Contains(rig.Warnings, w => w.Contains("pas de ligne apprise à jour") && w.Contains("Stale") && w.Contains("--ai-lines --stage road_atlanta --vehicle indycar_2026_road"));
            RacingGame.Race.Server.LimitPlan? plan = rig.ResolveLimit();
            Assert.NotNull(plan);
            Assert.Equal(RacingGame.AI.Limit.LimitKind.Optimized, plan.Kind);
            Assert.Contains(rig.Warnings, w => w.Contains("--ai-limit --stage road_atlanta --vehicle indycar_2026_road"));
        }
        finally { try { Directory.Delete(cache, recursive: true); } catch (IOException) { } }
    }

    [Fact(DisplayName = "IA limite L8 : sous 50 mm/h, ni perte, ni mur, ni sortie, et un meilleur tour au-delà de 1,02 × le sec ; le pilote de la grille suit WetValidated")]
    public void Pluie()
    {
        IaLimiteScenarios.WetOutcome[] outcomes = new IaLimiteScenarios.WetOutcome[IaLimiteScenarios.Couples.Length];
        Parallel.For(0, outcomes.Length, i => outcomes[i] = Scenario(IaLimiteScenarios.Couples[i].Stage, IaLimiteScenarios.Couples[i].Vehicle).Pluie());
        string chiffres = "\n" + string.Join("\n", outcomes.Select((o, i) => $"{IaLimiteScenarios.Couples[i].Stage} : {o}"));
        Console.WriteLine("IA limite L8 :" + chiffres);
        Assert.True(outcomes.All(o => !o.Wet.Lost && o.Wet.Contacts == 0 && o.Wet.Offences == 0 && o.Wet.Run.LapSeconds.Count == 3), "perte, mur ou sortie sous la pluie" + chiffres);
        Assert.True(outcomes.All(o => o.Ratio > 1.02), "pluie à moins de 1,02 x le sec" + chiffres);
        Assert.True(outcomes.All(o => o.LimitDriver == o.WetValidated), "le pilote de la grille ne suit pas WetValidated" + chiffres);
    }

    [Fact(DisplayName = "IA limite : les pneus froids de chaque voiture rejoignent leur fenêtre avant D_f, ou se stabilisent sous elle ; μ_f ne dépasse pas l'adhérence mesurée de plus de 0,01")]
    public void PneusFroids()
    {
        string[] cars = ["porsche_992_gt3_cup", "indycar_2026_road", "2024_porsche_992_gt3_r", "mercedes_amg_gt3"];
        IReadOnlyList<IaLimiteScenarios.TireLap>[] settled = new IReadOnlyList<IaLimiteScenarios.TireLap>[cars.Length];
        double[] meters = new double[cars.Length];
        // Rythme du niveau 100 : le bloc livré pour les couples qui en ont un (Sebring, Long Beach), les parts de la grille ailleurs ; 20 °C, sans couvertures.
        Parallel.For(0, cars.Length * 2, n =>
        {
            int i = n / 2;
            if (n % 2 == 0)
            {
                (string stage, string vehicle) = IaLimiteScenarios.Couples.FirstOrDefault(c => c.Vehicle == cars[i]);
                settled[i] = stage is null
                    ? IaLimiteScenarios.TireSettle(TestPaths.Content, "sebring", cars[i], new RacingGame.AI.Limit.LimitUse(.9f, .7f, 1f, .7f), 20, 1f)
                    : IaLimiteScenarios.Load(TestPaths.Content, stage, vehicle).TireSettle(20, 1f);
            }
            else meters[i] = RacingGame.AI.Limit.ColdTirePlateau.Of(cars[i]) >= 1f
                ? IaLimiteScenarios.WarmUpDistance(TestPaths.Content, "sebring", cars[i], new RacingGame.AI.Limit.LimitUse(.8f, .6f, 1f, .6f), 900f, true) : 0;
        });
        string chiffres = string.Join("; ", cars.Select((c, i) => $"{c} : palier {RacingGame.AI.Limit.ColdTirePlateau.Of(c):F2}, adhérence stabilisée {settled[i][^1].Grip:F3} après {settled[i].Count} tours, fenêtre en {meters[i]:F0} m"));
        Console.WriteLine("IA limite pneus froids : " + chiffres);
        for (int i = 0; i < cars.Length; i++)
        {
            float plateau = RacingGame.AI.Limit.ColdTirePlateau.Of(cars[i]);
            Assert.True(settled[i][^1].Stable, $"{cars[i]} ne se stabilise pas sous {IaLimiteScenarios.StableDegrees} °C par tour. {chiffres}");
            Assert.True(plateau <= settled[i][^1].Grip + .01f, $"{cars[i]} : palier {plateau:F2} au-dessus de l'adhérence mesurée {settled[i][^1].Grip:F3}. {chiffres}");
            // Un palier d'un : les quatre pneus atteignent leur fenêtre avant D_f. Un palier plus bas : le pneu se stabilise à ce que le palier dit.
            if (plateau >= 1f) Assert.True(meters[i] is > 0 and <= RacingGame.AI.Limit.LimitControl.ColdTireMeters, $"{cars[i]} : fenêtre en {meters[i]:F0} m pour D_f = {RacingGame.AI.Limit.LimitControl.ColdTireMeters:F0} m. {chiffres}");
            else Assert.True(settled[i][^1].Grip <= 1f - .5f * (1f - plateau) && settled[i][^1].Grip >= plateau - .01f, $"{cars[i]} : stabilisé à {settled[i][^1].Grip:F3}, palier {plateau:F2}. {chiffres}");
        }
    }
}

/// <summary>L5, hors collection du reste : l'allocation se mesure sans autre test en parallèle.</summary>
[Collection("Allocations")]
public sealed class IaLimiteAllocationTests
{
    [Fact(DisplayName = "IA limite L5 : 30 s de GetCommand d'un pilote de AiRoster à cheval sur un changement de tour n'allouent rien")]
    public void ZeroAllocation()
    {
        long bytes = IaLimiteScenarios.Load(TestPaths.Content, "sebring", "porsche_992_gt3_cup").ZeroAllocation(30f, 15f);
        Assert.True(bytes == 0, $"{bytes} octets alloués en 30 s simulées");
    }

    [Fact(DisplayName = "IA limite L9 : 30 s de GetCommand du pilote à la limite sous la pluie, à cheval sur cinq relectures de l'eau, n'allouent rien")]
    public void PluieSansAllocation()
    {
        long bytes = IaLimiteScenarios.Load(TestPaths.Content, "sebring", "porsche_992_gt3_cup").ZeroAllocationWet(30f, 15f);
        Assert.True(bytes == 0, $"{bytes} octets alloués en 30 s simulées sous la pluie");
    }
}
