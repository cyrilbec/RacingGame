using System.Globalization;
using RacingGame.AI.Limit;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>
/// Résolution de l'enveloppe d'un véhicule et d'une gomme (plan 143, <c>contrat-fichiers.md</c>, § 2) : fichier de contenu à jour, sinon fichier de cache à
/// jour, sinon mesure puis écriture du cache. Un fichier périmé ou illisible donne un avertissement et une mesure, jamais une exception.
/// </summary>
public sealed class LimitEnvelopeSource
{
    private readonly Func<string, string?> _contentDiskPath;
    private readonly string _cacheDirectory;
    private readonly Func<VehicleSpecs, LimitEnvelopeData?> _measure;
    private readonly Action<string>? _warn;
    private readonly Dictionary<(string Vehicle, string Compound, int Mass), (LimitEnvelopeRecord? Record, LineOrigin Origin)> _resolved = [];
    private readonly Lock _gate = new();

    /// <param name="contentDiskPath">Chemin disque d'un fichier du contenu, ou nul.</param>
    /// <param name="cacheDirectory">Dossier de cache ; les enveloppes sont sous <c>envelopes/</c>.</param>
    /// <param name="measure">Mesure injectée ; par défaut <see cref="LimitEnvelopeProbe"/>. Nul : mesure impossible.</param>
    public LimitEnvelopeSource(Func<string, string?> contentDiskPath, string cacheDirectory, Func<VehicleSpecs, LimitEnvelopeData?>? measure = null, Action<string>? warn = null)
    {
        ArgumentNullException.ThrowIfNull(contentDiskPath);
        ArgumentException.ThrowIfNullOrEmpty(cacheDirectory);
        _contentDiskPath = contentDiskPath;
        _cacheDirectory = cacheDirectory;
        _measure = measure ?? (specs => LimitEnvelopeProbe.Measure(specs).Data);
        _warn = warn;
    }

    /// <summary>Dossier de cache par défaut : données locales de l'utilisateur.</summary>
    public static string DefaultCacheDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RacingGame", "ai-limit");

    /// <summary>Nom du fichier de cache : la gomme et la masse arrondie à 10 kg.</summary>
    public static string CacheFileName(string? compound, float massKg) =>
        string.Create(CultureInfo.InvariantCulture, $"{compound ?? "slick"}-{MassKey(massKg)}.envelope.json");

    private static int MassKey(float massKg) => (int)MathF.Round(massKg / 10f) * 10;

    /// <summary>L'enveloppe de la voiture, ou nul si la mesure est impossible.</summary>
    public LimitEnvelopeRecord? Resolve(string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration, out LineOrigin origin)
    {
        ArgumentException.ThrowIfNullOrEmpty(vehicleId);
        ArgumentNullException.ThrowIfNull(configuration);
        (string, string, int) key = (vehicleId, specs.TireCompoundName ?? "slick", MassKey(specs.MassKg));
        lock (_gate)
        {
            if (_resolved.TryGetValue(key, out var known))
            {
                origin = known.Origin;
                return known.Record;
            }
            LimitEnvelopeRecord? record = ResolveNew(vehicleId, in specs, configuration, out origin);
            _resolved[key] = (record, origin);
            return record;
        }
    }

    private LimitEnvelopeRecord? ResolveNew(string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration, out LineOrigin origin)
    {
        string? vehicleJson = _contentDiskPath($"vehicles/{vehicleId}/vehicle.json");
        string? physicsHash = null, signature = null, contentVerdict = null, refusedIn = "contenu";
        string compound = specs.TireCompoundName ?? "slick";
        string cachePath = Path.Combine(_cacheDirectory, "envelopes", vehicleId, CacheFileName(specs.TireCompoundName, specs.MassKg));
        if (vehicleJson is not null && File.Exists(vehicleJson))
        {
            try { physicsHash = LimitFingerprint.Physics(vehicleJson); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                _warn?.Invoke($"IA : vehicle.json de {vehicleId} illisible : {exception.Message}");
            }
        }
        if (physicsHash is not null)
        {
            signature = PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, PhysicsModelConfiguration.RevisionOf(configuration))]);
            string? contentPath = _contentDiskPath($"vehicles/{vehicleId}/ai/{compound}.envelope.json");
            if (contentPath is not null && File.Exists(contentPath))
            {
                contentVerdict = Verdict(contentPath, physicsHash, signature, compound, specs.MassKg, out LimitEnvelopeRecord? record);
                if (contentVerdict is null) { origin = LineOrigin.Content; return record; }
            }
            if (File.Exists(cachePath))
            {
                string? verdict = Verdict(cachePath, physicsHash, signature, compound, specs.MassKg, out LimitEnvelopeRecord? record);
                if (verdict is null)
                {
                    // Un fichier de contenu présent mais refusé se signale à chaque fois, même quand le cache a la mesure.
                    if (contentVerdict is not null) Warn(vehicleId, compound, "contenu", contentVerdict, remeasure: false);
                    origin = LineOrigin.Cache;
                    return record;
                }
                if (contentVerdict is null) { contentVerdict = verdict; refusedIn = "cache"; }
            }
            if (contentVerdict is not null) Warn(vehicleId, compound, refusedIn, contentVerdict, remeasure: true);
        }

        origin = LineOrigin.Computed;
        LimitEnvelopeData? data;
        try { data = _measure(specs); }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException)
        {
            _warn?.Invoke($"IA : mesure de l'enveloppe de {vehicleId} ({compound}) impossible : {exception.Message}");
            return null;
        }
        if (data is null)
        {
            _warn?.Invoke($"IA : mesure de l'enveloppe de {vehicleId} ({compound}) impossible.");
            return null;
        }
        LimitEnvelopeRecord measured = new()
        {
            ProbeRevision = LimitRevisions.Current.Probe, VehicleId = vehicleId, Compound = compound, MassKg = specs.MassKg,
            PhysicsHash = physicsHash ?? "", ModelSignature = signature ?? "", Data = data,
        };
        if (physicsHash is not null)
        {
            try { LimitEnvelopeFile.Save(cachePath, measured); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _warn?.Invoke($"IA : cache d'enveloppe non inscriptible ({cachePath}) : {exception.Message}");
            }
        }
        return measured;
    }

    private void Warn(string vehicleId, string compound, string where, string verdict, bool remeasure) =>
        _warn?.Invoke($"IA : enveloppe de {vehicleId} ({compound}) du {where} refusée ({verdict})" + (remeasure ? " ; mesure refaite (plusieurs minutes). "
            + $"Régénérer le contenu : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-envelopes --vehicle {vehicleId}" : "."));

    /// <summary>Nul si le fichier est utilisable, sinon la raison du refus.</summary>
    private static string? Verdict(string path, string physicsHash, string signature, string compound, float massKg, out LimitEnvelopeRecord? record)
    {
        try { record = LimitEnvelopeFile.Load(path); }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException or ArgumentException or UnauthorizedAccessException)
        {
            record = null;
            return "illisible";
        }
        if (record.SchemaVersion != LimitEnvelopeRecord.CurrentSchemaVersion) return $"schéma {record.SchemaVersion}";
        if (record.ProbeRevision != LimitRevisions.Current.Probe)
            return string.Create(CultureInfo.InvariantCulture, $"révision de la sonde {record.ProbeRevision}, courante {LimitRevisions.Current.Probe}");
        if (!record.IsUsableFor(physicsHash, signature, compound, massKg)) return "physique, gomme ou masse différentes";
        return null;
    }
}
