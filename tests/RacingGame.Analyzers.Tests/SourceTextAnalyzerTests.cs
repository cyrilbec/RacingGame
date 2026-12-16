using Xunit;

namespace RacingGame.Analyzers.Tests;

public sealed class SourceTextAnalyzerTests
{
    private const string Physics = "RacingGame.Physics";
    private const string Godot = "RacingGame.Client.Godot";
    private const string Frontend = "RacingGame.Frontend";

    private static readonly SourceTextAnalyzer Analyseur = new();

    private static void Verifier(string assemblage, (string Chemin, string Texte)[] fichiers, params (string Code, string Fragment)[] attendus) =>
        BancAnalyseur.Attendre(BancAnalyseur.AnalyserFichiers(Analyseur, assemblage, fichiers, null, "/projet"), attendus);

    private const string Boite =
        "internal static class {0} {{ public static bool M(RacingGame.Physics.Contracts.GearboxKind kind) => kind == RacingGame.Physics.Contracts.GearboxKind.Dog; }}\n";

    private const string Enum = "namespace RacingGame.Physics.Contracts { public enum GearboxKind { Dog } }\n";

    [Fact]
    public void RG2007_GearboxKind_dans_le_pas_casse() =>
        Verifier(Physics,
            [("Enum.cs", Enum),
             ("Simulation/RgBoite.cs", string.Format(Boite, "RgBoite")),
             ("Components/Drivetrain/RgBoite.cs", string.Format(Boite, "RgComposant")),
             ("VehicleSimulator.RgBoite.cs", string.Format(Boite, "RgBoiteSimulateur"))],
            ("RG2007", "Components/Drivetrain/RgBoite.cs"), ("RG2007", "VehicleSimulator.RgBoite.cs"));

    [Fact]
    public void RG2007_GearboxKind_dans_GearboxBehavior_ou_hors_du_pas_passe() =>
        Verifier(Physics,
            [("Enum.cs", Enum),
             ("Components/Drivetrain/GearboxBehavior.cs", string.Format(Boite, "RgBehavior")),
             ("Simulation/RgBoite.cs", string.Format(Boite, "RgBoite"))]);

    [Fact]
    public void RG2007_hors_de_l_assemblage_solveur_passe() =>
        Verifier(Frontend, [("Enum.cs", Enum), ("Components/RgBoite.cs", string.Format(Boite, "RgBoite"))]);

    [Theory]
    [InlineData(Godot)]
    [InlineData(Frontend)]
    public void RG2008_conversion_de_repere_a_la_main_casse(string assemblage) =>
        Verifier(assemblage, [("RgRepere.cs", "// (-a.Z, -a.X, a.Y)\npublic static class RgRepere { }\n")], ("RG2008", "RgRepere.cs"));

    [Fact]
    public void RG2008_seconde_permutation_casse() =>
        Verifier(Godot, [("RgRepere.cs", "// ( -v.Y , v.Z , -v.X )\npublic static class RgRepere { }\n")], ("RG2008", "RgRepere.cs"));

    [Theory]
    [InlineData("CoordinateConverter.cs")]
    [InlineData("EngineCoordinates.cs")]
    public void RG2008_fichiers_designes_passent(string fichier) =>
        Verifier(Godot, [(fichier, "// (-a.Z, -a.X, a.Y)\npublic static class RgRepere { }\n")]);

    [Fact]
    public void RG2008_identifiants_differents_passent() =>
        Verifier(Godot, [("RgRepere.cs", "// (-a.Z, -b.X, a.Y)\npublic static class RgRepere { }\n")]);

    [Fact]
    public void RG2008_hors_de_Godot_et_Frontend_passe() =>
        Verifier(Physics, [("RgRepere.cs", "// (-a.Z, -a.X, a.Y)\npublic static class RgRepere { }\n")]);

    [Fact]
    public void RG2010_SetDllImportResolver_a_la_main_casse() =>
        Verifier(Godot,
            [("RgResolver.cs", "public static class RgResolver { public static void M() => System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(object).Assembly, null!); }\n")],
            ("RG2010", "RgResolver.cs"));

    [Fact]
    public void RG2010_code_genere_du_SDK_passe() =>
        Verifier(Godot,
            [(".godot/GodotPlugins.Game.generated.cs", "public static class RgResolver { public static void M() => System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(object).Assembly, null!); }\n")]);

    [Fact]
    public void RG2011_jeton_de_saisie_hors_ControlsHost_casse() =>
        Verifier(Godot, [("RgSaisie.cs", "public static class RgSaisie { public static string T => \"InputEventKey\"; }\n")],
            ("RG2011", "InputEventKey"));

    [Fact]
    public void RG2011_ControlsHost_et_autres_assemblages_passent()
    {
        const string Saisie = "public static class RgSaisie { public static string T => \"Input.IsKeyPressed\"; }\n";
        Verifier(Godot, [("Controls/ControlsHost.cs", Saisie)]);
        Verifier(Frontend, [("RgSaisie.cs", Saisie)]);
    }

    [Fact]
    public void Temoin_sans_motif_passe()
    {
        const string Neutre = "public static class RgNeutre { public static int M() => 1; }\n";
        Verifier(Physics, [("Simulation/RgNeutre.cs", Neutre)]);
        Verifier(Frontend, [("RgNeutre.cs", Neutre)]);
        Verifier(Godot, [("RgNeutre.cs", Neutre)]);
    }
}
