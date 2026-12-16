using Xunit;

namespace RacingGame.Analyzers.Tests;

public sealed class DeterminismAnalyzerTests
{
    private const string Assemblage = "RacingGame.Client.Probe";
    private const string Liste = "determinisme-adaptateurs.txt";

    private static readonly DeterminismAnalyzer Analyseur = new();

    private static void Verifier(string source, string? liste, params (string Code, string Fragment)[] attendus) =>
        BancAnalyseur.Attendre(
            BancAnalyseur.Analyser(Analyseur, Assemblage, [source], liste is null ? null : [(Liste, liste)]),
            attendus);

    private const string Horloge = "public static class RgHorloge { public static System.DateTime M() => System.DateTime.Now; }";

    private const string Exempte =
        "public static class RgExempte\n{\n    public static System.DateTime M() => System.DateTime.Now;\n"
        + "    public static System.Func<long> F() => () => System.Diagnostics.Stopwatch.GetTimestamp();\n"
        + "    public sealed class Interne { public System.Action<int> G() => System.Threading.Thread.Sleep; }\n}";

    [Fact]
    public void Horloge_murale_dans_un_type_non_exempte_casse() => Verifier(Horloge, null, ("RG2009", "DateTime.Now"));

    [Fact]
    public void Methode_de_groupe_et_fermeture_cassent() =>
        Verifier("public static class RgAttente\n{\n    public static System.Action<int> Groupe() => System.Threading.Thread.Sleep;\n"
            + "    public static System.Func<long> Fermeture() => () => System.Diagnostics.Stopwatch.GetTimestamp();\n}", null,
            ("RG2009", "Sleep"), ("RG2009", "GetTimestamp"));

    [Fact]
    public void Alea_non_seme_casse() =>
        Verifier("public static class RgAlea { public static object M() => new System.Random(); public static System.Guid G() => System.Guid.NewGuid(); }", null,
            ("RG2009", "Random"), ("RG2009", "NewGuid"));

    [Fact]
    public void Culture_implicite_casse() =>
        Verifier("public static class RgCulture\n{\n    public static double P() => double.Parse(\"1\");\n    public static double C() => System.Convert.ToDouble(\"1\");\n"
            + "    public static string L() => \"A\".ToLower();\n}", null,
            ("RG2009", "Double.Parse"), ("RG2009", "Convert.ToDouble"), ("RG2009", "String.ToLower"));

    [Fact]
    public void Aleas_et_cultures_explicites_passent() =>
        Verifier("public static class RgSur\n{\n    public static object R() => new System.Random(7);\n"
            + "    public static double P() => double.Parse(\"1\", System.Globalization.CultureInfo.InvariantCulture);\n}", null);

    [Fact]
    public void Type_exempte_par_la_liste_passe_avec_son_imbrique_et_ses_fermetures() =>
        Verifier(Exempte, "RacingGame.Client.Probe;RgExempte;preuve : type exempté\n");

    [Fact]
    public void Exemption_d_un_autre_type_ne_couvre_pas() =>
        Verifier(Horloge, "RacingGame.Client.Probe;RgExempte;autre type\n", ("RG2009", "DateTime.Now"), ("RG2009", "RgExempte"));

    [Fact]
    public void Entree_d_un_autre_assemblage_est_ignoree() =>
        Verifier(Horloge, "RacingGame.Autre;RgHorloge;autre assemblage\n", ("RG2009", "DateTime.Now"));

    [Fact]
    public void Etoile_exempte_tout_l_assemblage() =>
        Verifier(Horloge + "\n" + Exempte, "RacingGame.Client.Probe;*;tout l'assemblage\n");

    [Fact]
    public void Entree_sans_type_correspondant_casse_en_fin_de_compilation() =>
        Verifier("public static class RgPresent { }", "RacingGame.Client.Probe;RgAbsent;type sans existence\n", ("RG2009", "RgAbsent"));

    [Fact]
    public void Ligne_incomplete_de_la_liste_casse() =>
        Verifier("public static class RgPresent { }", "RacingGame.Client.Probe;RgPresent\n", ("RG2009", "incomplète"));

    [Fact]
    public void Assemblage_hors_portee_n_est_pas_controle()
    {
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, "RacingGame.Client.Godot", [Horloge]));
    }
}
