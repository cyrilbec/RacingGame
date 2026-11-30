using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Physics.Configuration;
using RacingGame.Session;
using FrontendStageCatalog = RacingGame.Frontend.Content.StageCatalog;
using FrontendVehicleCatalog = RacingGame.Frontend.Content.VehicleCatalog;

namespace RacingGame.Host;

/// <summary>Jumelle de <c>TireCompoundOption</c> (nom de fichier et libellé).</summary>
public readonly record struct TireCompoundView(string Name, string Label);

/// <summary>Jumelle de <c>VehicleCatalog.Entry</c> ; <see cref="ManifestPath"/> et <see cref="ModelPath"/> sont relatifs au contenu.</summary>
public sealed record VehicleOption(string DisplayName, string ManifestPath, string ModelPath, int ForwardGearCount,
    float FuelCapacityKg, float DefaultFuelKg, float FuelDensityKgPerLiter, bool FuelSimulated, float DefaultDriverKg,
    IReadOnlyList<TireCompoundView> TireCompounds, string DefaultTireCompound);

/// <summary>Jumelle de <c>StageCatalog.Entry</c>.</summary>
public sealed record StageOption(string Id, string DisplayName, bool HasRubberMap);

/// <summary>Où trouver la scène visuelle d'une spéciale : chemin relatif au contenu, dossier du paquet, scène partagée ou non.</summary>
public readonly record struct StageVisualLocation(string ScenePath, string PackageDirectory, bool Shared);

// Catalogues de véhicules et de spéciales du menu (contrat-entrees.md, HostSettings) : façade des catalogues de Frontend.
public sealed partial class HostSettings
{
    /// <param name="sceneExists">Validation de la scène du véhicule (chemin relatif au contenu) par le moteur.</param>
    /// <param name="warn">Avertissements des paquets ignorés.</param>
    public static VehicleOption[] Vehicles(HostContent content, Func<string, bool>? sceneExists = null, Action<string>? warn = null) =>
        FrontendVehicleCatalog.Discover(content.AsContentStore(), sceneExists, warn)
            .Select(entry => new VehicleOption(entry.DisplayName, entry.ManifestPath, entry.ModelPath, entry.ForwardGearCount,
                entry.FuelCapacityKg, entry.DefaultFuelKg, entry.FuelDensityKgPerLiter, entry.FuelSimulated, entry.DefaultDriverKg,
                [.. entry.TireCompounds.Select(c => new TireCompoundView(c.Name, c.Label))], entry.DefaultTireCompound))
            .ToArray();

    /// <param name="sceneExists">Validation de la scène visuelle (chemin relatif au contenu) par le moteur.</param>
    /// <param name="warn">Avertissements des spéciales ignorées.</param>
    public static StageOption[] Stages(HostContent content, Func<string, bool>? sceneExists = null, Action<string>? warn = null) =>
        FrontendStageCatalog.Discover(content.AsContentStore(), sceneExists, warn)
            .Select(entry => new StageOption(entry.Id, entry.DisplayName, entry.HasRubberMap)).ToArray();

    /// <summary>Emplacement de la scène visuelle de la spéciale <paramref name="id"/>.</summary>
    public static StageVisualLocation StageVisual(HostContent content, string id)
    {
        StagePackage package = FrontendStageCatalog.ReadPackage(content.AsContentStore(), id);
        return new StageVisualLocation(FrontendStageCatalog.VisualPath(id, package), FrontendStageCatalog.PackageDirectory(id),
            package.Visual.StartsWith("shared:", StringComparison.Ordinal));
    }

    /// <summary>
    /// Transitoire (prompt 17) : manifeste complet d'un véhicule, pour les écrans de tableau de bord et les essuie-glaces que le
    /// client lit encore dans <c>VehiclePackageDefinition</c>. <paramref name="manifestPath"/> est relatif au contenu.
    /// </summary>
    internal static VehiclePackageDefinition ReadVehiclePackage(HostContent content, string manifestPath) =>
        FrontendVehicleCatalog.ReadManifest(content.AsContentStore(), manifestPath).Definition;

    /// <summary>
    /// Voyants du tableau de bord déclarés par le manifeste (<c>dashboardLights</c>), en jumeau de l'hôte ; null sans voyants.
    /// <paramref name="manifestPath"/> est relatif au contenu.
    /// </summary>
    public static Presentation.DashboardLightsConfiguration? ReadDashboardLights(HostContent content, string manifestPath) =>
        Presentation.DashboardLightsConversion.From(FrontendVehicleCatalog.ReadManifest(content.AsContentStore(), manifestPath).Definition.DashboardLights);
}

/// <summary>Conversion ISO 8855 vers le repère de Godot (positions et rotations) : façade de <c>EngineCoordinates</c>.</summary>
public static class HostCoordinates
{
    private static readonly EngineCoordinates Godot = new(EngineAxes.Godot);

    public static System.Numerics.Vector3 ToGodotPosition(System.Numerics.Vector3 iso) => Godot.Position(iso);

    public static System.Numerics.Vector3 ToIsoPosition(System.Numerics.Vector3 godot) => Godot.ToIsoPosition(godot);

    public static System.Numerics.Quaternion ToGodotRotation(System.Numerics.Quaternion iso) => Godot.Rotation(iso);
}
