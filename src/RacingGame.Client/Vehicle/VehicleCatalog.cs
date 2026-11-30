using Godot;
using RacingGame.Client.Assembly;
using Content = RacingGame.Frontend.Content;

namespace RacingGame.Client.Vehicle;

/// <summary>Adaptateur : catalogue du Frontend, chemins res:// et validation des scènes par Godot.</summary>
internal static class VehicleCatalog
{
    internal readonly record struct Entry(string DisplayName, string ManifestPath, int ForwardGearCount,
        float FuelCapacityKg, float DefaultFuelKg, float FuelDensityKgPerLiter, bool FuelSimulated, float DefaultDriverKg,
        RacingGame.Physics.Configuration.TireCompoundOption[] TireCompounds, string DefaultTireCompound);

    public static Entry[] Discover() =>
        Content.VehicleCatalog.Discover(GodotContentStore.Instance.AsContentStore(),
                path => ResourceLoader.Exists(GodotContentStore.ResPath(path), nameof(PackedScene)), GD.PushWarning)
            .Select(entry => new Entry(entry.DisplayName, GodotContentStore.ResPath(entry.ManifestPath), entry.ForwardGearCount,
                entry.FuelCapacityKg, entry.DefaultFuelKg, entry.FuelDensityKgPerLiter, entry.FuelSimulated, entry.DefaultDriverKg,
                entry.TireCompounds, entry.DefaultTireCompound))
            .ToArray();
}
