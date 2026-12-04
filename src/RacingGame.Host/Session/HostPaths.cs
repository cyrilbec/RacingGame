namespace RacingGame.Host;

public static class HostPaths
{
    public const string UserDataVariable = "RACINGGAME_USERDATA";
    public const string ContentVariable = "RACINGGAME_CONTENT";

    public static string UserDataRoot()
    {
        string? variable = Environment.GetEnvironmentVariable(UserDataVariable);
        return !string.IsNullOrWhiteSpace(variable)
            ? Path.GetFullPath(variable)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RacingGame");
    }

    public static string UserDataDirectory(HostEngine engine)
    {
        string directory = EngineDirectory(engine);
        Directory.CreateDirectory(directory);
        UserDataMigration.SeedControls(engine);
        return directory;
    }

    internal static string EngineDirectory(HostEngine engine) => Path.Combine(UserDataRoot(), engine.ToString().ToLowerInvariant());

    public static string? ResolveContentRoot(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot)) return explicitRoot;
        string? variable = Environment.GetEnvironmentVariable(ContentVariable);
        if (!string.IsNullOrWhiteSpace(variable)) return variable;
        string bundled = Path.Combine(AppContext.BaseDirectory, "content");
        if (Directory.Exists(Path.Combine(bundled, "vehicles"))) return bundled;
        // Développement : <racine du dépôt>/content, racine trouvée depuis l'exécutable.
        string? root = EngineLaunch.FindRepositoryRoot(AppContext.BaseDirectory);
        string repository = root is null ? "" : Path.Combine(root, "content");
        return Directory.Exists(Path.Combine(repository, "vehicles")) ? repository : null;
    }
}

public static class UserDataMigration
{
    private static readonly string[] Files =
    [
        "controls/controls-profiles.json", "vehicle-settings.json", "simulation-settings.json", "weather-settings.json", "rubber-levels.json",
    ];

    public static int CopyMissing(string legacyDirectory, string userDataDirectory)
    {
        if (!Directory.Exists(legacyDirectory)) return 0;
        int copied = 0;
        foreach (string relative in Files) copied += CopyIfMissing(Path.Combine(legacyDirectory, relative), Path.Combine(userDataDirectory, relative));
        string replays = Path.Combine(legacyDirectory, "replays");
        if (Directory.Exists(replays))
            foreach (string file in Directory.GetFiles(replays, "*.rgreplay"))
                copied += CopyIfMissing(file, Path.Combine(userDataDirectory, "replays", Path.GetFileName(file)));
        return copied;
    }

    public static int SeedControls(HostEngine engine)
    {
        string target = Path.Combine(HostPaths.EngineDirectory(engine), ControlsFileName);
        if (File.Exists(target)) return 0;
        foreach (HostEngine other in new[] { HostEngine.Godot, HostEngine.Unreal, HostEngine.Unity })
        {
            if (other == engine) continue;
            string source = Path.Combine(HostPaths.EngineDirectory(other), ControlsFileName);
            if (CopyIfMissing(source, target) == 1) return 1;
        }
        return 0;
    }

    private const string ControlsFileName = "controls/controls-profiles.json";

    private static int CopyIfMissing(string source, string target)
    {
        if (!File.Exists(source) || File.Exists(target)) return 0;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target, overwrite: false);
        return 1;
    }
}
