using System.Globalization;
using System.Net;
using System.Text.Json;
using RacingGame.Physics.Weather;
using RacingGame.Race.Protocol;
using RacingGame.Session;

namespace RacingGame.Race.Dedicated;

/// <summary>Réglages d'un serveur dédié, lus de <c>server.json</c> (contrat-programmes.md, section 3). Un champ inconnu ou une valeur hors bornes est refusé par un message.</summary>
public sealed record ServerConfig
{
    public const string DefaultFile = "server.json";
    public const int MaxPort = 65535;
    public const int MaxHumansLimit = SimulatedNetwork.MaxClients;

    public string Content { get; init; } = "content";
    public string Stage { get; init; } = "sebring";
    public int Laps { get; init; } = 10;
    public int Ai { get; init; } = 14;
    public string AiVehicle { get; init; } = "porsche_992_gt3_cup";
    public int Hz { get; init; } = SimulationRate.DefaultFrequencyHz;
    /// <summary>Port d'écoute ; 0 : le système en choisit un (affiché dans le code de connexion).</summary>
    public int Port { get; init; } = 47800;
    public int MaxHumans { get; init; } = MaxHumansLimit;
    public WeatherPreset Weather { get; init; } = WeatherPreset.Dry;
    public float Rubber { get; init; } = .5f;
    /// <summary>Clé de partie en base32 ; null : tirée au démarrage.</summary>
    public byte[]? Key { get; init; }
    /// <summary>Adresse d'écoute ; <see cref="IPAddress.Any"/> par défaut.</summary>
    public IPAddress Bind { get; init; } = IPAddress.Any;
    /// <summary>Niveau des IA, de 0 à 100 (contrat-pilotes.md, § 3).</summary>
    public int AiLevel { get; init; } = 80;
    /// <summary>Graine des personnalités et du bruit des IA.</summary>
    public ulong AiSeed { get; init; } = 1;
    /// <summary>Dossier de cache des lignes de repli des IA ; null : <c>AiLineSource.DefaultCacheDirectory</c>.</summary>
    public string? AiCache { get; init; }

    private static readonly string[] Known = ["content", "stage", "laps", "ai", "aiVehicle", "hz", "port", "maxHumans", "weather", "rubber", "key", "bind", "aiLevel", "aiSeed", "aiCache"];

