using RacingGame.ForceFeedback;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RacingGame.Controls;

public sealed record ProfileLoadResult(ProfileLibrary? Library, string? Warning);

/// <summary>Persists an entire library as one transaction, including the active profile.</summary>
public sealed class ProfileStore
{
    public const string FileName = "controls-profiles.json";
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
                output => JsonSerializer.Serialize(output, library, ControlsJsonContext.Stores.ProfileLibrary));
        }
    }

    /// <summary>
    /// Profiles saved before the physical-torque sliders (revision below 2) are migrated: the removed gains (front saturation, rear
    /// slip, ABS, virtual inertia, friction, low band) are forgotten, the output sign and, from revision 1 (direct drive), the steering
    /// weight are kept; the global force lives outside the settings. Profiles without a revision (belt-drive era: filter, 80 N·m
    /// reference, meaningless multiplier) keep only the sign.
    /// </summary>
    private static void MigrateForceFeedback(JsonNode? root)
    {
        if (root?["profiles"] is not JsonArray profiles) return;
        foreach (JsonNode? profile in profiles)
        {
            if (profile?["ffb"] is not JsonObject ffb || ffb["settings"] is not JsonObject settings) continue;
            int revision = settings["directDriveRevision"] is JsonNode node && node.GetValueKind() == System.Text.Json.JsonValueKind.Number
                ? node.GetValue<int>() : 0;
            if (revision >= ForceFeedbackSettings.CurrentRevision) continue;
            JsonObject migrated = new() { ["directDriveRevision"] = ForceFeedbackSettings.CurrentRevision };
            if (settings["sign"] is JsonNode sign) migrated["sign"] = sign.DeepClone();
            if (revision >= 1 && settings["nominalGain"] is JsonNode weight) migrated["nominalGain"] = weight.DeepClone();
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
            ProfileLibrary? library = root.Deserialize(ControlsJsonContext.Stores.ProfileLibrary);
            if (library is null) return new(null, "Le fichier des profils est vide.");
            foreach (ControlProfile? profile in library.Profiles ?? [])
                if (profile is { FreeCameraKeysRevision: 0, Bindings: not null } && profile.Bindings.All(row => row is not null))
                    ControlDefaults.AddFreeCameraKeys(profile);
            foreach (ControlProfile? profile in library.Profiles ?? [])
                if (profile is { PhotoKeysRevision: 0, Bindings: not null } && profile.Bindings.All(row => row is not null))
                    ControlDefaults.AddPhotoKeys(profile);
            foreach (ControlProfile? profile in library.Profiles ?? [])
                if (profile is { PowertrainKeysRevision: 0, Bindings: not null } && profile.Bindings.All(row => row is not null))
                    ControlDefaults.AddPowertrainKeys(profile);
            foreach (ControlProfile? profile in library.Profiles ?? [])
                if (profile is { ReportKeyRevision: 0, Bindings: not null } && profile.Bindings.All(row => row is not null))
                    ControlDefaults.AddReportKey(profile);
            return ProfileValidation.Validate(library) is { } error ? new(null, error) : new(library, null);
        }
        catch (FileNotFoundException) { return new(null, null); }
        catch (DirectoryNotFoundException) { return new(null, null); }
        catch (JsonException) { return new(null, "Le format du fichier des profils est invalide."); }
        catch (IOException exception) { return new(null, $"Lecture des profils impossible. {exception.Message}"); }
        catch (UnauthorizedAccessException exception) { return new(null, $"Lecture des profils impossible. {exception.Message}"); }
    }
}
