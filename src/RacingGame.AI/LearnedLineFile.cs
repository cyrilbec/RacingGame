using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>Lecture, écriture et contrôle du fichier de ligne apprise (JSON indenté, camelCase, source générée).</summary>
public static class LearnedLineFile
{
    public static string PathFor(string stagesDirectory, string stageId, string vehicleId) =>
        Path.Combine(stagesDirectory, stageId, "ai", vehicleId + ".line.json");

    /// <summary>Lit un fichier ; un contenu illisible ou impossible lève <see cref="InvalidDataException"/> ou une erreur d'entrée-sortie ou JSON.</summary>
    public static LearnedLine Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        LearnedLine line;
        try { line = JsonSerializer.Deserialize(stream, LearnedLineJsonContext.Default.LearnedLine) ?? throw new InvalidDataException($"Empty line file: {path}"); }
        // La capacité se contrôle dans son constructeur, pendant la lecture.
        catch (Exception exception) when (exception is ArgumentException or NullReferenceException) { throw new InvalidDataException($"Invalid line file: {path}", exception); }
        // « required » n'interdit pas un null écrit dans le fichier.
        if (line.LineOffsetsMeters is null || line.SpeedScale is null || line.Capability is null) throw new InvalidDataException($"Null values in line file: {path}");
        return line;
    }

    public static void Save(string path, LearnedLine line)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        // Écrit à côté puis renommé : un lecteur (le jeu et le serveur dédié partagent le cache) ne voit jamais un fichier à moitié écrit, et deux écrivains ne se marchent pas dessus.
        string temporary = path + "." + Environment.ProcessId + "." + Environment.CurrentManagedThreadId + ".tmp";
        try
        {
            File.WriteAllText(temporary, Serialize(line));
            // Sous Windows, un déplacement sur un fichier ouvert en lecture est refusé ; un remplacement ne l'est pas si le lecteur partage la suppression.
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally { File.Delete(temporary); }
    }

    /// <summary>Le texte exact écrit par <see cref="Save"/> (flottants en aller-retour exact).</summary>
    public static string Serialize(LearnedLine line) => JsonSerializer.Serialize(line, LearnedLineJsonContext.Default.LearnedLine);

    /// <summary>Contrôle dans l'ordre : schéma, empreinte, signature, nombre de nœuds du couloir rebâti.</summary>
    public static LineStatus Check(LearnedLine line, StageSetup stage, in VehicleSpecs specs, string sourceHash, string modelSignature)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.SchemaVersion is < 1 or > LearnedLine.CurrentSchemaVersion || line.LineOffsetsMeters.Length != line.NodeCount || line.SpeedScale.Length != line.NodeCount)
            return LineStatus.BadSchema;
        if (!string.Equals(line.SourceHash, sourceHash, StringComparison.Ordinal)) return LineStatus.StaleSource;
        if (!string.Equals(line.ModelSignature, modelSignature, StringComparison.Ordinal)) return LineStatus.StaleModel;
        return new DrivableCorridor(stage, line.Limits.ToCorridorOptions(in specs)).Count == line.NodeCount ? LineStatus.Usable : LineStatus.NodeMismatch;
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    Converters = [typeof(JsonStringEnumConverter<TrackLimits>), typeof(JsonStringEnumConverter<RacingGame.AI.Limit.LimitKind>), typeof(JsonStringEnumConverter<RacingGame.AI.Limit.LimitStatus>)])]
[JsonSerializable(typeof(LearnedLine))]
internal sealed partial class LearnedLineJsonContext : JsonSerializerContext;
