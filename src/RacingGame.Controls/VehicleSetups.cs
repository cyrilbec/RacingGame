using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Setup;

namespace RacingGame.Controls;

/// <summary>Réglages nommés d'une voiture sur un circuit : valeurs par identifiant de réglage (<see cref="SetupCatalog"/>), et le réglage choisi.</summary>
public sealed class VehicleSetupEntry
{
    /// <summary>Nom du réglage choisi ; absent ou « Origine » : le réglage d'origine de la voiture.</summary>
    public string? Selected { get; set; }

    /// <summary>Réglages enregistrés, par nom. Seules les valeurs qui diffèrent de l'origine sont écrites.</summary>
    public Dictionary<string, Dictionary<string, double>> Named { get; set; } = [];
}

/// <summary>
/// Réglages de garage de toutes les voitures : par identifiant de voiture, puis par identifiant de circuit, des réglages nommés.
/// « Origine » est réservé et ne se modifie pas : il n'est jamais enregistré, c'est la voiture telle que décrite par son manifeste.
/// </summary>
public sealed class VehicleSetupLibrary
{
    public const int CurrentVersion = 1;
    public const string OriginName = "Origine";
    public const int MaxNameLength = 40;
    public const int MaxNamedPerStage = 50;

    public int Version { get; set; } = CurrentVersion;
    public Dictionary<string, Dictionary<string, VehicleSetupEntry>> Vehicles { get; set; } = [];
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>Nom utilisable pour un réglage enregistré : espaces réduits, 40 caractères au plus ; null s'il est vide ou réservé.</summary>
    public static string? NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string trimmed = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (trimmed.Length > MaxNameLength) trimmed = trimmed[..MaxNameLength].TrimEnd();
        return trimmed.Length == 0 || IsOrigin(trimmed) ? null : trimmed;
    }

    public static bool IsOrigin(string? name) => string.IsNullOrEmpty(name) || string.Equals(name, OriginName, StringComparison.OrdinalIgnoreCase);

    /// <summary>L'entrée de la voiture sur ce circuit, ou null.</summary>
    public VehicleSetupEntry? Find(string vehicleId, string stageId) =>
        Vehicles.TryGetValue(vehicleId, out var stages) && stages.TryGetValue(stageId, out var entry) ? entry : null;

    /// <summary>Noms des réglages enregistrés, triés (« Origine » n'y figure pas).</summary>
    public IReadOnlyList<string> Names(string vehicleId, string stageId) =>
        Find(vehicleId, stageId) is { } entry ? [.. entry.Named.Keys.Order(StringComparer.OrdinalIgnoreCase)] : [];

    /// <summary>Nom du réglage choisi : « Origine » s'il n'y en a pas ou si celui choisi n'existe plus.</summary>
    public string SelectedName(string vehicleId, string stageId) =>
        Find(vehicleId, stageId) is { Selected: { } selected } entry && FindName(entry, selected) is { } found ? found : OriginName;

    /// <summary>Le réglage choisi ; le réglage d'origine (vide) sans choix.</summary>
    public VehicleSetup Selected(string vehicleId, string stageId) => Get(vehicleId, stageId, SelectedName(vehicleId, stageId));

    /// <summary>Le réglage nommé ; vide pour « Origine » ou un nom inconnu.</summary>
    public VehicleSetup Get(string vehicleId, string stageId, string name) =>
        Find(vehicleId, stageId) is { } entry && FindName(entry, name) is { } found
            ? VehicleSetup.Of(entry.Named[found].Select(pair => pair)) : VehicleSetup.Origin;

    public bool Select(string vehicleId, string stageId, string name)
    {
        if (IsOrigin(name))
        {
            if (Find(vehicleId, stageId) is { } existing) existing.Selected = null;
            return true;
        }

        if (Find(vehicleId, stageId) is not { } entry || FindName(entry, name) is not { } found) return false;
        entry.Selected = found;
        return true;
    }

    /// <summary>Enregistre (ou remplace) un réglage nommé et le choisit. Faux : nom vide ou réservé, ou trop de réglages sur ce circuit.</summary>
    public bool Save(string vehicleId, string stageId, string name, VehicleSetup setup)
    {
        if (string.IsNullOrWhiteSpace(vehicleId) || string.IsNullOrWhiteSpace(stageId) || NormalizeName(name) is not { } clean) return false;
        if (!Vehicles.TryGetValue(vehicleId, out var stages)) Vehicles[vehicleId] = stages = [];
        if (!stages.TryGetValue(stageId, out var entry)) stages[stageId] = entry = new();
        string key = FindName(entry, clean) ?? clean;
        if (!entry.Named.ContainsKey(key) && entry.Named.Count >= MaxNamedPerStage) return false;
        entry.Named[key] = setup.Values.ToDictionary(pair => pair.Key, pair => pair.Value);
        entry.Selected = key;
        return true;
    }

    /// <summary>Supprime un réglage nommé ; le choix retombe sur « Origine » s'il était choisi.</summary>
    public bool Delete(string vehicleId, string stageId, string name)
    {
        if (Find(vehicleId, stageId) is not { } entry || FindName(entry, name) is not { } found) return false;
        entry.Named.Remove(found);
        if (string.Equals(entry.Selected, found, StringComparison.OrdinalIgnoreCase)) entry.Selected = null;
        return true;
    }

    private static string? FindName(VehicleSetupEntry entry, string name) =>
        entry.Named.Keys.FirstOrDefault(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Écarte les noms réservés ou trop longs et les valeurs non finies d'un fichier lu.</summary>
    internal VehicleSetupLibrary Normalized()
    {
        Dictionary<string, Dictionary<string, VehicleSetupEntry>> vehicles = [];
        foreach ((string vehicleId, var stages) in Vehicles)
        {
            if (string.IsNullOrWhiteSpace(vehicleId) || stages is null) continue;
            Dictionary<string, VehicleSetupEntry> kept = [];
            foreach ((string stageId, VehicleSetupEntry? entry) in stages)
            {
                if (string.IsNullOrWhiteSpace(stageId) || entry?.Named is null) continue;
                VehicleSetupEntry clean = new();
                foreach ((string name, var values) in entry.Named)
                {
                    if (NormalizeName(name) is not { } cleanName || values is null || clean.Named.Count >= MaxNamedPerStage) continue;
                    clean.Named[cleanName] = values.Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && double.IsFinite(pair.Value))
                        .ToDictionary(pair => pair.Key, pair => pair.Value);
                }

                clean.Selected = entry.Selected is { } selected && FindName(clean, selected) is { } found ? found : null;
                kept[stageId] = clean;
            }

            if (kept.Count > 0) vehicles[vehicleId] = kept;
        }

        return new() { Version = Version, Vehicles = vehicles, Unknown = Unknown };
    }
}

