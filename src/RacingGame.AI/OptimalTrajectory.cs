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

    /// <summary>Laps driven before the timed lap of <see cref="OptimalTrajectory.LapSeconds"/> (the tyres are warm, the lap is a flying one).</summary>
    public const int WarmupLaps = 2;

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

    /// <summary>Fingerprint of the sources of a file: SHA-256 of the bytes of <c>vehicle.json</c> and <c>stage.json</c> and of the algorithm revision, in hexadecimal.</summary>
    public static string ComputeSourceHash(string vehicleJsonPath, string stageJsonPath)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        sha.TransformBlock(File.ReadAllBytes(vehicleJsonPath));
        sha.TransformBlock(File.ReadAllBytes(stageJsonPath));
        sha.TransformFinalBlock(BitConverter.GetBytes(AlgorithmRevision), 0, 4);
        return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
    }

    private static void TransformBlock(this System.Security.Cryptography.HashAlgorithm sha, byte[] bytes) =>
        sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(OptimalTrajectory))]
internal sealed partial class OptimalTrajectoryJsonContext : JsonSerializerContext;
