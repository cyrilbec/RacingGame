using Godot;
using RacingGame.Physics.Configuration;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Vehicle;

internal static class VehiclePackageLoader
{
    public static (VehiclePackageDefinition Definition, PackedScene Model) Load(string manifestPath)
    {
        var (definition, modelPath) = ReadManifest(manifestPath);
        if (ResourceLoader.Load(modelPath, nameof(PackedScene)) is not PackedScene model || !model.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate the vehicle model '{modelPath}'.");
        return (definition, model);
    }

    internal static (VehiclePackageDefinition Definition, string ModelPath) ReadManifest(string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(manifestPath) || !manifestPath.StartsWith("res://", StringComparison.Ordinal))
            throw new InvalidDataException("Vehicle package must point to a JSON resource under res://.");

        var (definition, relativeModel) = RacingGame.Frontend.Content.VehicleCatalog.ReadManifest(
            Assembly.GodotContentStore.Instance, manifestPath["res://".Length..]);
        return (definition, Assembly.GodotContentStore.ResPath(relativeModel));
    }
}
