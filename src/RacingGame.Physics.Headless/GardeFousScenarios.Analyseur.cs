namespace RacingGame.Physics.Headless;

/// <summary>Preuves de RG2001 à RG2011 simples et des deux ajouts RS0030 (analyseur, plan 115, contrat-analyseur.md).</summary>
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

        yield return new("InternalsVisibleTo hors banc", "RG2001", Probe,
            src => Write(src, $"{Probe}/RgAmi.cs", "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"RgIntrus\")]\n"), "RgIntrus", "RgAmi.cs");

        yield return new("P/Invoke", "RG2002", Probe, src =>
        {
            Write(src, $"{Probe}/RgDllImport.cs", "public static partial class RgDllImport { [System.Runtime.InteropServices.DllImport(\"x\")] public static extern void M(); }\n");
            Write(src, $"{Probe}/RgLibraryImport.cs", "public static partial class RgLibraryImport { [System.Runtime.InteropServices.LibraryImport(\"x\")] public static partial void M(); }\n");
            AddProperty(src, Probe, "AllowUnsafeBlocks", "true");
            AddProperty(src, Probe, "NoWarn", "IL2026;IL2057");
        }, "RgDllImport.cs", "RgLibraryImport.cs");

        yield return new("SetPaused hors PauseArbiter", "RG2006", FrontendProject,
            src => Write(src, $"{FrontendProject}/RgPause.cs",
                "public static class RgPause { public static void M(RacingGame.Session.RealtimePhysicsLoop loop) => loop.SetPaused(true); }\n"), "RgPause.cs");

        yield return new("GearboxKind dans le pas", "RG2007", PhysicsProject, src =>
        {
            const string Body = "internal static class {0} {{ public static bool M(RacingGame.Physics.Contracts.GearboxKind kind) => kind == RacingGame.Physics.Contracts.GearboxKind.Dog; }}\n";
            Write(src, $"{PhysicsProject}/Simulation/RgBoite.cs", string.Format(Body, "RgBoite"));
            Write(src, $"{PhysicsProject}/VehicleSimulator.RgBoite.cs", string.Format(Body, "RgBoiteSimulateur"));
        }, "RgBoite.cs", "VehicleSimulator.RgBoite.cs");

        yield return new("composants : GearboxKind dans le pas", "RG2007", PhysicsProject,
            src => Write(src, $"{PhysicsProject}/Components/Drivetrain/RgBoite.cs",
                "namespace RacingGame.Physics.Components.Drivetrain;\n\ninternal static class RgBoite { public static bool M(RacingGame.Physics.Contracts.GearboxKind kind) => kind == RacingGame.Physics.Contracts.GearboxKind.Dog; }\n"),
            "RgBoite.cs");

        yield return new("conversion de repère à la main", "RG2008", FrontendProject, src =>
            Write(src, $"{FrontendProject}/RgRepere.cs", "// (-a.Z, -a.X, a.Y)\npublic static class RgRepere { }\n"), "RgRepere.cs");

        yield return new("SetDllImportResolver écrit à la main", "RG2010", Godot,
            src => Write(src, $"{Godot}/RgResolver.cs",
                "public static class RgResolver { public static void M() => System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(object).Assembly, null!); }\n"),
            "RgResolver.cs");

        yield return new("jeton de saisie hors ControlsHost", "RG2011", Godot,
            src => Write(src, $"{Godot}/RgSaisie.cs", "public static class RgSaisie { public static string T => \"InputEventKey\"; }\n"), "RgSaisie.cs");

        yield return new("ConfigFile Godot", "RS0030", Godot,
            src => Write(src, $"{Godot}/RgConfig.cs", "public static class RgConfig { public static object M() => new Godot.ConfigFile(); }\n"), "RgConfig.cs");

        yield return new("Process dans le launcher", "RS0030", LauncherProject,
            src => Write(src, $"{LauncherProject}/RgProcessus.cs",
                "public static class RgProcessus { public static object? M() => System.Diagnostics.Process.Start(\"x\"); }\n"), "RgProcessus.cs");
    }
}
