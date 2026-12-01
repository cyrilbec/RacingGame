namespace RacingGame.Session.Replay;

public enum ReplayVerdictKind { Exact, Avertissement, Refus }

/// <summary>Décision de rejeu et, sauf si <see cref="ReplayVerdictKind.Exact"/>, la raison en français.</summary>
public readonly record struct ReplayVerdict(ReplayVerdictKind Kind, string Message)
{
    public bool CanReplay => Kind != ReplayVerdictKind.Refus;
}

/// <summary>État courant à comparer à l'en-tête d'un replay ; empreintes vides si inconnues.</summary>
public sealed record ReplayEnvironment(
    string VehicleId, string StageId, string VehicleConfigSha256, string StageConfigSha256, int PhysicsHz,
    string SolverVersion)
{
    public static ReplayEnvironment Current(
        string vehicleId, string stageId, string vehicleConfigSha256, string stageConfigSha256, int physicsHz) =>
        new(vehicleId, stageId, vehicleConfigSha256, stageConfigSha256, physicsHz, ReplayHeader.CurrentSolverVersion);
}

/// <summary>
/// Compare l'en-tête d'un replay à l'état courant. Un autre véhicule, un autre circuit ou une autre fréquence de physique
/// refusent le rejeu (les commandes n'auraient plus de sens), de même qu'une révision du solveur différente (le résultat
/// ne serait plus reproductible) ; une empreinte de véhicule ou de circuit différente, ou non vérifiable, l'autorise avec un
/// avertissement (le résultat peut dériver).
/// </summary>
public static class ReplayCompatibility
{
    public static ReplayVerdict Check(ReplayHeader header, ReplayEnvironment current)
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
        if (refusals.Count > 0)
            return new ReplayVerdict(ReplayVerdictKind.Refus, "Rejeu refusé : " + string.Join(" ; ", refusals) + ".");

        List<string> warnings = [];
        Fingerprint(warnings, "du véhicule", header.VehicleConfigSha256, current.VehicleConfigSha256);
        Fingerprint(warnings, "du circuit", header.StageConfigSha256, current.StageConfigSha256);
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
