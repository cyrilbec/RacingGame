using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine JSON d'une spéciale (contrat-natif-scene.md) ; positions en mètres ISO, vecteurs en tableaux [x, y, z].</summary>
internal sealed record StageSceneJson(int Version, Dictionary<string, string> Families, LookJson Look, UnderpassJson[] Underpasses, GrassJson Grass,
    PlantJson[] Plants, TracksideJson[] Trackside, RibbonJson[] Ribbons, string[] ReplacedMaterials,
    string[] SoilMaterials, string[] GrassMaterials, string[] FoliageMaterials);

internal sealed record LookJson(float? Exposure, float? SsaoIntensity, float ContactShadows, int? ShadowAtlasHaut);

internal sealed record UnderpassJson(float Station, float[] Center, float[] Forward, float Length, float Width, float Ceiling, float Skew, float Ambient);

internal sealed record GrassJson(float ChunkMeters, float RadiusMeters, float MarginMeters, float ShadowMeters, float FullDensityMeters,
    float SparseDensityMeters, float FarDensity, float EdgeStartMeters, float EdgeEndMeters, float EdgeDensity, int PointsPerSide,
    int BladesPerTuft, int Step, float MinUpNormal, float MaxRoadEdgeMeters, float CoverBelowMeters, float CoverAboveMeters,
    float CoverMarginMeters, float[][] CoverProbes);

internal sealed record PlantJson(string Species, int Variant, float[] Position, float YawRad, float Scale);

internal sealed record TracksideJson(string Asset, float[] Position, float YawRad, float Scale, int Cell, float[] ScaleXyz, float[] Tint);

/// <summary>Champs <c>meshWidth</c> (largeur du maillage, joints élargis) et <c>lift</c> (hauteur au-dessus du sol), ajoutés au plan 71 (prompt 07) : version 1 inchangée.</summary>
internal sealed record RibbonJson(int Kind, float[][] Points, float Width, float Opacity, float[][]? Road, float MeshWidth, float Lift);

/// <summary>
/// Racine JSON d'un véhicule. <c>driverEye</c> et <c>steeringPivot</c> : mètres ISO. <c>targetDimensions</c> (largeur, hauteur, longueur) et
/// <c>nodes</c> : valeurs de <c>model.tscn</c> sans changement de repère (repère Godot du parent, mètres, axes = images de X, Y, Z).
/// </summary>
internal sealed record VehicleSceneJson(int Version, float[] DriverEye, float[] SteeringPivot, string[] WheelNodes, string[] Groups,
    Dictionary<string, string[]> PaintRoles, float FlakeAmount, float[] FlipColor, float FlipAmount, float Clearcoat,
    float[] TargetDimensions, string SteeringWheelGroup, VehicleNodeJson[] Nodes, KeychainJson Keychain, TireDeformationJson TireDeformation);

/// <summary>Champ ajouté (plan 71, prompt 14), version 1 inchangée : <c>model</c> relatif au dossier de la voiture, nul sans peluche.</summary>
internal sealed record KeychainJson(bool Enabled, string? Model);

/// <summary>Champ ajouté (plan 71, prompt 14) : <c>tireMeshes</c> relatifs au groupe de roue, nul sans déformation.</summary>
internal sealed record TireDeformationJson(bool Enabled, TireMeshesJson? TireMeshes);

internal sealed record TireMeshesJson(string? FrontLeft, string? FrontRight, string? RearLeft, string? RearRight);

internal sealed record VehicleNodeJson(string Path, bool Placed, float[] X, float[] Y, float[] Z, float[] Origin);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
[JsonSerializable(typeof(StageSceneJson))]
[JsonSerializable(typeof(VehicleSceneJson))]
internal sealed partial class SceneJsonContext : JsonSerializerContext;

/// <summary>Conversion des descriptions de l'hôte en JSON UTF-8 sans BOM.</summary>
internal static class SceneDescriptionJson
{
    public const int Version = 1;

    private static float[] V(Vector3 v) => [v.X, v.Y, v.Z];

    public static byte[] Stage(StageSceneInfo s) => JsonSerializer.SerializeToUtf8Bytes(new StageSceneJson(Version,
        s.SurfaceFamilies.ToDictionary(p => p.Key, p => HostSceneDescriptions.FamilyName(p.Value)),
        new LookJson(s.Exposure, s.SsaoIntensity, s.ContactShadows, s.ShadowAtlasHaut),
        [.. s.Underpasses.Select(u => new UnderpassJson(u.Station, V(u.CenterMeters), V(u.Forward), u.LengthMeters, u.WidthMeters, u.CeilingMeters,
            u.SkewMeters, u.Ambient))],
        new GrassJson(s.Grass.ChunkMeters, s.Grass.RadiusMeters, s.Grass.MarginMeters, s.Grass.ShadowMeters, s.Grass.FullDensityMeters,
            s.Grass.SparseDensityMeters, s.Grass.FarDensity, s.Grass.EdgeStartMeters, s.Grass.EdgeEndMeters, s.Grass.EdgeDensity,
            s.Grass.PointsPerSide, s.Grass.BladesPerTuft, s.Grass.Step, s.Grass.MinUpNormal, s.Grass.MaxRoadEdgeMeters, s.Grass.CoverBelowMeters,
            s.Grass.CoverAboveMeters, s.Grass.CoverMarginMeters, [.. s.Grass.CoverProbes.Select(p => new[] { p.X, p.Y })]),
        [.. s.Plants.Select(p => new PlantJson(p.Species, p.Variant, V(p.PositionMeters), p.YawRad, p.Scale))],
        [.. s.Trackside.Select(t => new TracksideJson(t.Asset, V(t.PositionMeters), t.YawRad, t.Scale, t.Cell, V(t.ScaleXyz), V(t.Tint)))],
        [.. s.Ribbons.Select(r => new RibbonJson(r.Kind, [.. r.PointsMeters.Select(V)], r.WidthMeters, r.Opacity,
            r.Road is null ? null : [.. r.Road.Select(p => new[] { p.X, p.Y })],
            r.Kind == 0 ? MathF.Max(r.WidthMeters, SceneRules.MinJointMeshMeters) : r.WidthMeters, SceneRules.RibbonLiftMeters))],
        [.. s.ReplacedMaterials], [.. s.SoilMaterials], [.. s.GrassMaterials], [.. s.FoliageMaterials]), SceneJsonContext.Default.StageSceneJson);

    public static byte[] Vehicle(VehicleSceneInfo v) => JsonSerializer.SerializeToUtf8Bytes(new VehicleSceneJson(Version, V(v.DriverEyeMeters),
        V(v.SteeringPivotMeters), [.. v.WheelNodes], [.. v.Groups], v.PaintRoles.ToDictionary(p => p.Key, p => p.Value), v.FlakeAmount,
        V(v.FlipColor), v.FlipAmount, v.Clearcoat, V(v.TargetDimensionsMeters), v.SteeringWheelGroupPath,
        [.. v.Nodes.Select(n => new VehicleNodeJson(n.Path, n.Placed, V(n.AxisX), V(n.AxisY), V(n.AxisZ), V(n.Origin)))],
        new KeychainJson(v.Keychain.Enabled, v.Keychain.Model),
        new TireDeformationJson(v.TireDeformation.Enabled, v.TireDeformation.TireMeshes is { Count: 4 } m ? new TireMeshesJson(m[0], m[1], m[2], m[3]) : null)),
        SceneJsonContext.Default.VehicleSceneJson);
}
