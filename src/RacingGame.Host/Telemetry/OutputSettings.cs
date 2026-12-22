using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Host;

/// <summary>
/// Sorties de ressenti de l'utilisateur (<c>outputs.json</c>) : télémétrie sortante par mémoire partagée et par UDP, canal tactile
/// (vibreurs d'assise sur un périphérique audio choisi). Tout est éteint par défaut ; la prise en compte se fait au prochain démarrage de
/// la partie. Voir <c>docs/telemetrie-sortante.md</c>.
/// </summary>
public sealed record OutputSettings(
    bool SharedMemory = false,
    bool Udp = false,
    string UdpAddress = OutputSettings.DefaultAddress,
    int UdpPort = OutputSettings.DefaultPort,
    int RateHz = OutputSettings.DefaultRateHz,
    bool Haptic = false,
    string HapticDevice = "",
    int HapticGainPercent = OutputSettings.DefaultHapticGainPercent)
{
    public const string FileName = "outputs.json";
    public const string DefaultAddress = "127.0.0.1";
    public const int DefaultPort = 49444;
    public const int MinPort = 1024, MaxPort = 65535;
    public const int DefaultRateHz = 60, MinRateHz = 10, MaxRateHz = 360;
    public const int DefaultHapticGainPercent = 50, MaxHapticGainPercent = 200;

    public static OutputSettings Default { get; } = new();

    /// <summary>La télémétrie sortante est demandée par au moins une sortie.</summary>
    public bool TelemetryEnabled => SharedMemory || Udp;

    /// <summary>Gain linéaire du canal tactile.</summary>
    public float HapticGain => Math.Clamp(HapticGainPercent, 0, MaxHapticGainPercent) / 100f;

    /// <summary>Valeurs ramenées dans leurs bornes ; adresse vide : <see cref="DefaultAddress"/>.</summary>
    public OutputSettings Normalized() => this with
    {
        UdpAddress = string.IsNullOrWhiteSpace(UdpAddress) ? DefaultAddress : UdpAddress.Trim(),
        UdpPort = Math.Clamp(UdpPort, MinPort, MaxPort),
        RateHz = Math.Clamp(RateHz, MinRateHz, MaxRateHz),
        HapticDevice = HapticDevice?.Trim() ?? "",
        HapticGainPercent = Math.Clamp(HapticGainPercent, 0, MaxHapticGainPercent),
    };

    /// <summary>Fichier absent, illisible ou invalide : <see cref="Default"/>, sans exception.</summary>
    public static OutputSettings Load(string directory)
    {
        try
        {
            using FileStream input = File.OpenRead(Path.Combine(directory, FileName));
            return JsonSerializer.Deserialize(input, OutputSettingsJsonContext.Default.OutputSettings)?.Normalized() ?? Default;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return Default;
        }
    }

    /// <summary>Écrit par remplacement atomique ; <c>false</c> si le disque refuse.</summary>
    public bool Save(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, FileName);
            string temporary = path + ".tmp";
            using (FileStream output = File.Create(temporary))
                JsonSerializer.Serialize(output, Normalized(), OutputSettingsJsonContext.Default.OutputSettings);
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true)]
[JsonSerializable(typeof(OutputSettings))]
internal sealed partial class OutputSettingsJsonContext : JsonSerializerContext
{
}
