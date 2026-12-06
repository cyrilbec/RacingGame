using System.Numerics;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Nœud de <c>model.tscn</c>, transformation locale en repère Godot (colonnes X, Y, Z puis origine).</summary>
public readonly record struct TscnNode(string Name, string Path, string? Parent, Matrix4x4 Local, bool Placed, IReadOnlyList<string> Groups);

public sealed record TscnScene(string RootName, IReadOnlyDictionary<string, string> RootAttributes, IReadOnlyList<TscnNode> Nodes);

/// <summary>Lecteur de <c>model.tscn</c> (Unreal <c>RacingTscn::Read</c>).</summary>
public sealed class TscnReader
{
    public static TscnScene Read(string text) => throw new NotImplementedException();
}

/// <summary>Réglages de la peinture (<c>visual.paint</c>).</summary>
public readonly record struct VehiclePaintLook(float FlakeAmount, Vector3 FlipColor, float FlipAmount, float Clearcoat);

public sealed class VehicleSceneDescription
{
    public Vector3 DriverEyeMeters => throw new NotImplementedException();
    public Vector3 SteeringPivotMeters => throw new NotImplementedException();
    /// <summary>Noms des quatre nœuds de roue : avant gauche, avant droite, arrière gauche, arrière droite.</summary>
    public IReadOnlyList<string> WheelNodes => throw new NotImplementedException();
    public IReadOnlyList<string> Groups => throw new NotImplementedException();
    public IReadOnlyDictionary<string, string[]> PaintRoles => throw new NotImplementedException();
    public VehiclePaintLook SurfaceSettings => throw new NotImplementedException();

    public static VehicleSceneDescription Describe(IContentStore store, string vehicleId) => throw new NotImplementedException();
}
