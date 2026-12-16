using Xunit;

namespace RacingGame.Analyzers.Tests;

public sealed class SimpleRulesAnalyzerTests
{
    private static readonly SimpleRulesAnalyzer Analyseur = new();

    private const string PausableLoop =
        "namespace RacingGame.Session { public class RealtimePhysicsLoop { public void SetPaused(bool paused) { } } }\n";

    private static void Verifier(string assemblage, string[] sources, params (string Code, string Fragment)[] attendus) =>
        BancAnalyseur.Attendre(BancAnalyseur.Analyser(Analyseur, assemblage, sources), attendus);

    [Theory]
    [InlineData("RgIntrus")]
    [InlineData("RacingGame.Client.Godot")]
    public void RG2001_internals_ouverts_a_un_assemblage_non_autorise_casse(string ami) =>
        Verifier("RacingGame.Physics", [$"[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"{ami}\")]"], ("RG2001", ami));

    [Theory]
    [InlineData("RacingGame.Physics.Headless")]
    [InlineData("RacingGame.Harness")]
    [InlineData("RacingGame.Physics.Tests")]
    [InlineData("RacingGame.Physics.Tests, PublicKey=00")]
    public void RG2001_ami_autorise_passe(string ami) =>
        Verifier("RacingGame.Physics", [$"[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"{ami}\")]"]);

    [Fact]
    public void RG2002_DllImport_hors_appelants_natifs_casse() =>
        Verifier("RacingGame.Client.Probe",
            ["public static partial class RgDllImport { [System.Runtime.InteropServices.DllImport(\"x\")] public static extern void M(); }"],
            ("RG2002", "DllImport"));

    [Fact]
    public void RG2002_LibraryImport_hors_appelants_natifs_casse() =>
        Verifier("RacingGame.Client.Probe",
            ["public static partial class RgLibraryImport { [System.Runtime.InteropServices.LibraryImport(\"x\")] public static partial void M(); }"],
            ("RG2002", "LibraryImport"));

    [Theory]
    [InlineData("RacingGame.Session")]
    [InlineData("RacingGame.Audio.Fmod")]
    [InlineData("RacingGame.Controls.DirectInput")]
    public void RG2002_DllImport_dans_un_appelant_natif_passe(string assemblage) =>
        Verifier(assemblage,
            ["public static partial class RgDllImport { [System.Runtime.InteropServices.DllImport(\"x\")] public static extern void M(); }"]);

    [Fact]
    public void RG2006_SetPaused_hors_PauseArbiter_casse() =>
        Verifier("RacingGame.Frontend",
            [PausableLoop, "public static class RgPause { public static void M(RacingGame.Session.RealtimePhysicsLoop loop) => loop.SetPaused(true); }"],
            ("RG2006", "RgPause"));

    [Fact]
    public void RG2006_SetPaused_en_methode_de_groupe_casse() =>
        Verifier("RacingGame.Frontend",
            [PausableLoop, "public static class RgGroupe { public static System.Action<bool> M(RacingGame.Session.RealtimePhysicsLoop loop) => loop.SetPaused; }"],
            ("RG2006", "RgGroupe"));

    [Fact]
    public void RG2006_SetPaused_dans_PauseArbiter_passe() =>
        Verifier("RacingGame.Frontend",
            [PausableLoop, "namespace RacingGame.Host { public static class PauseArbiter { public static void M(RacingGame.Session.RealtimePhysicsLoop loop) => loop.SetPaused(true); } }"]);

    [Theory]
    [InlineData("RacingGame.Session")]
    [InlineData("RacingGame.Physics.Headless")]
    public void RG2006_SetPaused_dans_un_assemblage_exempte_passe(string assemblage) =>
        Verifier(assemblage,
            [PausableLoop, "public static class RgPause { public static void M(RacingGame.Session.RealtimePhysicsLoop loop) => loop.SetPaused(true); }"]);
}
