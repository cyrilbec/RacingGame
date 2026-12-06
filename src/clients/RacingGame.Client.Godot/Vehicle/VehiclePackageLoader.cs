using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

internal static class VehiclePackageLoader
{
    /// <summary>Loads the model scene named by <c>SessionInfo.Vehicle.Visual.Model</c> (relative to the package folder of <paramref name="manifestPath"/>).</summary>
    public static PackedScene LoadScene(string manifestPath, string visualModel)
    {
        string modelPath = manifestPath.GetBaseDir().PathJoin(visualModel);
        if (ResourceLoader.Load(modelPath, nameof(PackedScene)) is not PackedScene model || !model.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate the vehicle model '{modelPath}'.");
        return model;
    }

    /// <summary>Baked ambient occlusion (<c>ao.res</c> in the package folder <paramref name="packageDirectory"/>), or null when absent (neutral occlusion).</summary>
    public static VehicleAoBake? LoadAo(string packageDirectory)
    {
        string path = packageDirectory.PathJoin("ao.res");
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<VehicleAoBake>(path) : null;
    }

    /// <summary>Material roles and paint of the published vehicle description (purely visual; null = no role, no material converted). The client only sees the host's description.</summary>
    public static (VehicleMaterialRoles Roles, VehiclePaintSettings Paint)? SurfaceSettings(VehicleSceneInfo? scene) =>
        scene is null || scene.PaintRoles.Count == 0 ? null
            : (new VehicleMaterialRoles(scene.PaintRoles), new VehiclePaintSettings(scene.FlakeAmount, ToColor(scene.FlipColor), scene.FlipAmount, scene.Clearcoat));

    private static Vector3 ToColor(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
