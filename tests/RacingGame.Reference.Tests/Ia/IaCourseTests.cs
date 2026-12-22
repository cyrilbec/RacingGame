using RacingGame.Harness;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>
/// Scénarios C1 à C5 de la perception (<c>docs/plans/142-ia-perception/contrat-scenarios.md</c>) et R1 à R8 de la course (<c>docs/plans/144-ia-course/contrat-course.md</c>, § 7).
/// Un seuil non fixé (<c>null</c>) n'est pas jugé : le scénario publie ses mesures et ne vérifie que les invariants sûrs (aucun calcul non fini, déterminisme, peloton qui va au bout).
/// </summary>
public sealed class IaCourseTests
{
    /// <summary>
    /// SEUILS À FIXER PAR LA MESURE. Aucun n'est validé : <c>null</c> = non fixé, le test ne vérifie alors que les invariants. Les fixer d'après
    /// <c>--ai-race-report</c> (formules du contrat-scenarios.md, § 3), puis ne plus les toucher.
    /// </summary>
    private static class Thresholds
    {
        /// <summary>C1 : épisodes de contact au plus, pertes au plus. Fixés par la formule du § 3 : max(1, min(4, ⌈R5/3⌉)) et 0 ou 1.</summary>
        public static readonly int? C1MaxContactEpisodes = null, C1MaxLosses = null;
        /// <summary>C1 : rythme de la grille au plus <c>P_max</c> × <c>T_seul</c>. Seule valeur fixée par le contrat.</summary>
        public const double C1PaceMax = 1.05;
        /// <summary>C2 et R6 : épisodes dans la fenêtre au plus, pour chaque graine ; <c>Stopped</c> et <c>Losses</c> doivent valoir 0 une fois les seuils fixés.</summary>
        public static readonly int? C2MaxEpisodesInWindow = null;
        /// <summary>C2 et R6 : exiger 0 voiture immobilisée et 0 perte (le contrat) ; faux tant que la mesure de référence n'est pas faite.</summary>
        public static readonly bool C2RequireNoStopNoLoss = false;
        /// <summary>C3 : contacts de l'humain avec perception, sans latence (contrat : 0), et à 100 ms de plus que sans latence (contrat : +1).</summary>
        public static readonly int? C3MaxContactsNoLatency = null, C3MaxExtraContactsAt100Ms = null;
        /// <summary>C5 : empreinte SHA-256 des poses mesurée sur le code du plan 141 (prompt 01) ; nulle tant qu'elle n'est pas mesurée.</summary>
        public static readonly string? C5ReferenceFingerprint = null;
        /// <summary>R1 : dépassements au moins, en moins de tours que <see cref="R1MaxLaps"/> (contrat : 3), contacts au plus.</summary>
        public static readonly int? R1MinPasses = null, R1MaxContactEpisodes = null;
        public static readonly double? R1MaxLaps = null;
        /// <summary>R2 : épisodes de contact au plus.</summary>
        public static readonly int? R2MaxContactEpisodes = null;
        /// <summary>R3 : allers-retours au plus par épisode de défense (contrat : 1 par ligne droite).</summary>
        public static readonly int? R3MaxSwingsPerEpisode = null;
        /// <summary>R4 : attente au plus derrière la voiture lente, en secondes (contrat : moins d'un tour) ; passages d'un tour au moins.</summary>
        public static readonly double? R4MaxHoldSeconds = null;
        public static readonly int? R4MinLappingPasses = null;
        /// <summary>R5 : dépassements au plus dans la zone jaune (contrat : 0) ; épisodes de contact au plus depuis l'arrêt.</summary>
        public static readonly int? R5MaxOvertakesInZone = null, R5MaxEpisodesAfterStop = null;
        /// <summary>R7 : épisodes de contact au plus dans les 30 s qui suivent la sortie (contrat : 0).</summary>
        public static readonly int? R7MaxEpisodesAfter = null;
    }

    private static readonly IaCourseScenarios Scenarios = new(TestPaths.Content);
    private static readonly object Gate = new();

    /// <summary>Un chiffre de scénario : à la console et dans <c>artifacts/ia-course-tests/mesures.txt</c> (la console d'un test réussi n'est pas affichée).</summary>
    private static void Publish(IaCourseScenarios.Outcome outcome)
    {
        string text = outcome + "\n" + string.Join("\n", outcome.Lines.Select(l => "  " + l));
        Console.WriteLine(text);
        string directory = Path.Combine(TestPaths.Repository, "artifacts", "ia-course-tests");
        Directory.CreateDirectory(directory);
        lock (Gate) File.AppendAllText(Path.Combine(directory, "mesures.txt"), text + "\n");
    }

    private static void Check(IaCourseScenarios.Outcome outcome, params (bool Ok, string Message)[] judged)
    {
        Publish(outcome);
        List<string> failures = [.. outcome.Violations, .. judged.Where(j => !j.Ok).Select(j => j.Message)];
        Assert.True(failures.Count == 0, outcome + "\n" + string.Join("\n", failures));
    }

    private static (bool, string) AtMost(string name, double value, double? limit) => (limit is null || value <= limit, $"{name} = {value} au-delà de {limit}");
    private static (bool, string) AtLeast(string name, double value, double? limit) => (limit is null || value >= limit, $"{name} = {value} en deçà de {limit}");

