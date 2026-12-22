using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Frontend.Settings;

/// <summary>Métadonnées JSON générées (sans réflexion) des réglages du client, options Web.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true)]
[JsonSerializable(typeof(SimulationSettings))]
[JsonSerializable(typeof(WeatherSettings))]
[JsonSerializable(typeof(TimeSettingsFile))]
[JsonSerializable(typeof(RubberLevelSettingsStore))]
[JsonSerializable(typeof(ViewFeelSettings))]
internal sealed partial class FrontendJsonContext : JsonSerializerContext
{
}
