using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Audio;

namespace EngineSound;

/// <summary>Emplacements dans le dépôt et lecture du véhicule (content/vehicles/&lt;id&gt;/vehicle.json).</summary>
public sealed class Project
{
    public string Root { get; }
    public string Output(string id) => Path.Combine(Root, "artifacts", "engine_sound", id);
    public string Recordings(string id) => Path.Combine(Output(id), "recordings");
    public string VehicleFolder(string id) => Path.Combine(Root, "content", "vehicles", id);

    private Project(string root) => Root = root;

    public static Project Find()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            for (DirectoryInfo? d = new(start); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "RacingGame.sln"))) return new Project(d.FullName);
        throw new DirectoryNotFoundException("Racine du dépôt introuvable (RacingGame.sln).");
    }

    public IReadOnlyList<string> Vehicles() => Directory.GetDirectories(Path.Combine(Root, "content", "vehicles"))
        .Where(d => File.Exists(Path.Combine(d, "vehicle.json"))).Select(d => Path.GetFileName(d)!).Order().ToList();

    public JsonObject? Vehicle(string id)
    {
        string path = Path.Combine(VehicleFolder(id), "vehicle.json");
        return File.Exists(path)
            ? JsonNode.Parse(File.ReadAllText(path), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
            : null;
    }

    /// <summary>Réglage du véhicule (<c>audio.engineSynth</c> et <c>audio.carSynth</c>) ; ralenti et régime maximal viennent du bloc physique.</summary>
    public EnginePreset Preset(string id)
    {
        JsonObject? vehicle = Vehicle(id);
        EngineSynthSpec? spec = null;
        if (vehicle?["audio"]?["engineSynth"] is JsonObject section)
        {
            JsonObject enabled = (JsonObject)section.DeepClone();
            enabled.Remove("enabled");
            using JsonDocument document = JsonDocument.Parse(enabled.ToJsonString());
            spec = EngineSynthSpec.Parse(document.RootElement);
        }
        CarSynthSpec car = new();
        if (vehicle?["audio"]?["carSynth"] is JsonObject sounds)
        {
            using JsonDocument document = JsonDocument.Parse(sounds.ToJsonString());
            car = CarSynthSpec.Parse(document.RootElement);
        }
        return new EnginePreset
        {
            Name = vehicle?["displayName"]?.GetValue<string>() ?? id,
            Spec = spec ?? new EngineSynthSpec(),
            Car = car,
            IdleRpm = FindNumber(vehicle, "idleRpm") ?? 1200,
            RedlineRpm = FindNumber(vehicle, "redlineRpm") ?? 8500
        };
    }

    /// <summary>Remplace la seule section <c>audio.engineSynth</c> de <c>vehicle.json</c>, sans reformater le reste.</summary>
    public void SaveEngine(string id, EngineSynthSpec spec)
    {
        spec.Validate();
        SaveSection(id, "engineSynth", newLine => Tunable.ToJson(spec, "    ", newLine));
    }

    /// <summary>De même pour <c>audio.carSynth</c>.</summary>
    public void SaveCar(string id, CarSynthSpec spec) => SaveSection(id, "carSynth", newLine => Tunable.ToJson(spec, "    ", newLine));

    private void SaveSection(string id, string name, Func<string, string> json)
    {
        string path = Path.Combine(VehicleFolder(id), "vehicle.json");
        string text = File.ReadAllText(path), newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        int key = text.IndexOf($"\"{name}\"", StringComparison.Ordinal);
        if (key >= 0)
        {
            int open = text.IndexOf('{', key), depth = 0, close = open;
            for (; close < text.Length; close++)
                if (text[close] == '{') depth++;
                else if (text[close] == '}' && --depth == 0) break;
            text = string.Concat(text.AsSpan(0, open), json(newLine), text.AsSpan(close + 1));
        }
        else
        {
            int audio = text.IndexOf("\"audio\"", StringComparison.Ordinal);
            if (audio < 0) throw new InvalidDataException($"{path} : section audio absente.");
            int open = text.IndexOf('{', audio);
            text = text.Insert(open + 1, $"{newLine}    \"{name}\": {json(newLine)},");
        }
        File.WriteAllText(path, text);
    }

    private static double? FindNumber(JsonNode? node, string name)
    {
        if (node is JsonObject o)
        {
            if (o.TryGetPropertyValue(name, out JsonNode? v) && v is JsonValue value && value.TryGetValue(out double number)) return number;
            foreach (var pair in o)
                if (FindNumber(pair.Value, name) is { } found) return found;
        }
        else if (node is JsonArray a)
            foreach (JsonNode? child in a)
                if (FindNumber(child, name) is { } found) return found;
        return null;
    }
}
