using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary><c>render-settings.json</c> : qualité et mode d'affichage (valeurs numériques des énumérations).</summary>
internal sealed record RenderSettingsFile
{
    public const string FileName = "render-settings.json";

    public int Version { get; init; } = 1;
    public int Quality { get; init; } = (int)HostSettings.DefaultRenderQuality;
    public int Display { get; init; } = (int)HostSettings.DefaultDisplayMode;

    /// <summary>Masque des effets coupés (bits inconnus conservés) ; flou de mouvement coupé par défaut.</summary>
    public int DisabledEffects { get; init; } = 1 << (int)HostRenderEffect.MotionBlur;

    /// <summary>Réglages fins choisis, par nom de <see cref="HostRenderSetting"/> ; absent = suivre le préréglage.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, int>? Settings { get; init; }

    public HostRenderQuality QualityValue => Enum.IsDefined((HostRenderQuality)Quality) ? (HostRenderQuality)Quality : HostSettings.DefaultRenderQuality;

    public HostDisplayMode DisplayValue => Enum.IsDefined((HostDisplayMode)Display) ? (HostDisplayMode)Display : HostSettings.DefaultDisplayMode;

    public RenderSettingsFile With(HostRenderQuality? quality = null, HostDisplayMode? display = null) => this with
    {
        Quality = (int)(quality ?? QualityValue), Display = (int)(display ?? DisplayValue),
    };

    public static RenderSettingsFile Load(string directory)
    {
        try
        {
            using FileStream input = File.OpenRead(Path.Combine(directory, FileName));
            return JsonSerializer.Deserialize(input, HostJsonContext.Default.RenderSettingsFile) ?? new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    /// <summary>Incrémenté à chaque écriture du processus : les copies en cache des lecteurs se savent périmées sans interroger le disque.</summary>
    internal static int Generation => s_generation;

    private static int s_generation;

    public bool Save(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            AtomicJsonFile.Write(Path.Combine(directory, FileName), null, output => JsonSerializer.Serialize(output, this, HostJsonContext.Default.RenderSettingsFile));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            Interlocked.Increment(ref s_generation);
        }
    }
}

/// <summary>Métadonnées JSON générées (sans réflexion) des fichiers propres à l'hôte, options Web.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true)]
[JsonSerializable(typeof(RenderSettingsFile))]
[JsonSerializable(typeof(SessionRequest))]
internal sealed partial class HostJsonContext : JsonSerializerContext
{
}
