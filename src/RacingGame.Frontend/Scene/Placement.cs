using System.Numerics;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Un arbre posé (Godot <c>VegetationField</c>), position ISO en mètres.</summary>
public readonly record struct PlantInstance(string Species, int Variant, Vector3 PositionMeters, float YawRad, float Scale);

public static class VegetationLayout
{
    public static PlantInstance[] Read(IContentStore store, string stageId) => throw new NotImplementedException();
}

/// <summary>Un objet de bord de piste (Godot <c>TracksideField</c>), position ISO en mètres.</summary>
public readonly record struct TracksideInstance(string Asset, Vector3 PositionMeters, float YawRad, float Scale, int Cell);

public static class TracksideLayout
{
    /// <summary>Fin du LOD0 par défaut (m).</summary>
    public static float NearLodMeters => throw new NotImplementedException();

    /// <summary>Fin du LOD1 par défaut (m).</summary>
    public static float FarLodMeters => throw new NotImplementedException();

    /// <summary>Instances de <c>trackside.json</c>, <c>dressing.json</c> et <c>horizon.json</c> dont le modèle existe.</summary>
    public static TracksideInstance[] Read(IContentStore store, string stageId) => throw new NotImplementedException();
}

public enum RibbonKind { Joint, Patch, Stain, Skid, Manhole, Crosswalk }

public readonly record struct Ribbon(RibbonKind Kind, Vector3[] PointsMeters, float WidthMeters, float Opacity);

public static class RibbonLayout
{
    public const float CellMeters = 100f, LiftMeters = 0.002f, MinJointMeshMeters = 0.12f;

    /// <summary>Rubans de <c>ribbons.json</c> : type connu et au moins deux points.</summary>
    public static Ribbon[] Read(IContentStore store, string stageId) => throw new NotImplementedException();
}

/// <summary>Distance au bord de la route (Godot <c>Track/VergeField.Build</c>).</summary>
public static class VergeMap
{
    public static byte[] Build(ReadOnlySpan<float> triangles, Vector2 origin) => throw new NotImplementedException();
}
