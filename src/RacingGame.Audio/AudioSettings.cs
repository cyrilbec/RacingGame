using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Audio;

/// <summary>Réglages audio de l'utilisateur (<c>audio.json</c>) : réverbération, chocs de roue et de carrosserie, volume des chocs.</summary>
public sealed record AudioSettings(
    bool ReverbEnabled = true,
    bool WheelImpactsEnabled = true,
    bool BodyImpactsEnabled = true,
    float ImpactVolumeDb = 0f,
    float DrivingSoundVolumeDb = 0f,
    bool SynthEngine = true,
    SoundOutput Output = SoundOutput.Auto)
{
    public const string FileName = "audio.json";
    public const float MinImpactVolumeDb = -24f;
    public const float MaxImpactVolumeDb = 6f;

    public static AudioSettings Default { get; } = new();

    /// <summary>Gain linéaire des sons de conduite synthétisés (vibreur, turbo, frein moteur, buffeting), borné à [-24, +6] dB.</summary>
    public float DrivingSoundGain => MathF.Pow(10f, NormalizedDrivingSoundVolumeDb / 20f);

    /// <summary>Gain linéaire des chocs, volume borné à [-24, +6] dB (non fini : 0 dB).</summary>
    public float ImpactGain => MathF.Pow(10f, NormalizedImpactVolumeDb / 20f);

    /// <summary>Volume ramené dans [-24, +6] dB ; non fini : 0.</summary>
    public AudioSettings Normalized() => this with { Output = Enum.IsDefined(Output) ? Output : SoundOutput.Auto, ImpactVolumeDb = NormalizedImpactVolumeDb, DrivingSoundVolumeDb = NormalizedDrivingSoundVolumeDb };

    private float NormalizedDrivingSoundVolumeDb => float.IsFinite(DrivingSoundVolumeDb) ? Math.Clamp(DrivingSoundVolumeDb, MinImpactVolumeDb, MaxImpactVolumeDb) : 0f;

    // Sans allocation (appelé à chaque image par AudioRuntime.Update) : pas de copie du record.
    private float NormalizedImpactVolumeDb => float.IsFinite(ImpactVolumeDb) ? Math.Clamp(ImpactVolumeDb, MinImpactVolumeDb, MaxImpactVolumeDb) : 0f;

    /// <summary>Fichier absent, illisible ou invalide : <see cref="Default"/>, sans exception.</summary>
    public static AudioSettings Load(string directory)
    {
        try
        {
            using FileStream input = File.OpenRead(Path.Combine(directory, FileName));
            return JsonSerializer.Deserialize(input, AudioSettingsJsonContext.Default.AudioSettings)?.Normalized() ?? Default;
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
                JsonSerializer.Serialize(output, Normalized(), AudioSettingsJsonContext.Default.AudioSettings);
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
[JsonSerializable(typeof(AudioSettings))]
internal sealed partial class AudioSettingsJsonContext : JsonSerializerContext
{
}
