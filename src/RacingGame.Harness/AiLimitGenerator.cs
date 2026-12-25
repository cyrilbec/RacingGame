using System.Globalization;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Réglages de la génération d'un couple (<c>contrat-generation.md</c>, § 3) ; les valeurs par défaut sont celles du contrat.</summary>
public sealed record AiLimitOptions
{
    public float[] KerbHeights { get; init; } = [.10f, .07f, .05f];
    public LimitUse FirstUse { get; init; } = new(.92f, .65f, 1f, .60f);
    public int ProbeLaps { get; init; } = 3;
    public int CoarseGenerations { get; init; } = 40;
    public int CoarseLaps { get; init; } = 3;
    public int Population { get; init; } = 15;
    public int Elites { get; init; } = 5;
    public int PartsLaps { get; init; } = 10;
    public float[] PartsLateral { get; init; } = [.90f, .92f, .95f, .97f, 1f];
    public float[] PartsBrake { get; init; } = [.65f, .72f];
    public float[] PartsTrail { get; init; } = [.60f, .70f];
    public int FineGenerations { get; init; } = 20;
    public int FineLaps { get; init; } = 4;
    public float FineLineSpreadMeters { get; init; } = .12f;
    public float FineSpeedSpread { get; init; } = .012f;
    public float FineBrakeSpread { get; init; } = .04f;
    /// <summary>Générations sans gain d'au moins <see cref="MinGainSeconds"/> avant de resserrer le tirage, puis d'arrêter l'affinage large et l'affinage fin (0 : jamais).</summary>
    public int CoarsePatience { get; init; } = 6;
    public int FinePatience { get; init; } = 4;
    public double MinGainSeconds { get; init; } = .02;
    public int ValidationLaps { get; init; } = 10;
    public int HotLaps { get; init; } = 3;
    public ulong Seed { get; init; } = 1;
    public int Threads { get; init; } = Math.Max(1, Environment.ProcessorCount - 1);
    public float FailureOffLineMeters { get; init; } = 6f;
    public float MaxSimulatedSeconds { get; init; } = 300f;
    /// <summary>Ignore le bloc affiné déjà livré : le couple repart de zéro même s'il pourrait partir à chaud. N'entre pas dans <see cref="Key"/> : il ne change pas ce que dit un état.</summary>
    public bool FromScratch { get; init; }

    /// <summary>Les quatre parts, en notation invariante.</summary>
    public static string Show(LimitUse use) => string.Create(CultureInfo.InvariantCulture, $"({use.Lateral:0.###} ; {use.Brake:0.###} ; {use.Drive:0.###} ; {use.Trail:0.###})");

    /// <summary>Ce qui change le résultat : un état écrit avec d'autres valeurs n'est pas repris. Le nombre de fils n'y entre pas (résultat indépendant).</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture,
        $"{string.Join(',', KerbHeights)}|{Show(FirstUse)}|{ProbeLaps}|{CoarseGenerations}x{CoarseLaps}|{Population}/{Elites}|{PartsLaps}|{string.Join(',', PartsLateral)}|{string.Join(',', PartsBrake)}|{string.Join(',', PartsTrail)}|{FineGenerations}x{FineLaps}|{FineLineSpreadMeters}/{FineSpeedSpread}/{FineBrakeSpread}|{ValidationLaps}|{HotLaps}|{Seed}|{FailureOffLineMeters}|{MaxSimulatedSeconds}|{CoarsePatience}/{FinePatience}/{MinGainSeconds}");
}

/// <summary>Réglages importés d'un affinage fait ailleurs : le couple saute les étapes 2 et 3.</summary>
public sealed record AiLimitImport(LimitTuning Tuning, LimitUse Use, LimitCorridor Search, LimitCorridor Drive, float SlipTarget = .08f, float HybridKilojoules = 0f);

