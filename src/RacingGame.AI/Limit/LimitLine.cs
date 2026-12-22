using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.AI.Limit;

/// <summary>Cran du pilote à la limite : 1 = ligne raffinée, 2 = ligne optimisée.</summary>
public enum LimitKind { Refined, Optimized }

/// <summary>Résultat de <see cref="LimitLine.Check"/>, dans l'ordre des contrôles.</summary>
public enum LimitStatus { Usable, BadSchema, StaleRevision, StalePhysics, StaleCourse, StaleEnvelope, OtherConfiguration }

/// <summary>Couloir d'une ligne « pilote à la limite », réduit à ce que la ligne enregistre.</summary>
public sealed record LimitCorridor(float InsetMeters, float ObstacleGapMeters, float MaxStepMeters, float MaxCurbHeightMeters, bool AllowCurbs)
{
    /// <summary>Options du couloir pour une voiture : la marge du centre est la demi-largeur de la voiture plus <see cref="InsetMeters"/>.</summary>
    public CorridorOptions ToOptions(in VehicleSpecs specs) => new()
    {
        EdgeMarginMeters = TrackLimitsExtensions.CarHalfWidthMeters(in specs) + InsetMeters,
        KeepPinches = true,
        KeepEdges = true,
        ObstacleGapMeters = ObstacleGapMeters,
        MaxStepMeters = MaxStepMeters,
        MaxCurbHeightMeters = MaxCurbHeightMeters,
        DrivableMaterials = AllowCurbs ? [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb] : [SurfaceMaterialId.Asphalt],
    };
}

/// <summary>
/// Ligne d'un couple voiture et circuit « pilote à la limite » (<c>contrat-fichiers.md</c>, § 1 et 5) : décalages, échelles et usage de l'enveloppe, avec
/// les empreintes qui disent si elle reste valable.
/// </summary>
public sealed record LimitLine
{
    public required LimitRevisions Revisions { get; init; }
    public LimitKind Kind { get; init; }
    /// <summary>Empreinte de <c>physicsModel</c> et <c>physics</c> (<see cref="LimitFingerprint.Physics"/>).</summary>
    public required string PhysicsHash { get; init; }
    public required string ModelSignature { get; init; }
    /// <summary>Empreinte du couloir rebâti (<see cref="LimitFingerprint.Course"/>).</summary>
    public required string CourseHash { get; init; }
    public required string EnvelopeHash { get; init; }
    public string? Compound { get; init; }
    public float MassKg { get; init; }
    /// <summary>Couloir de la recherche de la ligne.</summary>
    public required LimitCorridor SearchCorridor { get; init; }
    /// <summary>Couloir du pilote : <see cref="LimitCorridor.InsetMeters"/> nul.</summary>
    public required LimitCorridor DriveCorridor { get; init; }
    public LimitUse Use { get; init; }
    public float SlipTarget { get; init; } = .08f;
    /// <summary>Énergie tirée du stockage hybride par tour, en kJ (<see cref="LimitGains.HybridKilojoules"/>) ; 0 pour une voiture sans hybride et pour les fichiers qui ne le disent pas.</summary>
    public float HybridKilojoules { get; init; }
    /// <summary>Énergie de départ d'une voiture à hybride sans réglage importé (génération et cran 2), en kJ par tour ; 0 pour les autres.</summary>
    public const float DefaultHybridKilojoules = 245f;
    public required float[] OffsetsMeters { get; init; }
    public required float[] SpeedScale { get; init; }
    public required float[] BrakeScale { get; init; }
    /// <summary>Tours validés dans les conditions du jeu.</summary>
    public double[] ValidationLapSeconds { get; init; } = [];
    /// <summary>Pneus à mi-fenêtre, pour la comparaison à la pole.</summary>
    public double[] HotLapSeconds { get; init; } = [];
    public bool WetValidated { get; init; }

    /// <summary>Gains du pilote qui portent sur la ligne : cible de glissement et énergie hybride.</summary>
    public LimitGains ToGains() => new() { SlipTarget = SlipTarget, HybridKilojoules = HybridKilojoules };

    /// <summary>Réglages du pilote : les trois tableaux, sans copie.</summary>
    public LimitTuning ToTuning() => new()
    {
        OffsetsMeters = OffsetsMeters,
        SpeedScale = SpeedScale,
        BrakeScale = BrakeScale,
    };

    /// <summary>
    /// Contrôle le bloc contre le couloir courant et la configuration donnée. Dans l'ordre : schéma (tailles, valeurs finies, parts, cible de glissement, énergie
    /// hybride, tours validés), révision, physique ou signature, couloir, enveloppe, configuration (gomme, masse). Ne lève jamais d'exception sur un contenu faux.
    /// </summary>
    public static LimitStatus Check(LimitLine line, DrivableCorridor drive, in VehicleSpecs specs, string physicsHash, string modelSignature, string envelopeHash)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(drive);
        int count = drive.Count;
        if (!drive.IsLoop || line.OffsetsMeters.Length != count || line.SpeedScale.Length != count || line.BrakeScale.Length != count
            || !AllFinite(line.OffsetsMeters) || !AllFinite(line.SpeedScale) || !AllFinite(line.BrakeScale) || !UseInRange(line.Use) || !GainsInRange(line))
            return LimitStatus.BadSchema;
        if (line.Revisions != LimitRevisions.Current) return LimitStatus.StaleRevision;
        if (!string.Equals(line.PhysicsHash, physicsHash, StringComparison.Ordinal) || !string.Equals(line.ModelSignature, modelSignature, StringComparison.Ordinal))
            return LimitStatus.StalePhysics;
        if (!string.Equals(line.CourseHash, LimitFingerprint.Course(drive), StringComparison.Ordinal)) return LimitStatus.StaleCourse;
        if (!string.Equals(line.EnvelopeHash, envelopeHash, StringComparison.Ordinal)) return LimitStatus.StaleEnvelope;
        float mass = specs.MassKg;
        if (!string.Equals(line.Compound, specs.TireCompoundName, StringComparison.Ordinal)
            || !(mass >= .98f * line.MassKg && mass <= 1.01f * line.MassKg))
            return LimitStatus.OtherConfiguration;
        return LimitStatus.Usable;
    }

    private static bool AllFinite(float[] values)
    {
        foreach (float value in values)
            if (!float.IsFinite(value)) return false;
        return true;
    }

    private static bool UseInRange(LimitUse use) =>
        InRange(use.Lateral) && InRange(use.Brake) && InRange(use.Drive) && InRange(use.Trail);

    private static bool InRange(float value) => value > 0f && value <= 1f;

    /// <summary>Réglages que le pilote lit tels quels : une cible de glissement hors de ]0, 1], une énergie hybride négative ou non finie et un tour validé nul, négatif ou non fini donnent des commandes ou un niveau faux, sans exception.</summary>
    private static bool GainsInRange(LimitLine line)
    {
        if (!InRange(line.SlipTarget) || !float.IsFinite(line.HybridKilojoules) || line.HybridKilojoules < 0f) return false;
        foreach (double seconds in line.ValidationLapSeconds)
            if (!double.IsFinite(seconds) || seconds <= 0d) return false;
        return true;
    }
}
