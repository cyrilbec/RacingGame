using System.Text.Json;
using RacingGame.Controls;

namespace RacingGame.Host;

// Réglage « Oiseaux » (wildlife-settings.json) : magasin JSON propre à l'hôte, lu et écrit à la main (pas de contexte généré).
public sealed partial class HostSettings
{
    public const string WildlifeFileName = "wildlife-settings.json";

    private WildlifeSettingsView? _wildlife;

    public static WildlifeSettingsView DefaultWildlife { get; } = new(HostBirdDensity.Normal);

    /// <summary>Densité des oiseaux ; fichier absent ou illisible : « Normal ».</summary>
    public WildlifeSettingsView Wildlife => _wildlife ??= LoadWildlife(_directory);

    /// <summary>Enregistre la densité ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetWildlife(WildlifeSettingsView view)
    {
        HostBirdDensity birds = Enum.IsDefined(view.Birds) ? view.Birds : DefaultWildlife.Birds;
        WildlifeSettingsView saved = new(birds);
        _wildlife = saved;
        try
        {
            Directory.CreateDirectory(_directory);
            AtomicJsonFile.Write(Path.Combine(_directory, WildlifeFileName), null, output =>
            {
                using Utf8JsonWriter writer = new(output, new JsonWriterOptions { Indented = true });
                writer.WriteStartObject();
                writer.WriteNumber("version", 1);
                writer.WriteNumber("birds", (int)birds);
                writer.WriteEndObject();
            });
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static WildlifeSettingsView LoadWildlife(string directory)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, WildlifeFileName)));
            if (!document.RootElement.TryGetProperty("birds", out JsonElement value) || !value.TryGetInt32(out int birds)) return DefaultWildlife;
            return Enum.IsDefined((HostBirdDensity)birds) ? new((HostBirdDensity)birds) : DefaultWildlife;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return DefaultWildlife;
        }
    }
}
