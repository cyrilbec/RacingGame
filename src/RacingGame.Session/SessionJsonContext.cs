using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>
/// Métadonnées JSON générées (sans réflexion) du paquet de spéciale. L'attribut porte ce que le générateur décide à la compilation
/// (champs de Vector3, noms) ; les options d'exécution reprennent celles de l'ancien JSON par réflexion.
/// </summary>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, IncludeFields = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(StagePackage))]
[JsonSerializable(typeof(StagePackage.RouteDefinition), TypeInfoPropertyName = "RouteDefinition")]
[JsonSerializable(typeof(StageProp[]), TypeInfoPropertyName = "StagePropArray")]
[JsonSerializable(typeof(StageSolid[]), TypeInfoPropertyName = "StageSolidArray")]
[JsonSerializable(typeof(KerbTeethDefinition))]
[JsonSerializable(typeof(SlabsDefinition))]
[JsonSerializable(typeof(RoadProfileDefinition))]
internal sealed partial class SessionJsonContext : JsonSerializerContext
{
    internal static SessionJsonContext Stage { get; } = new(new JsonSerializerOptions
    {
        IncludeFields = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter<StagePropKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<SurfaceMaterialId>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    });
}