/// <summary>Library est nul quand rien d'utilisable n'a été lu ; Warning est renseigné quand un fichier existait mais était inutilisable ou récupéré.</summary>
public sealed record VehicleSetupLoadResult(VehicleSetupLibrary? Library, string? Warning);

/// <summary>Enregistre les réglages de garage (<c>vehicle-setups.json</c>) avec les garanties de <see cref="VehicleSettingsStore"/> : écriture atomique, copie de secours, version.</summary>
public sealed class VehicleSetupStore
{
    public const string FileName = "vehicle-setups.json";
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _path;
    private readonly string _backup;

    public VehicleSetupStore(string directory)
    {
        _directory = Path.GetFullPath(directory);
        _path = Path.Combine(_directory, FileName);
        _backup = _path + ".bak";
    }

    /// <summary>Aucun fichier : (null, null), l'appelant part d'une bibliothèque vide. Un fichier corrompu retombe sur la copie de secours.</summary>
    public VehicleSetupLoadResult Load()
    {
        lock (_gate)
        {
            var primary = Read(_path);
            if (primary.Library is not null) return primary;
            var backup = Read(_backup);
            if (backup.Library is not null)
                return new(backup.Library, "La dernière copie valide des réglages de garage a été récupérée.");
            return new(null, primary.Warning ?? backup.Warning);
        }
    }

    public void Save(VehicleSetupLibrary library)
    {
        lock (_gate)
        {
            if (Validate(library) is { } error) throw new InvalidDataException(error);
            Directory.CreateDirectory(_directory);
            var primary = Read(_path);
            if (primary.Library is null && AtomicJsonFile.IsNewerVersion(_path, VehicleSetupLibrary.CurrentVersion))
                throw new InvalidDataException("Ce fichier a été créé avec une version plus récente de RacingGame.");
            AtomicJsonFile.Write(_path, primary.Library is not null ? _backup : null,
                output => JsonSerializer.Serialize(output, library, ControlsJsonContext.Stores.VehicleSetupLibrary));
        }
    }

    private static string? Validate(VehicleSetupLibrary library) =>
        library.Version != VehicleSetupLibrary.CurrentVersion ? "La version des réglages de garage est invalide."
        : library.Vehicles is null ? "Les réglages de garage sont manquants." : null;

    private static VehicleSetupLoadResult Read(string path)
    {
        try
        {
            using FileStream input = File.OpenRead(path);
            var library = JsonSerializer.Deserialize(input, ControlsJsonContext.Stores.VehicleSetupLibrary);
            if (library is null) return new(null, "Le fichier des réglages de garage est vide.");
            if (Validate(library) is { } error) return new(null, error);
            return new(library.Normalized(), null);
        }
        catch (FileNotFoundException) { return new(null, null); }
        catch (DirectoryNotFoundException) { return new(null, null); }
        catch (JsonException) { return new(null, "Le format du fichier des réglages de garage est invalide."); }
        catch (IOException exception) { return new(null, $"Lecture des réglages de garage impossible. {exception.Message}"); }
        catch (UnauthorizedAccessException exception) { return new(null, $"Lecture des réglages de garage impossible. {exception.Message}"); }
    }
}
