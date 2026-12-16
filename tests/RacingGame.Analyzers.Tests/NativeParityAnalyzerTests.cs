using Xunit;
using RacingGame.Tests.Support;

namespace RacingGame.Analyzers.Tests;

public sealed class NativeParityAnalyzerTests
{
    private const string Natif = "RacingGame.Native.Placeholder";
    private const string Hote = "RacingGame.Host.Native";

    private static readonly NativeParityAnalyzer Analyseur = new();

    private const string Contrat =
        "namespace RacingGame.Host;\n\n[System.AttributeUsage(System.AttributeTargets.All)]\npublic sealed class NativeExportAttribute(string entryPoint) : System.Attribute\n{\n    public string EntryPoint { get; } = entryPoint;\n}\n"
        + "public interface IRgPort\n{\n    [NativeExport(\"rg_host_tick\")] void Tick();\n}\n";

    private const string Export =
        "internal static class Exports\n{\n    [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = \"rg_host_tick\")]\n    public static int Tick() => 0;\n}\n";

    private const string Entete = "RG_API int32_t rg_host_tick(rg_host* h);\n";

    private static void Verifier(string source, string contrat, string entete, params (string Code, string Fragment)[] attendus) =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, Hote, [source], [("contrat-utilitaires.txt", ""), ("rg_host.h", entete)], null, contrat), attendus);

    [Fact]
    public void RG1003_membre_de_contrat_sans_export_casse() =>
        Verifier(Export, Contrat + "public interface IRgPreuve { void RgSansExport(); }\n", Entete, ("RG1003", "RgSansExport"));

    [Fact]
    public void RG1003_export_renomme_casse() =>
        Verifier(Export.Replace("rg_host_tick", "rg_host_tick_renomme"), Contrat, Entete.Replace("rg_host_tick", "rg_host_tick_renomme"),
            ("RG1003", "rg_host_tick"));

    [Fact]
    public void RG1003_contrat_introuvable_casse() =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, Hote, [Export], [("contrat-utilitaires.txt", ""), ("rg_host.h", Entete)]),
            ("RG1003", "contrat d'hôte introuvable"));

    [Fact]
    public void RG1004_declaration_sans_export_casse() =>
        Verifier(Export, Contrat, Entete + "RG_API int32_t rg_declare_sans_export(void);\n", ("RG1004", "rg_declare_sans_export"));

    [Fact]
    public void RG1004_export_non_declare_casse() =>
        Verifier(Export + "internal static class RgPreuve\n{\n    [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = \"rg_export_non_declare\")]\n    public static int Export() => 0;\n}\n",
            Contrat, Entete, ("RG1004", "rg_export_non_declare"));

    [Fact]
    public void RG1004_en_tete_absent_casse() =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, Hote, [Export], [("contrat-utilitaires.txt", "")], null, Contrat),
            ("RG1004", "rg_host.h non fourni"));

    [Fact]
    public void RG1004_prototype_commente_n_est_pas_une_declaration() =>
        Verifier(Export, Contrat, Entete + "/* rg_commente(void) */\n// rg_ligne(void)\n");

    [Fact]
    public void Parite_complete_passe() => Verifier(Export, Contrat, Entete);

    [Fact]
    public void Autre_assemblage_passe() =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, Natif, [Export], [("contrat-utilitaires.txt", ""), ("rg_host.h", "")], null, Contrat));

    [Fact]
    public void RG1004_en_tete_reel_declare_des_exports_absents_d_une_source_vide()
    {
        string entete = File.ReadAllText(Path.Combine(TestPaths.Source, "RacingGame.Host.Native", "include", "rg_host.h"));
        var trouves = BancAnalyseur.Analyser(Analyseur, Hote, ["internal static class Vide { }\n"], [("contrat-utilitaires.txt", ""), ("rg_host.h", entete)], null, Contrat);
        Assert.Contains(trouves, d => d.Id == "RG1004" && d.GetMessage().Contains("rg_last_error", StringComparison.Ordinal));
        Assert.Contains(trouves, d => d.Id == "RG1004" && d.GetMessage().Contains("rg_host_tick", StringComparison.Ordinal));
    }
}