/// <summary>Un couple circuit et véhicule à traiter, avec tout ce qu'il faut pour le calculer sans entrée-sortie.</summary>
public sealed record AiLimitJob
{
    public required string StageId { get; init; }
    public required string VehicleId { get; init; }
    public required StageSetup Stage { get; init; }
    public required VehicleSpecs Specs { get; init; }
    public required string PhysicsHash { get; init; }
    public required string ModelSignature { get; init; }
    public required LimitEnvelopeRecord Envelope { get; init; }
    /// <summary>Partie historique du fichier (pilote historique) : reprise telle quelle dans le fichier livré.</summary>
    public required LearnedLine Historical { get; init; }
    /// <summary>Fichier livré actuellement, ou nul.</summary>
    public LearnedLine? Existing { get; init; }
    public AiLimitImport? Import { get; init; }
    public AiLimitOptions Options { get; init; } = new();
    /// <summary>Refait même un couple utilisable.</summary>
    public bool Force { get; init; }
    /// <summary>Calculs de simulation ; nul : les vrais (<see cref="AiLimitEngine"/>). Remplacé par des relais factices dans les tests.</summary>
    public IAiLimitEngine? Engine { get; init; }
    /// <summary>Relevé des générations de l'affinage, lu par <c>tools/ai_learning</c> ; nul : rien n'est écrit.</summary>
    public AiLimitTrace? Trace { get; init; }
    /// <summary>Ce que le calcul fait à l'instant, pour la même fenêtre ; nul : rien n'est écrit.</summary>
    public AiLimitLive? Live { get; init; }
    /// <summary>Appelé quand le calcul du couple commence, s'il n'est pas à jour.</summary>
    public Action? Started { get; init; }
}

public enum AiLimitOutcome { Delivered, Skipped, Verdict, Error }

/// <summary>Résultat d'un couple : le fichier à écrire (nul si le couple est sauté ou en erreur), ce qu'on peut dire de la génération et sa durée propre (renseignée par <see cref="AiLimitGenerator.RunAll"/>).</summary>
public sealed record AiLimitResult(AiLimitOutcome Outcome, LearnedLine? Line, string Reason, TimeSpan Elapsed = default);

/// <summary>Où l'état de chaque couple est gardé : fichier pour l'outil, mémoire pour les tests.</summary>
public interface IAiLimitStore
{
    AiLimitState? LoadState(AiLimitJob job);
    void SaveState(AiLimitJob job, AiLimitState state);
}

/// <summary>
/// Génération du bloc « pilote à la limite » d'un couple circuit et véhicule, sans entrée-sortie (plan 143, prompt 04) : cœur de <c>--ai-limit</c>.
/// Les étapes sont celles de <c>contrat-generation.md</c>, § 3 ; l'état est écrit à chaque génération d'un affinage et à chaque étape, puis relu à la reprise.
/// </summary>
public static partial class AiLimitGenerator
{
    /// <summary>Marque des révisions et empreintes courantes, écrite à la fin d'un verdict : un verdict qui la porte est à jour.</summary>
    public static string Stamp(AiLimitJob job) => LimitFingerprint.Stamp(job.PhysicsHash, LimitFingerprint.Envelope(job.Envelope.Data), FreeCourse(job));

    private static string FreeCourse(AiLimitJob job) => LimitFingerprint.Course(new DrivableCorridor(job.Stage, new CorridorOptions { KeepPinches = true }));

    /// <summary>Le couple est-il à jour : bloc utilisable, ou verdict portant les révisions et empreintes courantes.</summary>
    public static bool IsCurrent(AiLimitJob job)
    {
        if (job.Existing is not { } existing) return false;
        if (existing.Limit is { } block)
        {
            DrivableCorridor drive = new(job.Stage, block.DriveCorridor.ToOptions(job.Specs));
            return LimitLine.Check(block, drive, job.Specs, job.PhysicsHash, job.ModelSignature, LimitFingerprint.Envelope(job.Envelope.Data)) == LimitStatus.Usable;
        }
        return existing.LimitVerdict is { } verdict && verdict.EndsWith(Stamp(job), StringComparison.Ordinal);
    }

    /// <param name="scheduler">Ordonnanceur commun à plusieurs couples en cours : il borne les fils de tous leurs calculs parallèles ; nul : le pool, borné par <see cref="AiLimitOptions.Threads"/>.</param>
    public static AiLimitResult Run(AiLimitJob job, IAiLimitStore store, Action<string>? log = null, CancellationToken cancel = default, TaskScheduler? scheduler = null)
    {
        string name = $"{job.StageId} {job.VehicleId}";
        if (!job.Force && IsCurrent(job))
        {
            log?.Invoke($"{name} : à jour, sauté");
            return new AiLimitResult(AiLimitOutcome.Skipped, null, "à jour");
        }
        job.Started?.Invoke();
        Pair pair = new(job, store, log, cancel, scheduler);
        bool finished = false;
        LearnedLine line;
        bool delivered;
        string reason;
        try { (line, delivered, reason) = pair.Run(); finished = true; }
        finally { job.Live?.End(finished); }
        job.Trace?.End(reason);
        return new AiLimitResult(delivered ? AiLimitOutcome.Delivered : AiLimitOutcome.Verdict, line, reason);
    }
}
