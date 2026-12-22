using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>D'où vient la ligne résolue d'un couple circuit et véhicule.</summary>
public enum LineOrigin { Content, Cache, Computed }

/// <summary>
/// Résolution de la ligne d'une IA (plan 141, contrat-ligne.md, § 5) : fichier de contenu à jour, sinon fichier de cache à jour, sinon repli calculé
/// puis écrit dans le cache. Tout se passe à la composition ; une ligne résolue est gardée en mémoire par couple.
/// </summary>
public sealed partial class AiLineSource
{
    /// <summary>Rythme du repli (ligne non apprise).</summary>
    public const float FallbackPace = .9f;
    /// <summary>Part de la ligne optimisée gardée par le repli.</summary>
    public const float FallbackLineBlend = .6f;

    private readonly Func<string, string?> _contentDiskPath;
    private readonly string _cacheDirectory;
    private readonly Action<string>? _warn;
    private readonly Dictionary<(string Stage, string Vehicle), (LearnedLine Line, LineOrigin Origin)> _resolved = [];
    private readonly Lock _gate = new();

    /// <param name="envelopes">Source des enveloppes du pilote à la limite ; nul : une source sur le même contenu, dont le cache est sous <paramref name="cacheDirectory"/>.</param>
    public AiLineSource(Func<string, string?> contentDiskPath, string cacheDirectory, Action<string>? warn = null, LimitEnvelopeSource? envelopes = null)
    {
        ArgumentNullException.ThrowIfNull(contentDiskPath);
        ArgumentException.ThrowIfNullOrEmpty(cacheDirectory);
        _contentDiskPath = contentDiskPath;
        _cacheDirectory = cacheDirectory;
        _warn = warn;
        _envelopes = envelopes ?? new LimitEnvelopeSource(contentDiskPath, cacheDirectory, warn: warn);
    }

    /// <summary>Dossier de cache par défaut : données locales de l'utilisateur.</summary>
    public static string DefaultCacheDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RacingGame", "ai-lines");

    public LearnedLine Resolve(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration, out LineOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(configuration);
        lock (_gate)
        {
            if (_resolved.TryGetValue((stageId, vehicleId), out var known))
            {
                origin = known.Origin;
                return known.Line;
            }
            LearnedLine line = ResolveNew(stage, stageId, vehicleId, in specs, configuration, out origin);
            _resolved[(stageId, vehicleId)] = (line, origin);
            return line;
        }
    }

    private LearnedLine ResolveNew(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration, out LineOrigin origin)
    {
        string? vehicleJson = _contentDiskPath($"vehicles/{vehicleId}/vehicle.json");
        string? stageJson = _contentDiskPath($"stages/{stageId}/stage.json");
        string? hash = null, signature = null, contentVerdict = null;
        string cachePath = Path.Combine(_cacheDirectory, stageId, vehicleId + ".line.json");
        if (vehicleJson is not null && stageJson is not null && File.Exists(vehicleJson) && File.Exists(stageJson))
        {
            try { hash = OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, stageJson); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Fichier verrouillé ou disparu entre le test d'existence et la lecture : pas d'empreinte, donc repli sans cache.
                _warn?.Invoke($"IA : contenu de {vehicleId} ou de {stageId} illisible : {exception.Message}");
            }
        }
        if (hash is not null)
        {
            signature = PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, PhysicsModelConfiguration.RevisionOf(configuration))]);
            string? contentPath = _contentDiskPath($"stages/{stageId}/ai/{vehicleId}.line.json");
            if (contentPath is not null && File.Exists(contentPath))
            {
                LineStatus status = Verdict(contentPath, stage, in specs, hash, signature, out LearnedLine? line);
                if (status == LineStatus.Usable) { origin = LineOrigin.Content; return line!; }
                contentVerdict = status.ToString();
            }
            if (File.Exists(cachePath))
            {
                LineStatus status = Verdict(cachePath, stage, in specs, hash, signature, out LearnedLine? line);
                if (status == LineStatus.Usable)
                {
                    // Un fichier de contenu présent mais refusé se signale à chaque fois, même quand le cache a gardé le repli.
                    if (contentVerdict is not null) WarnFallback(stageId, vehicleId, contentVerdict);
                    origin = LineOrigin.Cache;
                    return line!;
                }
            }
        }

        WarnFallback(stageId, vehicleId, contentVerdict ?? "absente");
        LearnedLine fallback = Fallback(stage, stageId, vehicleId, in specs, hash ?? "", signature ?? "");
        if (hash is not null)
        {
            try { LearnedLineFile.Save(cachePath, fallback); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _warn?.Invoke($"IA : cache de ligne illisible ou non inscriptible ({cachePath}) : {exception.Message}");
            }
        }
        origin = LineOrigin.Computed;
        return fallback;
    }

    private void WarnFallback(string stageId, string vehicleId, string verdict) =>
        _warn?.Invoke($"IA : pas de ligne apprise à jour pour {vehicleId} sur {stageId} ({verdict}) ; ligne de repli, rythme réduit. "
            + $"Régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-lines --stage {stageId} --vehicle {vehicleId}");

    private static LineStatus Verdict(string path, StageSetup stage, in VehicleSpecs specs, string hash, string signature, out LearnedLine? line)
    {
        try { line = LearnedLineFile.Load(path); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            line = null;
            return LineStatus.BadSchema;
        }
        return LearnedLineFile.Check(line, stage, in specs, hash, signature);
    }

    /// <summary>Ligne de repli d'un couple (ligne non apprise), accessible à l'outil de génération pour la partie historique d'un fichier.</summary>
    public static LearnedLine Fallback(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, string hash, string signature)
    {
        DriverCapability capability = DriverCapabilityProbe.Measure(in specs);
        DrivableCorridor corridor = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
        float[] offsets = [.. LineOptimizer.Optimize(corridor, capability).Line.Offsets.Select(offset => offset * FallbackLineBlend)];
        float[] scale = new float[offsets.Length];
        Array.Fill(scale, 1f);
        return new LearnedLine
        {
            StageId = stageId, VehicleId = vehicleId, SourceHash = hash, ModelSignature = signature, Learned = false, Limits = TrackLimits.Curbs,
            NodeCount = offsets.Length, LineOffsetsMeters = offsets, SpeedScale = scale, Pace = FallbackPace, SearchPace = FallbackPace, Capability = capability,
        };
    }
}