    [Fact(DisplayName = "IA course C1 : 16 IA et le joueur, 5 tours, toutes finissent, contacts, pertes et rythme")]
    public void CourseSeizeIa()
    {
        double solo = Scenarios.SoloLapSeconds();
        IaCourseScenarios.Outcome outcome = Scenarios.CourseSeizeIa(5, 1, solo);
        Check(outcome,
            (outcome["Finishers"] == outcome["Cars"], $"{outcome["Finishers"]} voiture(s) sur {outcome["Cars"]} ont fini"),
            AtMost("ContactEpisodes", outcome["ContactEpisodes"], Thresholds.C1MaxContactEpisodes),
            AtMost("Losses", outcome["Losses"], Thresholds.C1MaxLosses),
            // Le rythme n'est jugé qu'avec les autres seuils de C1 : tant qu'ils sont à fixer, la mesure est publiée seulement.
            Thresholds.C1MaxContactEpisodes is null ? (true, "") : AtMost("LapMedian / T_seul", outcome["LapRatio"], Thresholds.C1PaceMax));
    }

    [Fact(DisplayName = "IA course C2 et R6 : premier virage de la grille de 16, graines 1 à 4")]
    public void PremierVirage()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.PremierVirage([1UL, 2UL, 3UL, 4UL]);
        Check(outcome,
            AtMost("MaxEpisodesInWindow", outcome["MaxEpisodesInWindow"], Thresholds.C2MaxEpisodesInWindow),
            (!Thresholds.C2RequireNoStopNoLoss || (outcome["MaxStopped"] == 0 && outcome["MaxLosses"] == 0), $"immobilisées {outcome["MaxStopped"]}, pertes {outcome["MaxLosses"]}"));
    }

    [Fact(DisplayName = "IA course C3 : humain à 100 ms de latence parmi 8 IA")]
    public void HumainCentMs()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.HumainCentMs();
        Check(outcome,
            AtMost("ContactsNoLatency", outcome["ContactsNoLatency"], Thresholds.C3MaxContactsNoLatency),
            Thresholds.C3MaxExtraContactsAt100Ms is { } extra ? AtMost("ContactsLatency100", outcome["ContactsLatency100"], outcome["ContactsNoLatency"] + extra) : (true, ""));
    }

    [Fact(DisplayName = "IA course C4 : même graine, même course (empreinte des poses et épisodes)")]
    public void MemeGraineCourse() => Check(Scenarios.MemeGraineCourse());

    [Fact(DisplayName = "IA course C5 : sans vue, aucune IA ne lit la vue ; empreinte des poses de l'ovale")]
    public void SansVueIdentique()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.SansVueIdentique();
        string fingerprint = outcome.Runs[0].Fingerprint;
        Check(outcome, (Thresholds.C5ReferenceFingerprint is null || fingerprint == Thresholds.C5ReferenceFingerprint, $"empreinte {fingerprint} au lieu de {Thresholds.C5ReferenceFingerprint}"));
    }

    [Fact(DisplayName = "IA course R1 : dépassement d'une voiture à 95 % du rythme")]
    public void Depassement()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.Depassement();
        Check(outcome,
            AtLeast("Passes", outcome["Passes"], Thresholds.R1MinPasses),
            (Thresholds.R1MaxLaps is null || outcome["FirstPassLaps"] <= Thresholds.R1MaxLaps, $"premier dépassement après {outcome["FirstPassLaps"]} tour(s)"),
            AtMost("ContactEpisodes", outcome["ContactEpisodes"], Thresholds.R1MaxContactEpisodes));
    }

    [Fact(DisplayName = "IA course R2 : deux voitures de même rythme côte à côte")]
    public void CoteACote()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.CoteACote();
        Check(outcome, AtMost("ContactEpisodes", outcome["ContactEpisodes"], Thresholds.R2MaxContactEpisodes));
    }

    [Fact(DisplayName = "IA course R3 : défense, un seul changement de ligne par épisode")]
    public void Defense()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.Defense();
        Check(outcome, AtMost("MaxSwingsPerEpisode", outcome["MaxSwingsPerEpisode"], Thresholds.R3MaxSwingsPerEpisode));
    }

    [Fact(DisplayName = "IA course R4 : drapeau bleu, le retardataire cède")]
    public void DrapeauBleu()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.DrapeauBleu();
        Check(outcome,
            AtLeast("LappingPasses", outcome["LappingPasses"], Thresholds.R4MinLappingPasses),
            (Thresholds.R4MaxHoldSeconds is null || double.IsNaN(outcome["MaxHoldSeconds"]) || outcome["MaxHoldSeconds"] <= Thresholds.R4MaxHoldSeconds, $"attente {outcome["MaxHoldSeconds"]} s"));
    }

    [Fact(DisplayName = "IA course R5 : drapeau jaune, aucun dépassement dans la zone")]
    public void DrapeauJaune()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.DrapeauJaune();
        Check(outcome,
            AtMost("OvertakesInZone", outcome["OvertakesInZone"], Thresholds.R5MaxOvertakesInZone),
            AtMost("EpisodesAfterStop", outcome["EpisodesAfterStop"], Thresholds.R5MaxEpisodesAfterStop));
    }

    [Fact(DisplayName = "IA course R7 : retour en piste sans contact")]
    public void RetourEnPiste()
    {
        IaCourseScenarios.Outcome outcome = Scenarios.RetourEnPiste();
        Check(outcome, AtMost("EpisodesAfter30s", outcome["EpisodesAfter30s"], Thresholds.R7MaxEpisodesAfter));
    }

    [Fact(DisplayName = "IA course R8 : même graine, même course")]
    public void MemeCourse() => Check(Scenarios.MemeCourse());
}
