using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Adaptateur : catalogue de l'hôte, chemins res:// et validation des scènes par Godot.</summary>
internal static class VehicleCatalog
{
    internal readonly record struct Entry(string DisplayName, string ManifestPath, int ForwardGearCount,
        float FuelCapacityKg, float DefaultFuelKg, float FuelDensityKgPerLiter, bool FuelSimulated, float DefaultDriverKg,
        IReadOnlyList<TireCompoundView> TireCompounds, string DefaultTireCompound);

    public static Entry[] Discover() =>
        ClientHost.Services.Catalog.Vehicles(GodotContentStore.Instance)
            .Select(entry => new Entry(entry.DisplayName, GodotContentStore.ResPath(entry.ManifestPath), entry.ForwardGearCount,
                entry.FuelCapacityKg, entry.DefaultFuelKg, entry.FuelDensityKgPerLiter, entry.FuelSimulated, entry.DefaultDriverKg,
                entry.TireCompounds, entry.DefaultTireCompound))
            .ToArray();
}
