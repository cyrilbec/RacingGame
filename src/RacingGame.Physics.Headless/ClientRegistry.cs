namespace RacingGame.Physics.Headless;

/// <summary>Un client du contrat d'hôte : langage de son lecteur, racines relatives au dépôt, fichiers exclus de toute preuve de lecture.</summary>
internal sealed record ClientSource(string Name, string Language, IReadOnlyList<string> Roots, IReadOnlyList<string> ExcludedFiles);

/// <summary>
/// Plan 84 : seul endroit des contrôles de couverture qui nomme les moteurs. Un nouveau client = une entrée ici, et un
/// <see cref="IClientReader"/> si son langage est nouveau.
/// </summary>
internal static class ClientRegistry
{
    internal static IReadOnlyList<ClientSource> All { get; } =
    [
        new("Godot", "cs", ["src/clients/RacingGame.Client.Godot"], []),
        // RacingViewReadout.cpp journalise la vue : une valeur qui n'y est que recopiée n'est pas utilisée par le jeu.
        new("Unreal", "cpp", ["src/clients/RacingGame.Client.Unreal/Source", "tools/unreal"], ["RacingViewReadout.cpp"]),
    ];

    /// <summary>
    /// Champs de FrameView qu'un client ne lit pas : client, puis chemin depuis le bloc et raison « plan 84, prompt NN : … ».
    /// Le prompt nommé retire l'entrée.
    /// </summary>
    internal static IReadOnlyDictionary<string, Dictionary<string, string>> NotRead { get; } = new Dictionary<string, Dictionary<string, string>>
    {
        ["Godot"] = new() { ["Sky.LocalDayNumber"] = "plan 99, prompt 01 : non lu par le client (servi à l'hôte seul pour l'instant)", ["Sky.TimeAdvancing"] = "plan 99, prompt 01 : non lu par le client (servi à l'hôte seul pour l'instant)" },
        ["Unreal"] = new() { ["Sky.LocalDayNumber"] = "plan 99, prompt 01 : non lu par le client (servi à l'hôte seul pour l'instant)", ["Sky.TimeAdvancing"] = "plan 99, prompt 01 : non lu par le client (servi à l'hôte seul pour l'instant)" },
    };

    private static IEnumerable<KeyValuePair<string, string>> Pending(string reason, string paths) =>
        paths.Split(' ').Select(path => KeyValuePair.Create(path, reason));
}