    /// <summary>Lit et valide un fichier ; faux avec le message à afficher sinon.</summary>
    public static bool TryLoad(string path, out ServerConfig config, out string error)
    {
        config = new ServerConfig();
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = $"{path} : lecture impossible ({exception.Message})";
            return false;
        }
        if (!TryParse(text, Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".", out config, out error))
        {
            error = $"{path} : {error}";
            return false;
        }
        return true;
    }

    /// <summary>Valide le texte JSON ; les chemins relatifs de <c>content</c> se résolvent depuis <paramref name="baseDirectory"/>.</summary>
    public static bool TryParse(string json, string baseDirectory, out ServerConfig config, out string error)
    {
        config = new ServerConfig();
        error = "";
        JsonDocument document;
        try { document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
        catch (JsonException exception)
        {
            error = $"JSON invalide ({exception.Message})";
            return false;
        }
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object) { error = "un objet JSON est attendu"; return false; }
            ServerConfig result = new();
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                string name = property.Name;
                JsonElement value = property.Value;
                if (Array.IndexOf(Known, name) < 0) { error = $"champ inconnu « {name} »"; return false; }
                string? problem = name switch
                {
                    "content" => Text(value, out string content) ?? Set(ref result, result with { Content = content }),
                    "stage" => Text(value, out string stage) ?? (StagePackage.IsId(stage) ? Set(ref result, result with { Stage = stage }) : "identifiant invalide"),
                    "laps" => Integer(value, 1, RaceFormat.MaxLaps, out int laps) ?? Set(ref result, result with { Laps = laps }),
                    "ai" => Integer(value, 0, ParticipantId.MaxParticipants - 1, out int ai) ?? Set(ref result, result with { Ai = ai }),
                    "aiVehicle" => Text(value, out string vehicle) ?? (StagePackage.IsId(vehicle) ? Set(ref result, result with { AiVehicle = vehicle }) : "identifiant invalide"),
                    "hz" => Integer(value, 1, 100000, out int hz) ?? (hz is 400 or 800 or 1000 or 2000 ? Set(ref result, result with { Hz = hz }) : "400, 800, 1000 ou 2000 attendu"),
                    "port" => Integer(value, 0, MaxPort, out int port) ?? Set(ref result, result with { Port = port }),
                    "maxHumans" => Integer(value, 1, MaxHumansLimit, out int humans) ?? Set(ref result, result with { MaxHumans = humans }),
                    "weather" => Text(value, out string weather) ?? (Enum.TryParse(weather, ignoreCase: true, out WeatherPreset preset) && Enum.IsDefined(preset)
                        ? Set(ref result, result with { Weather = preset }) : $"préréglage inconnu « {weather} » ({string.Join(", ", Enum.GetNames<WeatherPreset>())})"),
                    "rubber" => Number(value, 0d, 1d, out double rubber) ?? Set(ref result, result with { Rubber = (float)rubber }),
                    "key" => Text(value, out string key) ?? (TryKey(key, out byte[] bytes) ? Set(ref result, result with { Key = bytes }) : "26 caractères en base32 attendus"),
                    "aiLevel" => Integer(value, 0, 100, out int aiLevel) ?? Set(ref result, result with { AiLevel = aiLevel }),
                    "aiSeed" => Integer(value, 0, int.MaxValue, out int aiSeed) ?? Set(ref result, result with { AiSeed = (ulong)aiSeed }),
                    "aiCache" => Text(value, out string aiCache) ?? Set(ref result, result with { AiCache = Path.GetFullPath(aiCache, baseDirectory) }),
                    _ => Text(value, out string bind) ?? (IPAddress.TryParse(bind, out IPAddress? address) ? Set(ref result, result with { Bind = address }) : "adresse IP invalide"),
                };
                if (problem is not null) { error = $"{name} : {problem}"; return false; }
            }
            if (result.Ai + result.MaxHumans > ParticipantId.MaxParticipants)
            {
                error = $"ai + maxHumans ne dépasse pas {ParticipantId.MaxParticipants} participants";
                return false;
            }
            string content2 = Path.GetFullPath(result.Content, baseDirectory);
            if (!File.Exists(Path.Combine(content2, "stages", result.Stage, "stage.json"))) { error = $"circuit absent : {Path.Combine(content2, "stages", result.Stage, "stage.json")}"; return false; }
            if (result.Ai > 0 && !File.Exists(Path.Combine(content2, "vehicles", result.AiVehicle, "vehicle.json")))
            {
                error = $"véhicule des IA absent : {Path.Combine(content2, "vehicles", result.AiVehicle, "vehicle.json")}";
                return false;
            }
            config = result with { Content = content2 };
            return true;
        }
    }

    private static string? Set(ref ServerConfig target, ServerConfig value)
    {
        target = value;
        return null;
    }

    private static string? Text(JsonElement value, out string text)
    {
        text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        return value.ValueKind == JsonValueKind.String && text.Length > 0 ? null : "un texte non vide est attendu";
    }

    private static string? Integer(JsonElement value, int min, int max, out int number)
    {
        number = 0;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out number)) return "un entier est attendu";
        return number < min || number > max ? string.Create(CultureInfo.InvariantCulture, $"{number} hors de [{min} ; {max}]") : null;
    }

    private static string? Number(JsonElement value, double min, double max, out double number)
    {
        number = 0;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out number)) return "un nombre est attendu";
        return !(number >= min && number <= max) ? string.Create(CultureInfo.InvariantCulture, $"{number} hors de [{min} ; {max}]") : null;
    }

    private static bool TryKey(string text, out byte[] key)
    {
        key = new byte[ConnectionCode.KeyBytes];
        return ConnectionCode.TryDecodeKey(text, key);
    }
}
