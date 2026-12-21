using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>
/// Façade du rejeu au menu : lit le fichier, retrouve le véhicule et le circuit de l'en-tête dans le contenu, recalcule leurs
/// empreintes (SHA-256 des octets de <c>vehicle.json</c> et de <c>stage.json</c>, comme le headless) et interroge
/// <c>ReplayCompatibility</c>. Ne lève jamais pour un fichier ou un package invalide : le message d'erreur est rendu à l'appelant.
/// </summary>
public static class HostReplays
{
    /// <param name="content">Contenu du jeu (packages de véhicules et de circuits).</param>
    /// <param name="path">Chemin tel que saisi (pour les messages).</param>
    /// <param name="diskPath">Chemin du fichier sur le disque.</param>
    public static bool TryPrepare(HostContent content, string path, string diskPath, out HostReplayPlayback? playback, out string error)
    {
        playback = null;
        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Aucun fichier de replay indiqué (--replay <fichier.rgreplay>).";
            return false;
        }

        ReplayFile file;
        try
        {
            if (!File.Exists(diskPath))
            {
                error = $"Replay introuvable : {path}.";
                return false;
            }
            file = ReplayFile.Load(diskPath);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException
            or NotSupportedException or ArgumentException)
        {
            error = $"Replay illisible « {Path.GetFileName(diskPath)} » : {exception.Message}";
            return false;
        }

        ReplayHeader header = file.Header;
        // Les identifiants viennent d'un fichier externe : ils ne doivent jamais sortir du dossier des packages.
        if (!StagePackage.IsId(header.VehicleId) || !StagePackage.IsId(header.StageId))
        {
            error = "Replay invalide : identifiant de véhicule ou de circuit illisible.";
            return false;
        }
        string manifest = $"vehicles/{header.VehicleId}/vehicle.json";
        string stageJson = $"stages/{header.StageId}/stage.json";
        if (!content.Exists(manifest))
        {
            error = $"Rejeu impossible : le véhicule « {header.VehicleId} » du replay n'est pas installé dans le jeu.";
            return false;
        }
        if (!content.Exists(stageJson))
        {
            error = $"Rejeu impossible : le circuit « {header.StageId} » du replay n'est pas installé dans le jeu.";
            return false;
        }

        // Le rejeu tourne à la fréquence du replay (les commandes sont indexées par pas), quel que soit le réglage du jeu.
        // Une fréquence que le client ne sait pas simuler est comparée à la fréquence par défaut : le refus la nomme.
        int hz = SimulationRate.SupportedFrequenciesHz.Contains(header.PhysicsHz) ? header.PhysicsHz : SimulationRate.DefaultFrequencyHz;
        // Mode de calcul de la session de rejeu : la grille de l'enregistrement, le joueur d'abord (un rejeu ne recrée pas d'adversaires, mais ceux de
        // l'enregistrement font partie de sa signature), lue des manifestes.
        string modelSignature;
        Dictionary<string, string> participantShas = [];
        try
        {
            RacingGame.Physics.Configuration.VehiclePackageDefinition definition = HostSettings.ReadVehiclePackage(content, manifest);
            List<RacingGame.Physics.Contracts.PhysicsModelCar> grid = [new(header.VehicleId, RacingGame.Physics.Configuration.PhysicsModelConfiguration.RevisionOf(definition.Physics))];
            if (file.Hybrid is { } hybrid)
            {
                if (!TryReadParticipants(content, hybrid, grid, participantShas, out error)) return false;
            }
            modelSignature = RacingGame.Physics.Contracts.PhysicsModelSignature.Build(grid);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or ArgumentException or System.Text.Json.JsonException)
        {
            error = $"Rejeu impossible : le manifeste du véhicule « {header.VehicleId} » est illisible : {exception.Message}";
            return false;
        }
        ReplayVerdict verdict = ReplayCompatibility.Check(header,
            ReplayEnvironment.Current(header.VehicleId, header.StageId, Fingerprint(content, manifest), Fingerprint(content, stageJson), hz, modelSignature)
                with { ParticipantVehicleSha256 = file.Hybrid is null ? null : participantShas }, file.Hybrid);
        if (!verdict.CanReplay)
        {
            error = verdict.Message;
            return false;
        }

        playback = new HostReplayPlayback(diskPath, header.VehicleId, header.StageId, header.PhysicsHz, file.StepCount,
            file.DurationSeconds, (HostReplayVerdict)verdict.Kind, verdict.Message);
        error = "";
        return true;
    }

    /// <summary>
    /// Les voitures des autres participants d'un replay v7 : numérotées de 1 à n sans trou (leur indice dans la vue du client), installées dans le jeu.
    /// Complète <paramref name="grid"/> (modèle de calcul) et <paramref name="shas"/> (empreintes actuelles).
    /// </summary>
    private static bool TryReadParticipants(HostContent content, HybridReplayData hybrid, List<RacingGame.Physics.Contracts.PhysicsModelCar> grid,
        Dictionary<string, string> shas, out string error)
    {
        error = "";
        int expected = 1;
        foreach (HybridParticipant participant in hybrid.Participants.Where(p => p.ParticipantId > 0).OrderBy(p => p.ParticipantId))
        {
            if (participant.ParticipantId != expected++ || !StagePackage.IsId(participant.VehicleId))
            {
                error = "Replay invalide : participants non consécutifs ou identifiant de véhicule illisible.";
                return false;
            }
            string manifest = $"vehicles/{participant.VehicleId}/vehicle.json";
            if (!content.Exists(manifest))
            {
                error = $"Rejeu impossible : le véhicule « {participant.VehicleId} » d'un autre participant du replay n'est pas installé dans le jeu.";
                return false;
            }
            RacingGame.Physics.Configuration.VehiclePackageDefinition definition = HostSettings.ReadVehiclePackage(content, manifest);
            grid.Add(new(participant.VehicleId, RacingGame.Physics.Configuration.PhysicsModelConfiguration.RevisionOf(definition.Physics)));
            shas[participant.VehicleId] = Fingerprint(content, manifest);
        }
        return true;
    }

    /// <summary>SHA-256 des octets du fichier ; vide s'il est illisible (l'empreinte est alors « non vérifiable »).</summary>
    private static string Fingerprint(HostContent content, string path)
    {
        byte[] bytes = content.ReadBytes(path);
        return bytes.Length == 0 ? "" : ReplayHash.Sha256Hex(bytes);
    }
}
