using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>Résultat du contrôle d'une ligne apprise contre le contenu et le modèle courants (<see cref="LearnedLineFile.Check"/>).</summary>
public enum LineStatus { Usable, StaleSource, StaleModel, NodeMismatch, BadSchema }

/// <summary>Ligne apprise d'un véhicule sur un circuit (<c>content/stages/&lt;circuit&gt;/ai/&lt;véhicule&gt;.line.json</c>) : décalages, échelle de vitesse et rythme validés.</summary>
public sealed record LearnedLine
{
    /// <summary>Version 2 : bloc <see cref="Limit"/> du pilote à la limite et son verdict ; la version 1 se lit avec <see cref="Limit"/> nul.</summary>
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public required string StageId { get; init; }
    public required string VehicleId { get; init; }
    /// <summary>Empreinte de ce qui change la conduite dans <c>vehicle.json</c> et <c>stage.json</c> (<see cref="OptimalTrajectoryFile.ComputeSourceHash"/>).</summary>
    public required string SourceHash { get; init; }
    /// <summary>Signature du mode de calcul de la voiture (<see cref="PhysicsModelSignature"/>).</summary>
    public required string ModelSignature { get; init; }
    /// <summary>Vrai pour une recherche <see cref="OptimalLapMethod.Learning"/>, faux pour un repli.</summary>
    public bool Learned { get; init; }
    public TrackLimits Limits { get; init; } = TrackLimits.Curbs;
    public int NodeCount { get; init; }
    public required float[] LineOffsetsMeters { get; init; }
    public required float[] SpeedScale { get; init; }
    /// <summary>Rythme validé, marge comprise.</summary>
    public float Pace { get; init; }
    /// <summary>Rythme rendu par la recherche, avant la marge.</summary>
    public float SearchPace { get; init; }
    public int WarmupLaps { get; init; }
    public required DriverCapability Capability { get; init; }
    public double SearchLapSeconds { get; init; }
    public double RegularLapSeconds { get; init; }
    public int Iterations { get; init; }
    public double[] ValidationLapSeconds { get; init; } = [];
    /// <summary>Pilote à la limite (version 2) ; nul pour une ligne de version 1 ou sans bloc.</summary>
    public LimitLine? Limit { get; init; }
    /// <summary>Raison pour laquelle l'outil n'a pas livré de bloc <see cref="Limit"/> ; nul sinon.</summary>
    public string? LimitVerdict { get; init; }

    /// <summary>La ligne sur le couloir de la règle <see cref="Limits"/>.</summary>
    public RacingLine LineOn(StageSetup stage, in VehicleSpecs specs) =>
        new(new DrivableCorridor(stage, Limits.ToCorridorOptions(in specs)), LineOffsetsMeters);

    /// <summary>Un pilote sur cette ligne, freinage à <see cref="SpeedProfile.RobustBrakeFraction"/> comme la recherche qui l'a validée.</summary>
    public AiDriver CreateDriver(StageSetup stage, in VehicleSpecs specs) =>
        new(in specs, LineOn(stage, in specs), Capability, Pace, SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction);
}
