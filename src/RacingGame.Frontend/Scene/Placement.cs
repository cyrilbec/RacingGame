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
