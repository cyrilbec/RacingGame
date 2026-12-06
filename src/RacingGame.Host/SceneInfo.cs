using System.Numerics;

namespace RacingGame.Host;

/// <summary>Passage couvert, repère ISO, mètres (copie de la description du cœur).</summary>
public readonly record struct UnderpassInfo(float Station, Vector3 CenterMeters, Vector3 Forward, float LengthMeters, float WidthMeters,
    float CeilingMeters, float SkewMeters, float Ambient);

public readonly record struct PlantInfo(string Species, int Variant, Vector3 PositionMeters, float YawRad, float Scale);

public readonly record struct TracksideInfo(string Asset, Vector3 PositionMeters, float YawRad, float Scale, int Cell);

public readonly record struct RibbonInfo(int Kind, Vector3[] PointsMeters, float WidthMeters, float Opacity);

/// <summary>Description statique de la spéciale, remplie une fois à la composition.</summary>
public sealed record StageSceneInfo
{
    public required IReadOnlyDictionary<string, int> SurfaceFamilies { get; init; }
    public required float? Exposure { get; init; }
    public required float? SsaoIntensity { get; init; }
    public required float ContactShadows { get; init; }
    public required int? ShadowAtlasHaut { get; init; }
    public required IReadOnlyList<UnderpassInfo> Underpasses { get; init; }
    public required IReadOnlyList<PlantInfo> Plants { get; init; }
    public required IReadOnlyList<TracksideInfo> Trackside { get; init; }
    public required IReadOnlyList<RibbonInfo> Ribbons { get; init; }
}

/// <summary>Description statique du véhicule, remplie une fois à la composition.</summary>
public sealed record VehicleSceneInfo
{
    public required Vector3 DriverEyeMeters { get; init; }
    public required Vector3 SteeringPivotMeters { get; init; }
    public required IReadOnlyList<string> WheelNodes { get; init; }
    public required IReadOnlyList<string> Groups { get; init; }
    /// <summary>Rôle de matériau (paint, carbon, metal, trim...) vers noms exacts des matériaux.</summary>
    public required IReadOnlyDictionary<string, string[]> PaintRoles { get; init; }
    public required float FlakeAmount { get; init; }
    public required Vector3 FlipColor { get; init; }
    public required float FlipAmount { get; init; }
    public required float Clearcoat { get; init; }
}
