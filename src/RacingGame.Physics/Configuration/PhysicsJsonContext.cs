using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics.Configuration;

/// <summary>
/// Métadonnées JSON générées (sans réflexion) des chargeurs de l'assemblage. Les options (casse, membres inconnus, énumérations en chaîne)
/// sont celles de l'ancien JSON par réflexion ; elles sont portées par les deux instances ci-dessous, pas par l'attribut.
/// Un membre <c>init</c> absent du JSON reçoit <c>default</c> du code généré, qui écrase son initialiseur : tout membre lu ici
/// avec une valeur par défaut (<c>= …</c>) se déclare donc en <c>set</c>.
/// </summary>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(VehiclePackageDefinition))]
[JsonSerializable(typeof(VehicleConfiguration))]
[JsonSerializable(typeof(DashboardLightsConfiguration))]
[JsonSerializable(typeof(TireModelSettings))]
[JsonSerializable(typeof(TireThermalSettings))]
[JsonSerializable(typeof(RampLsdConfiguration))]
[JsonSerializable(typeof(EngineFrictionConfiguration))]
[JsonSerializable(typeof(PushToPassConfiguration))]
[JsonSerializable(typeof(HybridConfiguration))]
[JsonSerializable(typeof(BrakesConfiguration))]
[JsonSerializable(typeof(SurfaceCatalog.Data), TypeInfoPropertyName = "SurfaceCatalogData")]
internal sealed partial class PhysicsJsonContext : JsonSerializerContext
{
    /// <summary>Manifestes de véhicule : casse ignorée, membre inconnu refusé, énumérations en chaîne camelCase sans entier.</summary>
    internal static PhysicsJsonContext Vehicle { get; } = new(new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter<Drivetrain>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<DifferentialKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<GearboxKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<AeroElementKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<AeroActivation>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<DamageZone>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    });

    /// <summary>Catalogue de surfaces : casse ignorée, membre inconnu refusé, paramètres de constructeur requis respectés.</summary>
    internal static PhysicsJsonContext Surfaces { get; } = new(new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    });
}
