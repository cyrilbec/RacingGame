using System.Text.Json;
using System.Text.Json.Nodes;

namespace EngineSound;

/// <summary>Emplacements dans le dépôt, et lecture et écriture du véhicule (content/vehicles/&lt;id&gt;/vehicle.json).</summary>
public sealed class Project
{
    public string Root { get; }
    public string Captures(string id) => Path.Combine(Root, "artifacts", "engine_sound", id, "captures");
    public string VehicleFolder(string id) => Path.Combine(Root, "content", "vehicles", id);

    private Project(string root) => Root = root;

    public static Project Find()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            for (DirectoryInfo? d = new(start); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "RacingGame.sln"))) return new Project(d.FullName);
        throw new DirectoryNotFoundException("Racine du dépôt introuvable (RacingGame.sln).");
    }

    /// <summary>Les véhicules du jeu qui ont un moteur à tubes.</summary>
    public IReadOnlyList<string> Vehicles() => Directory.GetDirectories(Path.Combine(Root, "content", "vehicles"))
        .Select(d => Path.GetFileName(d)!).Where(id => Pipes(id) is not null).Order().ToList();

    public JsonObject? Vehicle(string id)
    {
        string path = Path.Combine(VehicleFolder(id), "vehicle.json");
        return File.Exists(path)
            ? JsonNode.Parse(File.ReadAllText(path), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
            : null;
    }

    /// <summary>Bloc <c>audio.pipeEngine</c> du véhicule, tel qu'il est écrit ; nul s'il n'en a pas.</summary>
    public string? Pipes(string id) => Vehicle(id)?["audio"]?["pipeEngine"]?.ToJsonString();

    /// <summary>
    /// Change dans <c>vehicle.json</c> les seules clés données de chaque bloc, bloc créé avant <c>pipeEngine</c> s'il manque. Le reste du
    /// fichier et ses fins de ligne sont gardés.
    /// </summary>
    public void Save(string id, params (string Block, JsonObject Changes)[] blocks)
    {
        string path = Path.Combine(VehicleFolder(id), "vehicle.json"), text = File.ReadAllText(path), newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        JsonNode? audio = Vehicle(id)?["audio"];
        foreach (var (block, changes) in blocks)
        {
            if (changes.Count == 0) continue;
            JsonObject written = audio?[block]?.DeepClone() as JsonObject ?? [];
            foreach (var (key, value) in changes) written[key] = value?.DeepClone();
            string json = written.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings(newLine + "    ");
            int name = text.IndexOf($"\"{block}\"", StringComparison.Ordinal);
            if (name < 0)
            {
                int before = text.IndexOf("\"pipeEngine\"", StringComparison.Ordinal);
                if (before < 0) throw new InvalidDataException($"{path} : section pipeEngine absente.");
                text = text.Insert(before, $"\"{block}\": {json},{newLine}    ");
                continue;
            }
            int open = text.IndexOf('{', name), depth = 0, close = open;
            for (; close < text.Length; close++)
                if (text[close] == '{') depth++;
                else if (text[close] == '}' && --depth == 0) break;
            text = string.Concat(text.AsSpan(0, open), json, text.AsSpan(close + 1));
        }
        File.WriteAllText(path, text);
    }
}
