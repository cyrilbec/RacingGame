using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;

namespace RacingGame.Controls;

/// <summary>
/// Métadonnées JSON générées (sans réflexion) des profils et des réglages de véhicule. L'attribut porte ce que le générateur décide
/// à la compilation (défauts Web, propriétés en lecture seule ignorées) ; les options d'exécution reprennent celles des deux
/// magasins, avec des énumérations en chaîne qui refusent les entiers.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata,
    WriteIndented = true, IgnoreReadOnlyProperties = true)]
[JsonSerializable(typeof(ProfileLibrary))]
[JsonSerializable(typeof(VehicleSettingsLibrary))]
[JsonSerializable(typeof(VehicleSetupLibrary))]
internal sealed partial class ControlsJsonContext : JsonSerializerContext
{
    internal static ControlsJsonContext Stores { get; } = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        Converters =
        {
            new JsonStringEnumConverter<TransmissionMode>(allowIntegerValues: false),
            new JsonStringEnumConverter<ClutchMode>(allowIntegerValues: false),
            new JsonStringEnumConverter<FfbMode>(allowIntegerValues: false),
            new JsonStringEnumConverter<DigitalBehavior>(allowIntegerValues: false),
            new JsonStringEnumConverter<AxisCalibrationKind>(allowIntegerValues: false),
            new JsonStringEnumConverter<ControlActionKind>(allowIntegerValues: false),
            new JsonStringEnumConverter<DamageMode>(allowIntegerValues: false)
        }
    });
}
