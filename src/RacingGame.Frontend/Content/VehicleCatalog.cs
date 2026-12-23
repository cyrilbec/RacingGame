using System.Text.Json;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Setup;

namespace RacingGame.Frontend.Content;

public static class VehicleCatalog
{
    public const string Root = "vehicles";

    /// <param name="ManifestPath">Chemin relatif du manifeste, ex. "vehicles/x/vehicle.json".</param>
    /// <param name="ModelPath">Chemin relatif de la scène visuelle.</param>
    public readonly record struct Entry(string DisplayName, string ManifestPath, string ModelPath, int ForwardGearCount,
        float FuelCapacityKg, float DefaultFuelKg, float FuelDensityKgPerLiter, bool FuelSimulated, float DefaultDriverKg,
        TireCompoundOption[] TireCompounds, string DefaultTireCompound,
        LiveryEntry[]? Liveries = null, string DefaultLivery = "");

    /// <summary>Livrée du manifeste (<c>visual.liveries</c>) : identifiant enregistré et libellé du launcher.</summary>
    public readonly record struct LiveryEntry(string Id, string DisplayName);

    /// <summary>Lit un manifeste ; renvoie la définition et le chemin relatif de la scène.</summary>
    public static (VehiclePackageDefinition Definition, string ModelPath) ReadManifest(IContentStore store, string manifestPath) =>
        ReadManifest(store, manifestPath, null);

    /// <summary>Comme <see cref="ReadManifest(IContentStore, string)"/>, avec le réglage du garage appliqué à la physique ; nul ou d'origine : identique.</summary>
    /// <param name="setup">Réglage du joueur ; jamais celui d'un adversaire ni d'un rejeu.</param>
    /// <param name="diagnostics">Reçoit les valeurs ramenées aux bornes et les réglages ignorés.</param>
    public static (VehiclePackageDefinition Definition, string ModelPath) ReadManifest(IContentStore store, string manifestPath,
        VehicleSetup? setup, ICollection<string>? diagnostics = null)
    {
        if (string.IsNullOrWhiteSpace(manifestPath))
            throw new InvalidDataException("Vehicle package must point to a JSON resource.");
        using Stream json = store.OpenRead(manifestPath);
        VehiclePackageDefinition definition = VehicleConfigLoader.LoadPackage(json, setup, diagnostics);
        string scene = definition.Visual.Scene;
        if (Path.GetExtension(scene) is not (".tscn" or ".scn"))
            throw new InvalidDataException("visual.scene must point to a .tscn or .scn scene for the Godot client.");
        int slash = manifestPath.LastIndexOf('/');
        string directory = slash < 0 ? "" : manifestPath[..slash];
        return (definition, directory.Length == 0 ? scene : directory + "/" + scene);
    }

    /// <summary>Réglages que propose le véhicule (bloc <c>setup</c> du manifeste croisé avec sa physique) ; aucun sans bloc.</summary>
    public static VehicleSetupOffers ReadSetupOffers(IContentStore store, string manifestPath)
    {
        using Stream json = store.OpenRead(manifestPath);
        return VehicleSetupOffers.Read(json);
    }

    /// <param name="sceneExists">Validation de la scène par le moteur (optionnelle).</param>
    /// <param name="warn">Avertissements des paquets ignorés.</param>
    public static Entry[] Discover(IContentStore store, Func<string, bool>? sceneExists = null, Action<string>? warn = null)
    {
        List<Entry> entries = [];
        foreach (string folder in store.ListDirectories(Root))
        {
            string manifestPath = $"{Root}/{folder}/vehicle.json";
            if (!store.FileExists(manifestPath)) continue;
            try
            {
                var (definition, modelPath) = ReadManifest(store, manifestPath);
                if (sceneExists is not null && !sceneExists(modelPath))
                    throw new InvalidDataException($"Cannot find the vehicle model '{modelPath}'.");
                var physics = definition.Physics;
                entries.Add(new Entry(definition.DisplayName, manifestPath, modelPath, physics.Gearbox.ForwardRatios.Count,
                    physics.FuelCapacityKg, physics.DefaultFuelLoadKg, physics.Fuel?.DensityKgPerLiter ?? 0.745f,
                    physics.Fuel is not null, physics.DefaultDriverMassKg, [.. physics.TireCompoundOptions], physics.DefaultTireCompound,
                    definition.Visual.ResolveLiveries() is { } liveries ? [.. liveries.Items.Select(i => new LiveryEntry(i.Id, i.DisplayName))] : [],
                    definition.Visual.ResolveLiveries()?.Default ?? ""));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException)
            {
                warn?.Invoke($"Ignoring vehicle package '{manifestPath}': {exception.Message}");
            }
        }

        return entries.OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.ManifestPath, StringComparer.Ordinal)
            .ToArray();
    }
}
