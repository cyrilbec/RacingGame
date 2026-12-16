using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Replay;

/// <summary>Qui a produit les commandes enregistrées.</summary>
public enum ReplayOrigin : byte { Player = 0, VirtualDriver = 1, Other = 2 }

/// <summary>Résultat de la course d'origine, pour détecter une dérive au rejeu : chrono, portes franchies, pose finale.</summary>
public readonly record struct ReplayIntegrity(
    double ElapsedSeconds, int CheckpointsPassed, Vector3 FinalPosition, Quaternion FinalOrientation)
{
    /// <summary>Résultat lu sur la dernière publication d'une session.</summary>
    public static ReplayIntegrity FromStep(in PublishedStep step) => new(
        step.Stage.ElapsedSeconds, step.Stage.CheckpointsPassed,
        step.Vehicle.State.PositionMeters, step.Vehicle.State.Orientation);
}

/// <summary>
/// Métadonnées d'un replay. Les identifiants et les empreintes sont fournis par l'appelant : le noyau ne connaît ni
/// l'emplacement des packages ni la façon de les charger.
/// </summary>
public sealed record ReplayHeader
{
    /// <summary>Version du format du fichier ; renseignée à la lecture, ignorée à l'écriture (toujours la version courante).</summary>
    public int FormatVersion { get; init; } = ReplayFile.CurrentFormatVersion;
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    /// <summary>SHA-256 hexadécimal de la configuration du véhicule ; vide si inconnu.</summary>
    public string VehicleConfigSha256 { get; init; } = "";
    /// <summary>SHA-256 hexadécimal de la configuration du circuit ; vide si inconnu.</summary>
    public string StageConfigSha256 { get; init; } = "";
    /// <summary>Version d'assembly de <c>RacingGame.Physics</c> au moment de l'enregistrement.</summary>
    public string SolverVersion { get; init; } = CurrentSolverVersion;
    /// <summary>
    /// Mode de calcul de la session (<see cref="PhysicsModelSignature"/>) : <c>legacy</c> pour une grille historique, ce que lit un fichier
    /// d'avant la version 4 du format. Un rejeu dont la signature diffère de celle de la session est refusé.
    /// </summary>
    public string PhysicsModelSignature { get; init; } = RacingGame.Physics.Contracts.PhysicsModelSignature.Legacy;
    /// <summary>Livrée du véhicule du joueur à l'enregistrement (identifiant du manifeste) ; vide : livrée par défaut, ce que lit un fichier d'avant la version 6. Présentation seulement : jamais comparée ni lue par le solveur.</summary>
    public string LiveryId { get; init; } = "";
    /// <summary>Fréquence de physique de la session, en Hz ; les commandes sont indexées par pas de cette fréquence.</summary>
    public required int PhysicsHz { get; init; }
    public ReplayOrigin Origin { get; init; } = ReplayOrigin.Other;
    /// <summary>Mode de dégâts de la session ; le rejeu le réapplique au solveur.</summary>
    public DamageMode Damage { get; init; } = DamageMode.Off;
    /// <summary>Paramètres libres du pilote (par exemple rythme de l'IA), texte contre texte.</summary>
    public IReadOnlyDictionary<string, string> DriverParameters { get; init; } = new Dictionary<string, string>();
    public ReplayIntegrity? Integrity { get; init; }

    public static string CurrentSolverVersion { get; } = SolverRevision.Current.ToString(CultureInfo.InvariantCulture);
}
