using Godot;

namespace RacingGame.Client.Vehicle;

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
}
