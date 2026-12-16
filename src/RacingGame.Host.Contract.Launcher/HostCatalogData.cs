using System.Numerics;

namespace RacingGame.Host;

/// <summary>Jumelle de <c>TireCompoundOption</c> (nom de fichier et libellé).</summary>
public readonly record struct TireCompoundView(string Name, string Label);

/// <summary>Jumelle de <c>VehicleCatalog.LiveryEntry</c> (identifiant enregistré et libellé).</summary>
public readonly record struct LiveryView(string Id, string Label);

/// <summary>Jumelle de <c>VehicleCatalog.Entry</c> ; <see cref="ManifestPath"/> et <see cref="ModelPath"/> sont relatifs au contenu.</summary>
public sealed record VehicleOption(string DisplayName, string ManifestPath, string ModelPath, int ForwardGearCount,
    float FuelCapacityKg, float DefaultFuelKg, float FuelDensityKgPerLiter, bool FuelSimulated, float DefaultDriverKg,
    IReadOnlyList<TireCompoundView> TireCompounds, string DefaultTireCompound,
    IReadOnlyList<LiveryView>? Liveries = null, string DefaultLivery = "");

/// <summary>Jumelle de <c>StageCatalog.Entry</c>.</summary>
public sealed record StageOption(string Id, string DisplayName, bool HasRubberMap);

/// <summary>Où trouver la scène visuelle d'une spéciale : chemin relatif au contenu, dossier du paquet, scène partagée ou non.</summary>
public readonly record struct StageVisualLocation(string ScenePath, string PackageDirectory, bool Shared);
