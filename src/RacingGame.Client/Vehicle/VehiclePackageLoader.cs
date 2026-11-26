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

        using FileAccess file = FileAccess.Open(manifestPath, FileAccess.ModeFlags.Read)
            ?? throw new IOException($"Cannot open vehicle package '{manifestPath}': {FileAccess.GetOpenError()}.");
        using MemoryStream json = new(file.GetBuffer((long)file.GetLength()), writable: false);
        VehiclePackageDefinition definition = VehicleConfigLoader.LoadPackage(json);
        string scene = definition.Visual.Scene;
        if (Path.GetExtension(scene) is not (".tscn" or ".scn"))
            throw new InvalidDataException("visual.scene must point to a .tscn or .scn scene for the Godot client.");

        return (definition, manifestPath.GetBaseDir().PathJoin(scene));
    }
}
