using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Controls;

/// <summary>Library is null when nothing usable was read; Warning is set when a file existed but was unusable or recovered.</summary>
public sealed record VehicleSettingsLoadResult(VehicleSettingsLibrary? Library, string? Warning);

/// <summary>Persists per-vehicle settings with the same guarantees as <see cref="ProfileStore"/>.</summary>
public sealed class VehicleSettingsStore
{
    public const string FileName = "vehicle-settings.json";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _path;
    private readonly string _backup;

    public VehicleSettingsStore(string directory)
    {
        _directory = Path.GetFullPath(directory);
        _path = Path.Combine(_directory, FileName);
        _backup = _path + ".bak";
    }

    /// <summary>No file at all gives (null, null): the caller may migrate. A corrupted file falls back to the backup.</summary>
    public VehicleSettingsLoadResult Load()
    {
        lock (_gate)
        {
            var primary = Read(_path);
            if (primary.Library is not null) return primary;
            var backup = Read(_backup);
            if (backup.Library is not null)
                return new(backup.Library, "La dernière copie valide des réglages des véhicules a été récupérée.");
            return new(null, primary.Warning ?? backup.Warning);
        }
    }

    public void Save(VehicleSettingsLibrary library)
    {
        lock (_gate)
        {
            if (Validate(library) is { } error) throw new InvalidDataException(error);
            Directory.CreateDirectory(_directory);
            var primary = Read(_path);
            if (primary.Library is null && AtomicJsonFile.IsNewerVersion(_path, VehicleSettingsLibrary.CurrentVersion))
                throw new InvalidDataException("Ce fichier a été créé avec une version plus récente de RacingGame.");
            AtomicJsonFile.Write(_path, primary.Library is not null ? _backup : null,
                output => JsonSerializer.Serialize(output, library, Json));
        }
    }

    private static string? Validate(VehicleSettingsLibrary library) =>
        library.Version != VehicleSettingsLibrary.CurrentVersion ? "La version des réglages des véhicules est invalide."
        : library.Vehicles is null ? "Les réglages des véhicules sont manquants." : null;

    private static VehicleSettingsLoadResult Read(string path)
    {
        try
        {
            using FileStream input = File.OpenRead(path);
            var library = JsonSerializer.Deserialize<VehicleSettingsLibrary>(input, Json);
            if (library is null) return new(null, "Le fichier des réglages des véhicules est vide.");
            if (Validate(library) is { } error) return new(null, error);
            library.Vehicles = library.Vehicles
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Key) && entry.Value is not null)
                .ToDictionary(entry => entry.Key, entry => entry.Value.Normalized());
            return new(library, null);
        }
        catch (FileNotFoundException) { return new(null, null); }
        catch (DirectoryNotFoundException) { return new(null, null); }
        catch (JsonException) { return new(null, "Le format du fichier des réglages des véhicules est invalide."); }
        catch (IOException exception) { return new(null, $"Lecture des réglages des véhicules impossible. {exception.Message}"); }
        catch (UnauthorizedAccessException exception) { return new(null, $"Lecture des réglages des véhicules impossible. {exception.Message}"); }
    }
}
