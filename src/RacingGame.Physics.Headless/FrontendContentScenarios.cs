using RacingGame.Frontend.Content;

namespace RacingGame.Physics.Headless;

// Catalogues sans moteur (plan 19, prompt 05) : mêmes identifiants et même ordre que les dossiers du client.
internal static class FrontendContentScenarios
{
    public static void Verify()
    {
        string clientRoot = FindClientRoot();
        DirectoryContentStore store = new(clientRoot);

        string[] vehicleFolders = FoldersWith(Path.Combine(clientRoot, "vehicles"), "vehicle.json");
        VehicleCatalog.Entry[] vehicles = VehicleCatalog.Discover(store);
        string[] vehicleFolderIds = [.. vehicles.Select(v => v.ManifestPath.Split('/')[1])];
        Require(vehicles.Length == vehicleFolders.Length && vehicleFolderIds.OrderBy(x => x, StringComparer.Ordinal)
            .SequenceEqual(vehicleFolders), "catalogues : véhicules énumérés identiques aux dossiers");
        Require(vehicles.Select(v => v.DisplayName).SequenceEqual(vehicles.Select(v => v.DisplayName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)),
            "catalogues : véhicules triés par nom");

        string[] stageFolders = FoldersWith(Path.Combine(clientRoot, "stages"), "stage.json");
        StageCatalog.Entry[] stages = StageCatalog.Discover(store);
        Require(stages.Length == stageFolders.Length && stages.Select(s => s.Id).OrderBy(x => x, StringComparer.Ordinal)
            .SequenceEqual(stageFolders), "catalogues : spéciales énumérées identiques aux dossiers");
        Require(stages.Select(s => s.DisplayName).SequenceEqual(stages.Select(s => s.DisplayName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)),
            "catalogues : spéciales triées par nom");

        Require(store.ListDirectories("absent").Count == 0 && !store.FileExists("absent/x.json"), "catalogues : dossier absent vide");
    }

    private static string[] FoldersWith(string directory, string file) =>
        [.. Directory.GetDirectories(directory).Where(d => File.Exists(Path.Combine(d, file)))
            .Select(d => Path.GetFileName(d)!).OrderBy(x => x, StringComparer.Ordinal)];

    private static string FindClientRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "RacingGame.Client");
            if (Directory.Exists(Path.Combine(candidate, "vehicles"))) return candidate;
        }
        throw new DirectoryNotFoundException("RacingGame.Client introuvable depuis " + AppContext.BaseDirectory);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
