namespace CarWorkshop;

/// <summary>Emplacements : véhicules du dépôt, sorties de l'outil et réglages du joueur.</summary>
public static class Project
{
    public static string Root { get; } = FindRoot();
    public static string Output(params string[] parts) => Path.Combine([Root, "artifacts", "car_workshop", .. parts]);
    public static string VehicleFile(string id) => Path.Combine(Root, "content", "vehicles", id, "vehicle.json");

    /// <summary>Dossier utilisateur du jeu : le même que <c>HostPaths</c> du client Godot.</summary>
    public static string UserData => Path.Combine(
        Environment.GetEnvironmentVariable("RACINGGAME_USERDATA") is { Length: > 0 } chosen ? Path.GetFullPath(chosen)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RacingGame"), "godot");

    public static IReadOnlyList<string> Vehicles() => [.. Directory.GetDirectories(Path.Combine(Root, "content", "vehicles"))
        .Select(d => Path.GetFileName(d)!).Where(id => File.Exists(VehicleFile(id))).Order()];

    /// <summary>Véhicule dont l'identifiant contient le fragment.</summary>
    public static string Find(string fragment)
    {
        string[] found = [.. Vehicles().Where(v => v.Contains(fragment, StringComparison.OrdinalIgnoreCase))];
        return found.Length == 1 ? found[0] : Vehicles().Contains(fragment) ? fragment
            : throw new ArgumentException($"Véhicule « {fragment} » {(found.Length == 0 ? "inconnu" : "ambigu")}. Disponibles : {string.Join(", ", Vehicles())}.");
    }

    private static string FindRoot()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            for (DirectoryInfo? d = new(start); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "RacingGame.sln"))) return d.FullName;
        throw new DirectoryNotFoundException("Racine du dépôt introuvable (RacingGame.sln).");
    }
}
