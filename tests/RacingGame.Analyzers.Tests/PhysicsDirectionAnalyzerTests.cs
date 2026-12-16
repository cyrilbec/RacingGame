using System.Text;
using Xunit;

namespace RacingGame.Analyzers.Tests;

public sealed class PhysicsDirectionAnalyzerTests
{
    private const string Presentation = "RacingGame.Physics.Presentation";
    private const string Components = "RacingGame.Physics.Components";

    private static readonly PhysicsDirectionAnalyzer Analyseur = new();

    // Types minimaux du solveur : le simulateur, une classe de présentation, et assez de composants *Model pour que le contrôle soit opérant.
    private static readonly string Decor = Construire();

    private static string Construire()
    {
        StringBuilder texte = new();
        texte.Append("namespace RacingGame.Physics { public sealed class VehicleSimulator { } }\n");
        texte.Append($"namespace {Presentation} {{ public sealed class WiperDynamics {{ }} public struct WiperState {{ }} }}\n");
        texte.Append("namespace RacingGame.Physics {\n");
        for (int i = 0; i < 13; i++) texte.Append($"internal sealed class Compose{i}Model {{ }}\n");
        texte.Append("internal sealed class DriverAidsModel { }\n}\n");
        return texte.ToString();
    }

    private static void Verifier(string assemblage, string[] sources, params (string Code, string Fragment)[] attendus) =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, assemblage, [Decor, .. sources]), attendus);

    private static void Verifier(string[] sources, params (string Code, string Fragment)[] attendus) =>
        Verifier("RacingGame.Physics", sources, attendus);

    [Fact]
    public void RG2003_solveur_appelle_une_classe_de_presentation_directement_et_en_fermeture() =>
        Verifier([
            $"namespace RacingGame.Physics {{ internal static class RgSolveurDirect {{ public static object M() => new {Presentation}.WiperDynamics(); }} }}",
            $"namespace RacingGame.Physics {{ internal static class RgSolveurFermeture {{ public static System.Func<object> M() => () => new {Presentation}.WiperDynamics(); }} }}",
        ], ("RG2003", "RgSolveurDirect"), ("RG2003", "RgSolveurFermeture"));

    [Fact]
    public void RG2003_solveur_d_un_composant_appelle_la_presentation() =>
        Verifier([$"namespace {Components}.Tires {{ internal static class RgAppelPresentation {{ public static object M() => new {Presentation}.WiperDynamics(); }} }}"],
            ("RG2003", "RgAppelPresentation"));

    [Fact]
    public void RG2003_type_valeur_de_presentation_passe() =>
        Verifier([$"namespace RacingGame.Physics {{ internal static class RgValeur {{ public static object M() => new {Presentation}.WiperState(); }} }}"]);

    [Fact]
    public void RG2004_presentation_lit_VehicleSimulator_et_un_composant_interne() =>
        Verifier([
            $"namespace {Presentation} {{ public static class RgLitSimulateur {{ public static System.Type M() => typeof(RacingGame.Physics.VehicleSimulator); }} }}",
            $"namespace {Presentation} {{ public static class RgLitComposant {{ public static System.Func<System.Type> M() => () => typeof(RacingGame.Physics.DriverAidsModel); }} }}",
        ], ("RG2004", "VehicleSimulator"), ("RG2004", "DriverAidsModel"));

    [Fact]
    public void RG2004_presentation_atteint_un_type_interne_de_composant() =>
        Verifier([
            $"namespace {Components}.Tires {{ internal sealed class RgCoeur {{ }} }}",
            $"namespace {Presentation} {{ public static class RgLitCoeur {{ public static System.Type M() => typeof({Components}.Tires.RgCoeur); }} }}",
        ], ("RG2004", "RgCoeur"));

    [Fact]
    public void RG2004_presentation_qui_n_utilise_que_des_types_publics_passe() =>
        Verifier([$"namespace {Presentation} {{ public static class RgPublic {{ public static object M() => new {Presentation}.WiperDynamics(); }} }}"]);

    [Fact]
    public void RG2005_composant_reference_VehicleSimulator_directement_et_dans_un_imbrique() =>
        Verifier([
            "namespace RacingGame.Physics { internal sealed class RgDirectModel { public System.Type M() => typeof(VehicleSimulator); } }",
            "namespace RacingGame.Physics { internal sealed class RgImbriqueModel { private sealed class Interne { public System.Func<System.Type> M() => () => typeof(VehicleSimulator); } } }",
        ], ("RG2005", "RgDirectModel"), ("RG2005", "RgImbriqueModel"));

    [Fact]
    public void RG2005_composant_par_domaine_reference_VehicleSimulator() =>
        Verifier([$"namespace {Components}.Tires {{ internal sealed class RgLitSimulateurModel {{ public System.Type M() => typeof(RacingGame.Physics.VehicleSimulator); }} }}"],
            ("RG2005", "RgLitSimulateurModel"));

    [Fact]
    public void RG2005_composant_lit_un_composant_d_un_autre_domaine() =>
        Verifier([
            $"namespace {Components}.Brakes {{ internal sealed class RgFreinModel {{ }} }}",
            $"namespace {Components}.Tires {{ internal sealed class RgPneuModel {{ public object M() => new {Components}.Brakes.RgFreinModel(); }} }}",
        ], ("RG2005", "RgFreinModel"));

    [Fact]
    public void RG2005_composant_lit_un_composant_du_meme_domaine_passe() =>
        Verifier([
            $"namespace {Components}.Tires {{ internal sealed class RgAModel {{ }} }}",
            $"namespace {Components}.Tires {{ internal sealed class RgBModel {{ public object M() => new RgAModel(); }} }}",
        ]);

    [Fact]
    public void RG2005_moins_de_composants_que_le_minimum_casse() =>
        BancAnalyseur.Attendre(
            BancAnalyseur.Analyser(Analyseur, "RacingGame.Physics", ["namespace RacingGame.Physics { internal sealed class SeulModel { } }"]),
            ("RG2005", "composants internes"));

    [Fact]
    public void Assemblage_autre_que_Physics_n_est_pas_controle() =>
        Verifier("RacingGame.Frontend",
            ["namespace RacingGame.Physics { internal sealed class RgDirectModel { public System.Type M() => typeof(VehicleSimulator); } }"]);
}
