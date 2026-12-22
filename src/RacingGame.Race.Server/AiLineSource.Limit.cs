using System.Globalization;
using System.Text.Json;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>
/// Résolution du pilote à la limite d'un couple (plan 143, prompt 06, <c>contrat-fichiers.md</c>, § 5) : bloc <c>limit</c> du contenu ou du cache, sinon ligne optimisée
/// calculée sur place, sinon pilote historique. Tout se passe à la composition ; un plan résolu est gardé en mémoire par couple et par configuration.
/// </summary>
public sealed partial class AiLineSource
{
    /// <summary>Couloir de la ligne optimisée calculée sur place : celui de l'étape 1 du générateur, à 0,05 m de vibreur.</summary>
    public static readonly LimitCorridor ComputedSearchCorridor = new(.1f, .3f, .08f, .05f, true);

    private readonly LimitEnvelopeSource _envelopes;
    private readonly Dictionary<(string Stage, string Vehicle, string Compound, int Mass), LimitPlan?> _limits = [];

    /// <summary>Fichier de cache du bloc calculé sur place : le même format que le fichier de ligne, avec une partie historique vide.</summary>
    public string LimitCachePath(string stageId, string vehicleId) => Path.Combine(_cacheDirectory, stageId, vehicleId + ".limit.json");

    /// <summary>
    /// Le pilote à la limite du couple, ou nul pour le pilote historique. Dans l'ordre : spéciale ouverte ou verdict à jour dans le fichier de contenu, nul sans avertissement ; bloc
    /// utilisable du contenu puis du cache (cran 1 ou 2 selon son <see cref="LimitLine.Kind"/>) ; sinon avertissement et ligne optimisée calculée, écrite dans le cache ;
    /// enveloppe ou ligne impossible : avertissement et nul. Ne lève aucune exception sur un contenu faux.
    /// </summary>
    public LimitPlan? ResolveLimit(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(configuration);
        (string, string, string, int) key = (stageId, vehicleId, specs.TireCompoundName ?? "slick", (int)MathF.Round(specs.MassKg / 10f));
        lock (_gate)
        {
            if (_limits.TryGetValue(key, out LimitPlan? known)) return known;
            LimitPlan? plan = ResolveLimitNew(stage, stageId, vehicleId, in specs, configuration);
            _limits[key] = plan;
            return plan;
        }
    }

