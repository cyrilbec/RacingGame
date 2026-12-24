using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.AI.Limit;

/// <summary>Enveloppe mesurée d'un véhicule et sa gomme, avec ce qui dit si elle reste valable (<c>contrat-fichiers.md</c>, § 2).</summary>
public sealed record LimitEnvelopeRecord
{
    public const int CurrentSchemaVersion = 1;
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    /// <summary>Révision de la sonde qui a produit les tables (<see cref="LimitRevisions.Probe"/>).</summary>
    public int ProbeRevision { get; init; }
    public required string VehicleId { get; init; }
    public string? Compound { get; init; }
    /// <summary>Masse de la voiture mesurée, en kg.</summary>
    public float MassKg { get; init; }
    public required string PhysicsHash { get; init; }
    public required string ModelSignature { get; init; }
    public float SlipTarget { get; init; } = .08f;
    public required LimitEnvelopeData Data { get; init; }

    /// <summary>Plage de masse où l'enveloppe reste utilisable : le carburant brûlé dans un relais prouvé en fait la borne basse.</summary>
    public const float LowMassShare = .98f, HighMassShare = 1.01f;

    /// <summary>Vrai si le fichier correspond à la sonde courante, à la physique, à la signature, à la gomme et à la masse données. Ne lève jamais d'exception.</summary>
    public bool IsUsableFor(string physicsHash, string modelSignature, string? compound, float massKg) =>
        SchemaVersion == CurrentSchemaVersion && ProbeRevision == LimitRevisions.Current.Probe
        && string.Equals(PhysicsHash, physicsHash, StringComparison.Ordinal) && string.Equals(ModelSignature, modelSignature, StringComparison.Ordinal)
        && string.Equals(Compound, compound, StringComparison.Ordinal) && Data is not null
        && massKg >= LowMassShare * MassKg && massKg <= HighMassShare * MassKg;
}

/// <summary>Lecture et écriture des fichiers d'enveloppe (JSON indenté, camelCase, source générée, flottants en aller-retour exact).</summary>
public static class LimitEnvelopeFile
{
    public static string PathFor(string vehiclesDirectory, string vehicleId, string? compound) =>
        Path.Combine(vehiclesDirectory, vehicleId, "ai", (compound ?? "slick") + ".envelope.json");

    /// <summary>Lit un fichier ; un contenu illisible ou invalide lève <see cref="InvalidDataException"/> ou une erreur d'entrée-sortie ou JSON.</summary>
    public static LimitEnvelopeRecord Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        LimitEnvelopeRecord record = JsonSerializer.Deserialize(stream, LimitEnvelopeJsonContext.Default.LimitEnvelopeRecord)
            ?? throw new InvalidDataException($"Empty envelope file: {path}");
        LimitEnvelopeData data = record.Data ?? throw new InvalidDataException($"No envelope data: {path}");
        // « required » n'interdit pas un null écrit dans le fichier.
        if (data.SpeedsMps is null || data.BrakeMps2 is null || data.DriveMps2 is null || data.LateralMps2 is null || data.SteerRad is null || data.SideslipRad is null || data.Pedal is null)
            throw new InvalidDataException($"Null envelope table: {path}");
        _ = new LimitEnvelope(data);
        return record;
    }

    /// <summary>Écrit dans un fichier temporaire, propre au processus et au fil, puis le renomme ; une écriture refusée ne le laisse pas.</summary>
    public static void Save(string path, LimitEnvelopeRecord record)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Environment.ProcessId + "." + Environment.CurrentManagedThreadId + ".tmp";
        try
        {
            File.WriteAllText(temporary, Serialize(record));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    public static string Serialize(LimitEnvelopeRecord record) => JsonSerializer.Serialize(record, LimitEnvelopeJsonContext.Default.LimitEnvelopeRecord);

    internal static string SerializeData(LimitEnvelopeData data) => JsonSerializer.Serialize(data, LimitEnvelopeJsonContext.Default.LimitEnvelopeData);
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals)]
[JsonSerializable(typeof(LimitEnvelopeRecord))]
[JsonSerializable(typeof(LimitEnvelopeData))]
internal sealed partial class LimitEnvelopeJsonContext : JsonSerializerContext;
