using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace RacingGame.Controls;

public sealed record ProfileLoadResult(ProfileLibrary? Library, string? Warning);

/// <summary>Persists an entire library as one transaction, including the active profile.</summary>
public sealed class ProfileStore
{
    public const string FileName = "controls-profiles.json";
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

    public ProfileStore(string directory)
    {
        _directory = Path.GetFullPath(directory);
        _path = Path.Combine(_directory, FileName);
        _backup = _path + ".bak";
    }

    public ProfileLoadResult Load()
    {
        lock (_gate)
        {
            var primary = Read(_path);
            if (primary.Library is not null) return primary;
            var backup = Read(_backup);
            if (backup.Library is not null)
                return new(backup.Library, "La dernière copie valide des profils a été récupérée.");
            return new(null, primary.Warning ?? backup.Warning);
        }
    }

    public void Save(ProfileLibrary library)
    {
        lock (_gate)
        {
            if (ProfileValidation.Validate(library) is { } error) throw new InvalidDataException(error);

            Directory.CreateDirectory(_directory);
            var primary = Read(_path);
            if (primary.Library is null && AtomicJsonFile.IsNewerVersion(_path, ProfileLibrary.CurrentVersion))
                throw new InvalidDataException("Ce fichier a été créé avec une version plus récente de RacingGame.");

            // Keep any valid backup intact when repairing an invalid primary file.
            AtomicJsonFile.Write(_path, primary.Library is not null ? _backup : null,
                output => JsonSerializer.Serialize(output, library, Json));
        }
    }

    /// <summary>
    /// Profiles saved before the direct drive processor carry a filter, an 80 N·m reference and a multiplier that no
    /// longer mean anything. Their force feedback settings are reset to the defaults, keeping only the output sign.
    /// </summary>
    private static void MigrateForceFeedback(JsonNode? root)
    {
        if (root?["profiles"] is not JsonArray profiles) return;
        foreach (JsonNode? profile in profiles)
        {
            if (profile?["ffb"] is not JsonObject ffb || ffb["settings"] is not JsonObject settings ||
                settings.ContainsKey("directDriveRevision")) continue;
            JsonObject migrated = new() { ["directDriveRevision"] = 1 };
            if (settings["sign"] is JsonNode sign) migrated["sign"] = sign.DeepClone();
            ffb["settings"] = migrated;
        }
    }

    private static ProfileLoadResult Read(string path)
    {
        try
        {
            using FileStream input = File.OpenRead(path);
            JsonNode? root = JsonNode.Parse(input);
            MigrateForceFeedback(root);
            ProfileLibrary? library = root.Deserialize<ProfileLibrary>(Json);
            if (library is null) return new(null, "Le fichier des profils est vide.");
            return ProfileValidation.Validate(library) is { } error ? new(null, error) : new(library, null);
        }
        catch (FileNotFoundException) { return new(null, null); }
        catch (DirectoryNotFoundException) { return new(null, null); }
        catch (JsonException) { return new(null, "Le format du fichier des profils est invalide."); }
        catch (IOException exception) { return new(null, $"Lecture des profils impossible. {exception.Message}"); }
        catch (UnauthorizedAccessException exception) { return new(null, $"Lecture des profils impossible. {exception.Message}"); }
    }
}
