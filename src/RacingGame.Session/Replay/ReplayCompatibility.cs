namespace RacingGame.Session.Replay;

public enum ReplayVerdictKind { Exact, Avertissement, Refus }

/// <summary>Décision de rejeu et, sauf si <see cref="ReplayVerdictKind.Exact"/>, la raison en français.</summary>
public readonly record struct ReplayVerdict(ReplayVerdictKind Kind, string Message)
{
    public bool CanReplay => Kind != ReplayVerdictKind.Refus;
}

/// <summary>État courant à comparer à l'en-tête d'un replay ; empreintes vides si inconnues, mode de calcul historique par défaut.</summary>
public sealed record ReplayEnvironment(
    string VehicleId, string StageId, string VehicleConfigSha256, string StageConfigSha256, int PhysicsHz,
    string SolverVersion, string PhysicsModelSignature = RacingGame.Physics.Contracts.PhysicsModelSignature.Legacy)
{
    /// <summary>Current SHA-256 of the configuration of the vehicles of the other cars (identifier to hash), to check the participants of a hybrid replay; null: not checked.</summary>
    public IReadOnlyDictionary<string, string>? ParticipantVehicleSha256 { get; init; }

    public static ReplayEnvironment Current(
        string vehicleId, string stageId, string vehicleConfigSha256, string stageConfigSha256, int physicsHz,
        string physicsModelSignature = RacingGame.Physics.Contracts.PhysicsModelSignature.Legacy) =>
        new(vehicleId, stageId, vehicleConfigSha256, stageConfigSha256, physicsHz, ReplayHeader.CurrentSolverVersion, physicsModelSignature);
}

/// <summary>
/// Compare l'en-tête d'un replay à l'état courant. Un autre véhicule, un autre circuit ou une autre fréquence de physique
/// refusent le rejeu (les commandes n'auraient plus de sens), de même qu'une révision du solveur différente (le résultat
/// ne serait plus reproductible) ; une empreinte de véhicule ou de circuit différente, ou non vérifiable, l'autorise avec un
/// avertissement (le résultat peut dériver). Un autre mode de calcul (signature de grille différente) refuse aussi : le rejeu
/// ne serait plus celui de l'enregistrement. Changer un paramètre du bloc <c>physicsModel</c> donne un avertissement (empreinte du
/// véhicule), changer de mode donne un refus.
/// </summary>
public static class ReplayCompatibility
{
    public static ReplayVerdict Check(ReplayHeader header, ReplayEnvironment current, HybridReplayData? hybrid = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(current);

        List<string> refusals = [];
        if (!string.Equals(header.VehicleId, current.VehicleId, StringComparison.Ordinal))
            refusals.Add($"le replay a été enregistré avec le véhicule « {header.VehicleId} », pas « {current.VehicleId} »");
        if (!string.Equals(header.StageId, current.StageId, StringComparison.Ordinal))
            refusals.Add($"le replay a été enregistré sur le circuit « {header.StageId} », pas « {current.StageId} »");
        if (header.PhysicsHz != current.PhysicsHz)
            refusals.Add($"le replay est indexé à {header.PhysicsHz} Hz, la session tourne à {current.PhysicsHz} Hz");
        if (!string.Equals(header.SolverVersion, current.SolverVersion, StringComparison.Ordinal))
            refusals.Add($"le replay a été enregistré avec la révision {header.SolverVersion} du solveur, le jeu utilise la révision {current.SolverVersion}");
        if (!string.Equals(header.PhysicsModelSignature, current.PhysicsModelSignature, StringComparison.Ordinal))
            refusals.Add($"le replay a été enregistré avec le mode de calcul « {header.PhysicsModelSignature} », la session utilise « {current.PhysicsModelSignature} »");
        if (refusals.Count > 0)
            return new ReplayVerdict(ReplayVerdictKind.Refus, "Rejeu refusé : " + string.Join(" ; ", refusals) + ".");

        List<string> warnings = [];
        Fingerprint(warnings, "du véhicule", header.VehicleConfigSha256, current.VehicleConfigSha256);
        Fingerprint(warnings, "du circuit", header.StageConfigSha256, current.StageConfigSha256);
        if (hybrid is not null && current.ParticipantVehicleSha256 is { } shas)
            foreach (HybridParticipant participant in hybrid.Participants)
            {
                if (participant.ParticipantId == 0) continue;
                shas.TryGetValue(participant.VehicleId, out string? now);
                Fingerprint(warnings, $"du véhicule « {participant.VehicleId} » (participant {participant.ParticipantId})", participant.VehicleConfigSha256, now ?? "");
            }
        return warnings.Count == 0
            ? new ReplayVerdict(ReplayVerdictKind.Exact, "")
            : new ReplayVerdict(ReplayVerdictKind.Avertissement,
                "Rejeu possible, mais le résultat peut différer : " + string.Join(" ; ", warnings) + ".");
    }

    private static void Fingerprint(List<string> warnings, string what, string recorded, string current)
    {
        if (recorded.Length == 0 || current.Length == 0)
            warnings.Add($"empreinte {what} non vérifiable (absente du replay ou de l'état courant)");
        else if (!string.Equals(recorded, current, StringComparison.Ordinal))
            warnings.Add($"la configuration {what} a changé depuis l'enregistrement (empreinte SHA-256 différente)");
    }
}
