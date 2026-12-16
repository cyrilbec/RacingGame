using System.Diagnostics;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>
/// Pilotes des clients de jeu (plan 127) : lancent les paliers <c>godot</c> et <c>unreal</c> de <c>tools/test.ps1</c>.
/// Ignorés hors <c>RG_E2E_CLIENTS=1</c> ; <c>tools/test.ps1 -Palier tout</c> ne pose pas cette variable (les moteurs ne tournent qu'une fois).
/// </summary>
[Collection("Processus")]
public sealed class PilotesClientsTests
{
    private const string Variable = "RG_E2E_CLIENTS";

    [Fact(DisplayName = "pilote Godot : scripts de tests/godot (tools/test.ps1 -Palier godot)")]
    public void Godot_scripts()
    {
        ExigerPilote();
        Assert.SkipWhen(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RACINGGAME_GODOT")), "pilote ignoré : RACINGGAME_GODOT absente");
        Lancer("godot");
    }

    [Fact(DisplayName = "pilote Unreal : automation (tools/test.ps1 -Palier unreal)")]
    public void Unreal_automation()
    {
        ExigerPilote();
        string trouver = Path.Combine(TestPaths.Repository, "tools", "unreal", "find-unreal.ps1");
        Assert.SkipWhen(Executer(["-File", trouver]) != 0, "pilote ignoré : Unreal Engine introuvable");
        Lancer("unreal");
    }

    private static void ExigerPilote() =>
        Assert.SkipUnless(Environment.GetEnvironmentVariable(Variable) == "1", "pilote ignoré : RG_E2E_CLIENTS non posée");

    private static void Lancer(string palier)
    {
        string script = Path.Combine(TestPaths.Repository, "tools", "test.ps1");
        int code = Executer(["-File", script, "-Palier", palier]);
        Assert.True(code == 0, $"tools/test.ps1 -Palier {palier} : code de sortie {code}");
    }

    private static int Executer(string[] arguments)
    {
        ProcessStartInfo start = new("pwsh") { WorkingDirectory = TestPaths.Repository, UseShellExecute = false };
        start.ArgumentList.Add("-NoProfile");
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("pwsh : démarrage impossible");
        process.WaitForExit();
        return process.ExitCode;
    }
}
