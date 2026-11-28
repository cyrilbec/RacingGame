using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Vehicle;

internal static class VehicleCatalog
{
    private const string VehiclesDirectory = "res://vehicles";

    internal readonly record struct Entry(string DisplayName, string ManifestPath, int ForwardGearCount,
        float FuelCapacityKg, float DefaultFuelKg, float FuelDensityKgPerLiter, bool FuelSimulated, float DefaultDriverKg,
        RacingGame.Physics.Configuration.TireCompoundOption[] TireCompounds, string DefaultTireCompound);

    public static Entry[] Discover()
    {
        using DirAccess? directory = DirAccess.Open(VehiclesDirectory);
        if (directory is null)
        {
            GD.PushWarning($"Cannot open vehicle directory '{VehiclesDirectory}': {DirAccess.GetOpenError()}.");
            return [];
        }

        List<Entry> entries = [];
        foreach (string folder in directory.GetDirectories())
        {
            string manifestPath = VehiclesDirectory.PathJoin(folder).PathJoin("vehicle.json");
            if (!FileAccess.FileExists(manifestPath)) continue;

            try
            {
                var (definition, modelPath) = VehiclePackageLoader.ReadManifest(manifestPath);
                if (!ResourceLoader.Exists(modelPath, nameof(PackedScene)))
                    throw new InvalidDataException($"Cannot find the vehicle model '{modelPath}'.");
                var physics = definition.Physics;
                entries.Add(new Entry(definition.DisplayName, manifestPath, physics.Gearbox.ForwardRatios.Count,
                    physics.FuelCapacityKg, physics.DefaultFuelLoadKg, physics.Fuel?.DensityKgPerLiter ?? 0.745f,
                    physics.Fuel is not null, physics.DefaultDriverMassKg, [.. physics.TireCompoundOptions], physics.DefaultTireCompound));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException)
            {
                GD.PushWarning($"Ignoring vehicle package '{manifestPath}': {exception.Message}");
            }
        }

        return entries.OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.ManifestPath, StringComparer.Ordinal)
            .ToArray();
    }
}
