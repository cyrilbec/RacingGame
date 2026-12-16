namespace RacingGame.Physics.Headless;

/// <summary>Témoins et preuves des deux ajouts RS0030 (analyseur, plan 115) ; les cas RG2007, RG2008, RG2010 et RG2011 sont des tests de RacingGame.Analyzers.Tests (plan 126).</summary>
internal static partial class GardeFousScenarios
{
    private const string PhysicsProject = "RacingGame.Physics";
    private const string FrontendProject = "RacingGame.Frontend";
    private const string LauncherProject = "RacingGame.Launcher";

    private static IEnumerable<Case> AnalyseurCases()
    {
        yield return new("témoin solveur", null, PhysicsProject);
        yield return new("témoin frontend", null, FrontendProject);
        yield return new("témoin launcher", null, LauncherProject);

        yield return new("ConfigFile Godot", "RS0030", Godot,
            src => Write(src, $"{Godot}/RgConfig.cs", "public static class RgConfig { public static object M() => new Godot.ConfigFile(); }\n"), "RgConfig.cs");

        yield return new("Process dans le launcher", "RS0030", LauncherProject,
            src => Write(src, $"{LauncherProject}/RgProcessus.cs",
                "public static class RgProcessus { public static object? M() => System.Diagnostics.Process.Start(\"x\"); }\n"), "RgProcessus.cs");
    }
}
