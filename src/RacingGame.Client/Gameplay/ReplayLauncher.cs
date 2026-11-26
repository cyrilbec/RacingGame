using Godot;
using RacingGame.Session;
using RacingGame.Session.Replay;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Gameplay;

/// <summary>Replay lu et accepté : le fichier, le verdict de compatibilité et les packages qu'il désigne.</summary>
internal sealed record ReplayPlayback(ReplayFile File, ReplayVerdict Verdict, string ManifestPath, string StageId, string FilePath);

/// <summary>
/// Prépare le mode rejeu : lit le fichier, retrouve le véhicule et le circuit de l'en-tête dans les packages du client,
/// recalcule leurs empreintes (SHA-256 des octets de <c>vehicle.json</c> et de <c>stage.json</c>, comme le headless) et
/// interroge <see cref="ReplayCompatibility"/>. Ne lève jamais pour un fichier ou un package invalide : le message d'erreur
/// est rendu à l'appelant, qui reste au menu.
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
        playback = null;
        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Aucun fichier de replay indiqué (--replay <fichier.rgreplay>).";
            return false;
        }

        string disk = path.StartsWith("res://", StringComparison.Ordinal) || path.StartsWith("user://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path) : path;
        ReplayFile file;
        try
        {
            if (!System.IO.File.Exists(disk))
            {
                error = $"Replay introuvable : {path}.";
                return false;
            }
            file = ReplayFile.Load(disk);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException
            or NotSupportedException or ArgumentException)
        {
            error = $"Replay illisible « {Path.GetFileName(disk)} » : {exception.Message}";
            return false;
        }

        ReplayHeader header = file.Header;
        // Les identifiants viennent d'un fichier externe : ils ne doivent jamais sortir du dossier des packages.
        if (!StagePackage.IsId(header.VehicleId) || !StagePackage.IsId(header.StageId))
        {
            error = "Replay invalide : identifiant de véhicule ou de circuit illisible.";
            return false;
        }
        string manifestPath = $"res://vehicles/{header.VehicleId}/vehicle.json";
        string stageJson = $"res://stages/{header.StageId}/stage.json";
        if (!FileAccess.FileExists(manifestPath))
        {
            error = $"Rejeu impossible : le véhicule « {header.VehicleId} » du replay n'est pas installé dans le jeu.";
            return false;
        }
        if (!FileAccess.FileExists(stageJson))
        {
            error = $"Rejeu impossible : le circuit « {header.StageId} » du replay n'est pas installé dans le jeu.";
            return false;
        }

        // Le rejeu tourne à la fréquence du replay (les commandes sont indexées par pas), quel que soit le réglage du jeu.
        // Une fréquence que le client ne sait pas simuler est comparée à la fréquence par défaut : le refus la nomme.
        int hz = SimulationRate.SupportedFrequenciesHz.Contains(header.PhysicsHz) ? header.PhysicsHz : SimulationRate.DefaultFrequencyHz;
        ReplayVerdict verdict = ReplayCompatibility.Check(header,
            ReplayEnvironment.Current(header.VehicleId, header.StageId, Fingerprint(manifestPath), Fingerprint(stageJson), hz));
        if (!verdict.CanReplay)
        {
            error = verdict.Message;
            return false;
        }

        playback = new ReplayPlayback(file, verdict, manifestPath, header.StageId, disk);
        error = "";
        return true;
    }

    /// <summary>SHA-256 des octets du fichier ; vide s'il est illisible (l'empreinte est alors « non vérifiable »).</summary>
    private static string Fingerprint(string resource)
    {
        byte[] bytes = FileAccess.GetFileAsBytes(resource);
        return bytes.Length == 0 ? "" : ReplayHash.Sha256Hex(bytes);
    }
}
