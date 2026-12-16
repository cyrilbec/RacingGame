using Xunit;

namespace RacingGame.Analyzers.Tests;

public sealed class ContractLogicAnalyzerTests
{
    private const string Contrat = "RacingGame.Host.Contract";
    private const string Liste = "contrat-utilitaires.txt";

    private static readonly ContractLogicAnalyzer Analyseur = new();

    private static void Verifier(string source, string liste, params (string Code, string Fragment)[] attendus) =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, Contrat, [source], [(Liste, liste)]), attendus);

    [Fact]
    public void RG1005_methode_a_corps_dans_le_contrat_casse() =>
        Verifier("namespace RacingGame.Host;\n\npublic static class RgLogique { public static int Double(int x) => x * 2; }\n", "",
            ("RG1005", "RacingGame.Host.RgLogique.Double(int)"));

    [Fact]
    public void RG1005_propriete_calculee_et_lambda_d_initialiseur_cassent() =>
        Verifier("namespace RacingGame.Host;\n\npublic sealed class RgCalcul\n{\n    public int Total => 1 + 2;\n    public System.Func<int> F = () => 3;\n}\n", "",
            ("RG1005", "RacingGame.Host.RgCalcul.Total"), ("RG1005", "F"));

    [Fact]
    public void RG1005_constructeur_qui_calcule_casse() =>
        Verifier("namespace RacingGame.Host;\n\npublic sealed class RgCtor { private readonly int _x; public RgCtor(int x) { _x = x * 2; } }\n", "",
            ("RG1005", "RacingGame.Host.RgCtor..ctor(int)"));

    [Fact]
    public void RG1005_donnees_pures_et_constructeur_d_affectation_passent() =>
        Verifier("namespace RacingGame.Host;\n\npublic sealed class RgDonnees\n{\n    public int A { get; set; }\n    public int B;\n"
            + "    public interface IRgPort { void Appeler(); }\n    public RgDonnees(int a) { A = a; B = a; }\n}\n"
            + "public readonly record struct RgPaire(int X, int Y);\n", "");

    [Fact]
    public void RG1005_type_utilitaire_liste_passe() =>
        Verifier("namespace RacingGame.Host;\n\npublic static class RgUtile { public static int Double(int x) => x * 2; }\n",
            "RacingGame.Host.RgUtile preuve : utilitaire\n");

    [Fact]
    public void RG1005_entree_de_liste_sans_logique_ou_sans_raison_casse() =>
        Verifier("namespace RacingGame.Host;\n\npublic sealed class RgPlat { public int A; }\n",
            "RacingGame.Host.RgPlat raison\nSansRaison\n",
            ("RG1005", "type sans logique, à retirer : RacingGame.Host.RgPlat"), ("RG1005", "ligne sans raison : SansRaison"));

    [Fact]
    public void RG1005_hors_du_contrat_passe() =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, "RacingGame.Autre",
            ["public static class RgLogique { public static int Double(int x) => x * 2; }"], [(Liste, "")]));
}
