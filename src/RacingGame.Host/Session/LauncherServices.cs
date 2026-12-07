namespace RacingGame.Host;

/// <summary>Unique implémentation de <see cref="ILauncherServices"/> : délègue à <see cref="HostPaths"/>, <see cref="EngineLaunch"/>, <see cref="HostUserData"/> et <see cref="EngineSession"/>.</summary>
internal sealed class LauncherServices : ILauncherServices
{
    public string UserDataRoot() => HostPaths.UserDataRoot();

    public string? ResolveContentRoot(string? explicitRoot) =>
        HostPaths.ResolveContentRoot(explicitRoot) is { } root && Directory.Exists(root) ? root : null;

    private static string SettingsPath => Path.Combine(HostPaths.UserDataRoot(), "launcher", "launcher-settings.json");

    public string? ReadLauncherSettings() => File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null;

    public void WriteLauncherSettings(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, text);
    }

    public string? FindRepositoryRoot(string startDirectory) => EngineLaunch.FindRepositoryRoot(startDirectory);

    public string? FindUnrealEditor() => EngineLaunch.FindUnrealEditor();

    public EngineLaunchSettings Reconcile(EngineLaunchSettings stored, EngineLaunchSettings defaults, string? repositoryRoot) =>
        EngineLaunch.Reconcile(stored, defaults, repositoryRoot);

    public ILauncherUserData OpenUserData(HostEngine engine, string contentRoot, nint window, Func<int, bool>? isKeyDown) =>
        HostUserData.Open(new DirectoryHostContent(contentRoot, HostPaths.UserDataDirectory(engine), engine), window, isKeyDown);

    public ILauncherSession CreateSession(ILauncherUserData data, EngineLaunchSettings settings) =>
        new EngineSession(data as HostUserData ?? throw new ArgumentException("Réglages ouverts par un autre fournisseur.", nameof(data)), settings);
}
