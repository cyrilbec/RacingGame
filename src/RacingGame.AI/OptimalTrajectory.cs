using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;

namespace RacingGame.AI;

/// <summary>How <see cref="OptimalLapSearch"/> builds its lap: the closed-loop learning of speed coefficients (the historical mode) or the refined trajectory file.</summary>
public enum OptimalLapMethod { Learning, Trajectory }

/// <summary>Parameters of the last local sweep of the refinement, as written in the optimal file.</summary>
public sealed record OptimalLocalOptimality(int Sweeps, float SegmentMeters, float LineStepMeters, float SpeedStep, float BrakeStepMeters, double BestImprovementSeconds);

/// <summary>Refined result of one vehicle on one stage (<c>content/stages/&lt;stage&gt;/ai/&lt;vehicle&gt;.optimal.json</c>): the line, speeds and feed-forward of the lap.</summary>
public sealed record OptimalTrajectory
{
    public int SchemaVersion { get; init; } = 1;
    public required string StageId { get; init; }
    public required string VehicleId { get; init; }
    /// <summary>Fingerprint of <c>vehicle.json</c>, <c>stage.json</c> and the algorithm revision.</summary>
    public required string SourceHash { get; init; }
    /// <summary>Solver revision (<see cref="SolverRevision.Current"/>) the lap was driven with.</summary>
    public int SolverRevision { get; init; }
    /// <summary>
    /// Mode de calcul (<see cref="PhysicsModelSignature"/>) de la voiture quand le tour a été conduit : <c>legacy</c> pour l'historique,
    /// ce que lit un fichier d'avant le bloc <c>physicsModel</c>. Un fichier d'un autre mode est ignoré (<see cref="OptimalTrajectoryFile.IsUsable"/>).
    /// </summary>
    public string? ModelSignature { get; init; } = PhysicsModelSignature.Legacy;
    /// <summary>Minimum-time lap of the identified model, in seconds.</summary>
    public double TheoreticalLapSeconds { get; init; }
    /// <summary>Flying lap driven on the solver, in seconds.</summary>
    public double LapSeconds { get; init; }
    /// <summary><c>LapSeconds / TheoreticalLapSeconds - 1</c>.</summary>
    public double GapToTheoretical { get; init; }
    public required IReadOnlyList<float> LineOffsetsMeters { get; init; }
    public required IReadOnlyList<float> TargetSpeedMps { get; init; }
    public required IReadOnlyList<float> SteerFeedforwardRad { get; init; }
    /// <summary>-1 (brake) to +1 (throttle).</summary>
    public required IReadOnlyList<float> LongitudinalFeedforward { get; init; }
    public required IReadOnlyList<float> ReferenceCurvature { get; init; }
    public required DriverCapability Capability { get; init; }
    public float Pace { get; init; } = 1f;
    public required OptimalLocalOptimality LocalOptimality { get; init; }
}

/// <summary>Reading and writing of the optimal file (indented JSON, camelCase, source-generated).</summary>
public static class OptimalTrajectoryFile
{
    /// <summary>Revision of the algorithm that makes the file, part of <see cref="OptimalTrajectory.SourceHash"/>.</summary>
    public const int AlgorithmRevision = 1;

    /// <summary>Signature du fichier, <c>legacy</c> s'il n'en porte pas (écrit avant le bloc <c>physicsModel</c>).</summary>
    public static string SignatureOf(OptimalTrajectory trajectory) =>
        string.IsNullOrEmpty(trajectory.ModelSignature) ? PhysicsModelSignature.Legacy : trajectory.ModelSignature;

    /// <summary>
    /// Vrai si le fichier a été conduit dans le mode de calcul courant de la voiture. Sinon il est ignoré, avec <paramref name="warning"/>
    /// (le texte d'un <c>AVERT</c>) ; la régénération par <c>--ai-optimal-refine</c> ne concerne que la voiture basculée.
    /// </summary>
    public static bool IsUsable(OptimalTrajectory trajectory, string currentSignature, out string? warning)
    {
        ArgumentNullException.ThrowIfNull(trajectory);
        string recorded = SignatureOf(trajectory);
        if (string.Equals(recorded, currentSignature, StringComparison.Ordinal)) { warning = null; return true; }
        warning = $"tour optimal : {trajectory.VehicleId}, {trajectory.StageId} : fichier ignoré, conduit avec le mode de calcul « {recorded} » " +
            $"au lieu de « {currentSignature} » ; relancer --ai-optimal-refine pour cette voiture";
        return false;
    }

    public static string PathFor(string stagesDirectory, string stageId, string vehicleId) =>
        Path.Combine(stagesDirectory, stageId, "ai", vehicleId + ".optimal.json");

    public static OptimalTrajectory Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return JsonSerializer.Deserialize(stream, OptimalTrajectoryJsonContext.Default.OptimalTrajectory)
            ?? throw new InvalidDataException($"Empty optimal file: {path}");
    }

    public static void Save(string path, OptimalTrajectory trajectory)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(trajectory, OptimalTrajectoryJsonContext.Default.OptimalTrajectory));
    }

    /// <summary>Sections de <c>vehicle.json</c> sans effet sur la conduite : les retoucher ne périme pas une ligne.</summary>
    private static readonly string[] PresentationSections = ["audio", "dashboardDisplay", "lapTimerDisplay", "dashboardLights", "lamps"];

    /// <summary>
    /// Fingerprint of the sources of a file: SHA-256 of <c>vehicle.json</c> (presentation sections left out) and <c>stage.json</c>, both rewritten
    /// without whitespace, and of the algorithm revision, in hexadecimal. A file that is not a JSON object is hashed byte for byte.
    /// </summary>
    public static string ComputeSourceHash(string vehicleJsonPath, string stageJsonPath)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        sha.TransformBlock(Canonical(File.ReadAllBytes(vehicleJsonPath), PresentationSections));
        sha.TransformBlock(Canonical(File.ReadAllBytes(stageJsonPath), []));
        sha.TransformFinalBlock(BitConverter.GetBytes(AlgorithmRevision), 0, 4);
        return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
    }

    private static byte[] Canonical(byte[] bytes, string[] ignored)
    {
        ReadOnlyMemory<byte> text = bytes;
        if (text.Span.StartsWith(System.Text.Encoding.UTF8.Preamble)) text = text[System.Text.Encoding.UTF8.Preamble.Length..];
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return bytes;
            using MemoryStream buffer = new();
            using (Utf8JsonWriter writer = new(buffer))
            {
                writer.WriteStartObject();
                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                    if (Array.IndexOf(ignored, property.Name) < 0) property.WriteTo(writer);
                writer.WriteEndObject();
            }
            return buffer.ToArray();
        }
        catch (JsonException) { return bytes; }
    }

    private static void TransformBlock(this System.Security.Cryptography.HashAlgorithm sha, byte[] bytes) =>
        sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(OptimalTrajectory))]
internal sealed partial class OptimalTrajectoryJsonContext : JsonSerializerContext;
