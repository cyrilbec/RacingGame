using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>Replay lu et accepté : l'en-tête et le verdict de l'hôte, et le manifeste du véhicule qu'il désigne.</summary>
internal sealed record ReplayPlayback(HostReplayPlayback Info, string ManifestPath)
{
    public string StageId => Info.StageId;
    public string FilePath => Info.FilePath;
}

/// <summary>
/// Prépare le mode rejeu par <see cref="HostReplays"/> (lecture, empreintes, compatibilité). Ne lève jamais pour un fichier ou
/// un package invalide : le message d'erreur est rendu à l'appelant, qui reste au menu.
/// </summary>
internal static class ReplayLauncher
{
    /// <summary>Argument utilisateur (après <c>--</c>) qui lance le jeu directement en rejeu : <c>--replay fichier.rgreplay</c>.</summary>
    public const string Argument = "--replay";

    /// <summary>Chemin passé à <see cref="Argument"/>, ou null s'il n'y en a pas. Chaîne vide si l'argument est sans valeur.</summary>
    public static string? RequestedPath(IReadOnlyList<string> userArguments)
    {
        for (int i = 0; i < userArguments.Count; i++)
            if (userArguments[i] == Argument)
                return i + 1 < userArguments.Count ? userArguments[i + 1] : "";
        return null;
    }

    public static bool TryPrepare(string path, out ReplayPlayback? playback, out string error)
    {
        string disk = path.StartsWith("res://", StringComparison.Ordinal) || path.StartsWith("user://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path) : path;
        if (!ClientHost.Factory.Replays.TryPrepare(GodotContentStore.Instance, path, disk, out HostReplayPlayback? info, out error) || info is null)
        {
            playback = null;
            return false;
        }

        playback = new ReplayPlayback(info, $"res://vehicles/{info.VehicleId}/vehicle.json");
        return true;
    }
}
