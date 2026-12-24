using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Host.Report;

/// <summary><c>retour.json</c>, version 1 (tools/retours/FORMAT.md) : unités SI, positions en ISO 8855, valeur inconnue à null.</summary>
internal sealed record ReportDocument
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    public required DateTimeOffset CreatedAt { get; init; }
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public string? Commit { get; init; }
    public required int SimulationHz { get; init; }
    /// <summary>Pas simulé à l'appui, dans la numérotation du replay.</summary>
    public required long MarkStep { get; init; }
    public long ReleaseStep { get; init; }
    public int? Lap { get; init; }
    public float? StationMeters { get; init; }
    public float[]? PositionMeters { get; init; }
    public float? SpeedKmh { get; init; }
    public int? Gear { get; init; }
    public string? Audio { get; init; }
    public string? Replay { get; init; }
    public string? Capture { get; init; }
    public ReportOther[]? Others { get; init; }

    public static float[] Meters(Vector3 position) => [position.X, position.Y, position.Z];

    /// <summary>Commit du code de l'hôte, posé par le SDK dans la version informative de l'assemblage (« 1.0.0+sha ») ; null hors d'un dépôt git.</summary>
    public static string? RunningCommit()
    {
        string? version = typeof(ReportDocument).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (version is null) return null;
        string commit = version[(version.IndexOf('+') + 1)..];
        return commit.Length == 40 && commit.All(char.IsAsciiHexDigit) ? commit : null;
    }
}

/// <summary>Autre voiture à moins de 100 m à l'appui ; <see cref="Index"/> est celui de <c>FrameView.Opponents</c>.</summary>
internal sealed record ReportOther(int Index, float[] PositionMeters, float SpeedKmh, float DistanceMeters);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ReportDocument))]
internal sealed partial class ReportJsonContext : JsonSerializerContext;
