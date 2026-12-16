namespace RacingGame.Tests.Support;

/// <summary>Chemins du dépôt, retrouvés depuis le dossier de sortie du test (jamais depuis le dossier courant).</summary>
public static class TestPaths
{
    private static readonly Lazy<string> RepositoryRoot = new(FindRepository);

    public static string Repository => RepositoryRoot.Value;

    public static string Source => Path.Combine(Repository, "src");

    public static string Content => Path.Combine(Repository, "content");

    public static string Vehicles => Path.Combine(Content, "vehicles");

    public static string VehicleManifest(string id) => Path.Combine(Vehicles, id, "vehicle.json");

    private static string FindRepository()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "RacingGame.sln")))
                return directory.FullName;
        throw new DirectoryNotFoundException("RacingGame.sln introuvable au-dessus de " + AppContext.BaseDirectory);
    }
}