    private LimitPlan? ResolveLimitNew(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration)
    {
        DrivableCorridor free;
        try { free = new DrivableCorridor(stage, new CorridorOptions { KeepPinches = true }); }
        catch (InvalidOperationException exception)
        {
            WarnHistorical(stageId, vehicleId, $"circuit inutilisable ({exception.Message})");
            return null;
        }
        if (!free.IsLoop) return null;

        string? vehicleJson = _contentDiskPath($"vehicles/{vehicleId}/vehicle.json");
        string? physicsHash = null;
        if (vehicleJson is not null && File.Exists(vehicleJson))
        {
            try { physicsHash = LimitFingerprint.Physics(vehicleJson); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                WarnHistorical(stageId, vehicleId, $"vehicle.json illisible ({exception.Message})");
                return null;
            }
        }
        if (physicsHash is null)
        {
            WarnHistorical(stageId, vehicleId, "vehicle.json absent du contenu");
            return null;
        }
        LimitEnvelopeRecord? record = _envelopes.Resolve(vehicleId, in specs, configuration, out _);
        if (record is null)
        {
            WarnHistorical(stageId, vehicleId, "enveloppe impossible à mesurer");
            return null;
        }
        LimitEnvelope envelope;
        try { envelope = new LimitEnvelope(record.Data); }
        catch (ArgumentException exception)
        {
            WarnHistorical(stageId, vehicleId, $"enveloppe inutilisable ({exception.Message})");
            return null;
        }
        string signature = PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, PhysicsModelConfiguration.RevisionOf(configuration))]);
        string envelopeHash = LimitFingerprint.Envelope(record.Data);

        // Le fichier de contenu : illisible, pilote historique ; verdict à jour, pilote historique sans avertissement ; sinon son bloc.
        string? contentPath = _contentDiskPath($"stages/{stageId}/ai/{vehicleId}.line.json");
        string? contentWhy = Absent;
        if (contentPath is not null && File.Exists(contentPath))
        {
            if (TryLoad(contentPath) is not { } file)
            {
                WarnHistorical(stageId, vehicleId, "fichier de ligne illisible");
                return null;
            }
            if (file.LimitVerdict is { } verdict)
            {
                if (verdict.EndsWith(LimitFingerprint.Stamp(physicsHash, envelopeHash, LimitFingerprint.Course(free)), StringComparison.Ordinal)) return null;
                contentWhy = "verdict d'une autre révision ou d'un autre contenu";
            }
            if (file.Limit is { } block)
            {
                LimitPlan? plan = Accept(block, stage, vehicleId, in specs, physicsHash, signature, envelopeHash, envelope, LineOrigin.Content, out contentWhy);
                if (plan is not null) return plan;
            }
        }

        // Le cache : un bloc calculé sur place plus tôt.
        string cachePath = LimitCachePath(stageId, vehicleId);
        string? cacheWhy = Absent;
        if (File.Exists(cachePath))
        {
            if (TryLoad(cachePath)?.Limit is { } cached)
            {
                LimitPlan? plan = Accept(cached, stage, vehicleId, in specs, physicsHash, signature, envelopeHash, envelope, LineOrigin.Cache, out cacheWhy);
                if (plan is not null)
                {
                    // Un bloc de contenu présent mais refusé se signale à chaque fois, même quand le cache en a un autre.
                    if (contentWhy != Absent) WarnComputed(stageId, vehicleId, "contenu", contentWhy, cached: true);
                    return plan;
                }
            }
            else cacheWhy = "illisible";
        }

        // Aucun bloc utilisable : la ligne optimisée de l'étape 1 du générateur, aux parts communes, écrite dans le cache avec les révisions courantes.
        if (contentWhy != Absent) WarnComputed(stageId, vehicleId, "contenu", contentWhy, cached: false);
        else if (cacheWhy != Absent) WarnComputed(stageId, vehicleId, "cache", cacheWhy, cached: false);
        else WarnComputed(stageId, vehicleId, "contenu", Absent, cached: false);
        LimitLine? computed;
        try { computed = Compute(stage, in specs, envelope, physicsHash, signature, envelopeHash); }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            WarnHistorical(stageId, vehicleId, $"ligne optimisée impossible à calculer ({exception.Message})");
            return null;
        }
        LimitPlan? created = computed is null ? null : Accept(computed, stage, vehicleId, in specs, physicsHash, signature, envelopeHash, envelope, LineOrigin.Computed, out _);
        if (created is null)
        {
            WarnHistorical(stageId, vehicleId, "ligne optimisée inutilisable");
            return null;
        }
        try { LearnedLineFile.Save(cachePath, Carrier(stageId, vehicleId, signature, computed!)); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _warn?.Invoke($"IA : cache du bloc limit non inscriptible ({cachePath}) : {exception.Message}");
        }
        return created;
    }

    private const string Absent = "absent";

    /// <summary>Le plan d'un bloc s'il passe <see cref="LimitLine.Check"/>, sinon nul et la raison du refus.</summary>
    private static LimitPlan? Accept(LimitLine block, StageSetup stage, string vehicleId, in VehicleSpecs specs, string physicsHash, string signature, string envelopeHash, LimitEnvelope envelope, LineOrigin origin, out string? why)
    {
        LimitStatus status;
        DrivableCorridor? drive = null;
        try
        {
            drive = new DrivableCorridor(stage, block.DriveCorridor.ToOptions(in specs));
            status = LimitLine.Check(block, drive, in specs, physicsHash, signature, envelopeHash);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or NullReferenceException)
        {
            status = LimitStatus.BadSchema;
        }
        if (status != LimitStatus.Usable)
        {
            why = Describe(status, block);
            return null;
        }
        why = null;
        return LimitPlan.Create(block, drive!, envelope, in specs, origin, ColdTirePlateau.Of(vehicleId));
    }

    /// <summary>Le statut, avec la révision en cause quand c'est elle.</summary>
    private static string Describe(LimitStatus status, LimitLine block)
    {
        if (status != LimitStatus.StaleRevision) return status.ToString();
        LimitRevisions have = block.Revisions, now = LimitRevisions.Current;
        List<string> causes = [];
        if (have.Probe != now.Probe) causes.Add(string.Create(CultureInfo.InvariantCulture, $"Probe {have.Probe}, courante {now.Probe}"));
        if (have.Optimizer != now.Optimizer) causes.Add(string.Create(CultureInfo.InvariantCulture, $"Optimizer {have.Optimizer}, courante {now.Optimizer}"));
        if (have.Pilot != now.Pilot) causes.Add(string.Create(CultureInfo.InvariantCulture, $"Pilot {have.Pilot}, courante {now.Pilot}"));
        return $"{status} : révision {string.Join(", ", causes)}";
    }

    private static LearnedLine? TryLoad(string path)
    {
        try { return LearnedLineFile.Load(path); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or UnauthorizedAccessException) { return null; }
    }

    private void WarnComputed(string stageId, string vehicleId, string where, string? why, bool cached) =>
        _warn?.Invoke($"IA : pas de bloc limit à jour pour {vehicleId} sur {stageId} ({where} : {why}) ; "
            + (cached ? "bloc calculé sur place gardé dans le cache" : "ligne optimisée calculée sur place (quelques secondes), rythme réduit")
            + $". Régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-limit --stage {stageId} --vehicle {vehicleId}");

    private void WarnHistorical(string stageId, string vehicleId, string why) =>
        _warn?.Invoke($"IA : pilote à la limite impossible pour {vehicleId} sur {stageId} ({why}) ; pilote historique. "
            + $"Régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-limit --stage {stageId} --vehicle {vehicleId}");

    /// <summary>
    /// Ligne optimisée, non affinée, aux parts communes (<see cref="LimitLevel.CommonUse"/>) : couloir de recherche et ligne de l'étape 1 du générateur. Nul si le bloc obtenu
    /// ne se contrôle pas (nombre de nœuds différent entre les couloirs).
    /// </summary>
    private static LimitLine? Compute(StageSetup stage, in VehicleSpecs specs, LimitEnvelope envelope, string physicsHash, string signature, string envelopeHash)
    {
        LimitCorridor search = ComputedSearchCorridor, driveOptions = search with { InsetMeters = 0f };
        DrivableCorridor searchCorridor = new(stage, search.ToOptions(in specs)), drive = new(stage, driveOptions.ToOptions(in specs));
        (RacingLine line, _) = LimitLineOptimizer.Optimize(RacingLine.Constant(searchCorridor, 0f), envelope, new LimitLineOptions { InsetMeters = 0f, YawAccelerationCost = 2e-6f });
        if (line.Offsets.Count != drive.Count) return null;
        float[] ones = new float[drive.Count];
        Array.Fill(ones, 1f);
        return new LimitLine
        {
            Revisions = LimitRevisions.Current, Kind = LimitKind.Optimized, PhysicsHash = physicsHash, ModelSignature = signature, CourseHash = LimitFingerprint.Course(drive),
            EnvelopeHash = envelopeHash, Compound = specs.TireCompoundName, MassKg = specs.MassKg, SearchCorridor = search, DriveCorridor = driveOptions,
            Use = LimitLevel.CommonUse, HybridKilojoules = specs.Hybrid is not null ? LimitLine.DefaultHybridKilojoules : 0f, OffsetsMeters = [.. line.Offsets], SpeedScale = ones, BrakeScale = (float[])ones.Clone(),
        };
    }

    /// <summary>Fichier de cache du bloc : une ligne apprise sans partie historique, qui ne sert qu'à porter le bloc.</summary>
    private static LearnedLine Carrier(string stageId, string vehicleId, string signature, LimitLine block) => new()
    {
        StageId = stageId, VehicleId = vehicleId, SourceHash = "", ModelSignature = signature, Learned = false, NodeCount = 0, LineOffsetsMeters = [], SpeedScale = [],
        Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f), Limit = block,
    };
}
