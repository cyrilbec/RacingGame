namespace RacingGame.Host;

public static class HostPaths
{
    public const string UserDataVariable = "RACINGGAME_USERDATA";
    public const string ContentVariable = "RACINGGAME_CONTENT";

    public static string UserDataRoot() => throw new NotImplementedException();
    public static string UserDataDirectory(HostEngine engine) => throw new NotImplementedException();
    public static string? ResolveContentRoot(string? explicitRoot) => throw new NotImplementedException();
}

public static class UserDataMigration
{
    public static int CopyMissing(string legacyDirectory, string userDataDirectory) => throw new NotImplementedException();
    public static int SeedControls(HostEngine engine) => throw new NotImplementedException();
}
