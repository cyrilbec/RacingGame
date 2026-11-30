using Godot;
using RacingGame.Physics.Configuration;
using FileAccess = Godot.FileAccess;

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

    /// <summary>
    /// Transitional: dashboard LEDs, dashboard screens and wipers are still read from the manifest here until prompts 08 and 09 publish them
    /// through the host.
    /// </summary>
    internal static VehiclePackageDefinition ReadManifest(string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(manifestPath) || !manifestPath.StartsWith("res://", StringComparison.Ordinal))
            throw new InvalidDataException("Vehicle package must point to a JSON resource under res://.");

        return RacingGame.Frontend.Content.VehicleCatalog.ReadManifest(
            Assembly.GodotContentStore.Instance.AsContentStore(), manifestPath["res://".Length..]).Definition;
    }
}
