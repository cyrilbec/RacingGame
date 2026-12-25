using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AiLearning;

/// <summary>Ce que les calculs ont écrit sur le disque, dans toutes les copies de travail du dépôt. Rien n'y est modifié.</summary>
public sealed partial class Library(string root)
{
    public const string StopFile = "arret";
    private const string Observed = "ia-apprentissage", Delivered = "ia-limite", CampaignFile = "campagne.json";
    /// <summary>Un calcul sans fichier d'avancement (outil plus ancien) est dit en route s'il a écrit depuis moins longtemps ; une validation sous la pluie dure plusieurs minutes.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(15);
    private readonly Dictionary<string, (long Stamp, JsonObject Summary)> _summaries = [];
    private readonly Dictionary<string, (long Stamp, JsonObject State)> _states = [];
    private readonly object _gate = new();
    private readonly string[] _trees = Trees(root);
    private readonly Dictionary<string, string> _stages = Names(root, "stages", "stage.json"), _vehicles = Names(root, "vehicles", "vehicle.json");

    [GeneratedRegex(@"^e(\d)-a(\d)-g(\d{3})\.json$")]
    private static partial Regex Generation();

    private static string[] Trees(string root)
    {
        ProcessStartInfo git = new("git", "worktree list --porcelain") { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        List<string> found = [root];
        try
        {
            using Process process = Process.Start(git)!;
            foreach (string line in process.StandardOutput.ReadToEnd().Split('\n'))
                if (line.StartsWith("worktree ", StringComparison.Ordinal) && Path.GetFullPath(line[9..].Trim()) is var path && !path.Equals(root, StringComparison.OrdinalIgnoreCase)) found.Add(path);
        }
        catch (System.ComponentModel.Win32Exception) { }
        return [.. found];
    }

    private static Dictionary<string, string> Names(string root, string folder, string file)
    {
        Dictionary<string, string> names = new(StringComparer.Ordinal);
        foreach (string directory in Directory.GetDirectories(Path.Combine(root, "content", folder)).Order(StringComparer.Ordinal))
        {
            string path = Path.Combine(directory, file), id = Path.GetFileName(directory);
            if (System.IO.File.Exists(path)) names[id] = JsonNode.Parse(System.IO.File.ReadAllBytes(path))?["displayName"]?.GetValue<string>() ?? id;
        }
        return names;
    }

    /// <summary>Lecture qui n'empêche pas l'écriture en cours.</summary>
    private static byte[] Read(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>Un fichier réécrit sur place peut être lu à moitié : nul alors, la lecture suivante le trouvera entier.</summary>
    private static JsonObject? ReadJson(string path)
    {
        if (!System.IO.File.Exists(path)) return null;
        try { return JsonNode.Parse(Read(path)) as JsonObject; }
        catch (Exception ex) when (ex is JsonException or IOException) { return null; }
    }

    private static string[] Lines(string path) =>
        System.IO.File.Exists(path) ? System.Text.Encoding.UTF8.GetString(Read(path)).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray() : [];

    /// <summary>Le programme qui a écrit cet avancement tourne-t-il encore : même numéro et même heure de départ, un numéro étant réattribué.</summary>
    private static int? Alive(JsonObject campaign)
    {
        try
        {
            using Process process = Process.GetProcessById(campaign["pid"]!.GetValue<int>());
            double started = new DateTimeOffset(process.StartTime).ToUnixTimeMilliseconds() / 1000d;
            return Math.Abs(started - campaign["processStarted"]!.GetValue<double>()) < 3 ? process.Id : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
    }

    public static IEnumerable<(string Work, int Pid)> Running(string tree)
    {
        foreach (string kind in new[] { Delivered, Observed })
        {
            string work = Path.Combine(tree, "artifacts", kind);
            if (ReadJson(Path.Combine(work, CampaignFile)) is { } campaign && Alive(campaign) is { } pid) yield return (work, pid);
        }
    }

    private IEnumerable<(string Id, string Tree, string Kind, string Stage, string Vehicle, string Folder)> Folders()
    {
        foreach (string tree in _trees)
            foreach (string kind in new[] { Observed, Delivered })
            {
                string work = Path.Combine(tree, "artifacts", kind);
                if (!Directory.Exists(work)) continue;
                foreach (string folder in Directory.GetDirectories(work, "*-*").Order(StringComparer.Ordinal))
                {
                    string name = Path.GetFileName(folder);
                    int cut = name.IndexOf('-');
                    (string stage, string vehicle) = (name[..cut], name[(cut + 1)..]);
                    if (_stages.ContainsKey(stage) && _vehicles.ContainsKey(vehicle) && (System.IO.File.Exists(Path.Combine(folder, "journal.txt")) || System.IO.File.Exists(Path.Combine(folder, "state.json"))))
                        yield return ($"{Path.GetFileName(tree)}~{kind}~{name}", Path.GetFileName(tree), kind, stage, vehicle, folder);
                }
            }
    }

    private string? Folder(string id) => Folders().FirstOrDefault(f => f.Id == id).Folder;

    private static string[] Generations(string folder) => [.. Directory.GetFiles(folder, "e*.json").Select(f => Path.GetFileName(f)!).Where(f => Generation().IsMatch(f)).Order(StringComparer.Ordinal)];

    /// <summary>Tout ce que montre le tableau : circuits, voitures, avancement de chaque calcul et apprentissages lisibles.</summary>
    public JsonObject Board(string? preparing)
    {
        JsonArray campaigns = [], sessions = [];
        foreach (string tree in _trees)
            foreach (string kind in new[] { Delivered, Observed })
                if (ReadJson(Path.Combine(tree, "artifacts", kind, CampaignFile)) is { } campaign)
                {
                    campaign["tree"] = Path.GetFileName(tree);
                    campaign["observed"] = kind == Observed;
                    bool alive = Alive(campaign) is not null;
                    campaign["alive"] = alive;
                    // Un calcul arrêté, même brutalement, ne laisse personne en cours.
                    foreach (JsonObject couple in alive ? [] : ((JsonArray)campaign["couples"]!).OfType<JsonObject>())
                        foreach (string work in new[] { "lines", "limit" })
                            couple[work] = couple[work]?.GetValue<string>() switch { "running" => "paused", "waiting" => "stale", var other => other };
                    campaigns.Add(campaign);
                }
        foreach (var f in Folders())
        {
            string journal = Path.Combine(f.Folder, "journal.txt");
            bool traced = System.IO.File.Exists(journal);
            string[] generations = Generations(f.Folder);
            DateTime updated = System.IO.File.GetLastWriteTimeUtc(traced ? journal : Path.Combine(f.Folder, "state.json"));
            JsonObject? campaign = campaigns.OfType<JsonObject>().FirstOrDefault(c => c["tree"]!.GetValue<string>() == f.Tree && c["observed"]!.GetValue<bool>() == (f.Kind == Observed));
            JsonNode? couple = (campaign?["couples"] as JsonArray)?.FirstOrDefault(c => c!["stage"]!.GetValue<string>() == f.Stage && c["vehicle"]!.GetValue<string>() == f.Vehicle);
            // L'avancement fait foi s'il existe ; sinon, un calcul d'un outil plus ancien se devine à ses écritures.
            bool live = campaign is not null ? campaign["alive"]!.GetValue<bool>() && couple?["limit"]?.GetValue<string>() == "running"
                : DateTime.UtcNow - updated < Quiet && !(Lines(journal).LastOrDefault()?.StartsWith("fin : ", StringComparison.Ordinal) ?? false);
            JsonObject? now = live ? ReadJson(Path.Combine(f.Folder, "direct.json")) : null;
            now?.Remove("cars");
            sessions.Add(new JsonObject
            {
                ["id"] = f.Id, ["tree"] = f.Tree, ["observed"] = f.Kind == Observed, ["stage"] = f.Stage, ["vehicle"] = f.Vehicle, ["recorded"] = generations.Length > 0, ["live"] = live,
                ["updated"] = new DateTimeOffset(updated).ToUnixTimeSeconds(), ["now"] = now,
            });
        }
        return new JsonObject
        {
            ["root"] = Path.GetFileName(root), ["processors"] = Environment.ProcessorCount, ["preparing"] = preparing, ["time"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d,
            ["stages"] = Listed(_stages), ["vehicles"] = Listed(_vehicles), ["campaigns"] = campaigns, ["sessions"] = sessions,
        };
    }

    private static JsonArray Listed(Dictionary<string, string> names) => [.. names.Select(n => (JsonNode)new JsonObject { ["id"] = n.Key, ["name"] = n.Value })];

    public byte[]? Live(string id) => Folder(id) is { } folder && ReadJson(Path.Combine(folder, "direct.json")) is { } live ? JsonSerializer.SerializeToUtf8Bytes(live) : null;

    /// <summary>Journal d'un couple et résumé de ses générations, sans les trajectoires.</summary>
    public JsonObject? Session(string id)
    {
        if (Folder(id) is not { } folder) return null;
        bool traced = System.IO.File.Exists(Path.Combine(folder, "journal.txt"));
        JsonObject? state = traced ? null : State(folder);
        JsonArray journal = traced ? [.. Lines(Path.Combine(folder, "journal.txt")).Select(l => (JsonNode)l!)] : state?["journal"]?.DeepClone() as JsonArray ?? [];
        return new JsonObject
        {
            ["id"] = id, ["journal"] = journal, ["generations"] = new JsonArray([.. Generations(folder).Select(g => (JsonNode?)Summary(Path.Combine(folder, g))).Where(g => g is not null)]),
            ["before"] = state?["before"]?.DeepClone(), ["after"] = state?["after"]?.DeepClone(), ["busy"] = !traced && state is null,
        };
    }

    /// <summary>Ce que la courbe demande d'une génération. Une génération écrite ne change plus : son résumé reste en mémoire.</summary>
    private JsonObject? Summary(string path)
    {
        long stamp = System.IO.File.GetLastWriteTimeUtc(path).Ticks;
        lock (_gate) if (_summaries.TryGetValue(path, out var kept) && kept.Stamp == stamp) return (JsonObject)kept.Summary.DeepClone();
        if (ReadJson(path) is not { } data) return null;
        JsonObject summary = new() { ["file"] = Path.GetFileName(path), ["zones"] = ((JsonArray)data["winners"]!).Count };
        foreach (string key in new[] { "step", "attempt", "generation", "generations", "laps", "lineSpreadMeters", "speedSpread", "brakeSpread", "bestScore" }) summary[key] = data[key]?.DeepClone();
        JsonNode[] trials = [.. ((JsonArray)data["trials"]!).Select(t => t!)];
        summary["scores"] = new JsonArray([.. trials.Select(t => t["score"]?.DeepClone())]);
        summary["losses"] = new JsonArray([.. trials.Where(t => t["lost"] is not null).Select(t => (JsonNode)new JsonArray(t["lossZone"]!.DeepClone(), t["lost"]!.DeepClone()))]);
        lock (_gate) _summaries[path] = (stamp, summary);
        return (JsonObject)summary.DeepClone();
    }

    /// <summary>
    /// Journal et réglages gardés par l'état d'un couple calculé avant les relevés ; nul si un calcul peut être en train de l'écrire. Sous Windows, ouvrir ce fichier au moment
    /// où le générateur le remplace ferait échouer un outil plus ancien : on ne le lit qu'une fois, et seulement au repos.
    /// </summary>
    private JsonObject? State(string folder)
    {
        string path = Path.Combine(folder, "state.json");
        if (!System.IO.File.Exists(path)) return null;
        DateTime written = System.IO.File.GetLastWriteTimeUtc(path);
        lock (_gate) if (_states.TryGetValue(path, out var kept) && kept.Stamp == written.Ticks) return kept.State;
        if (DateTime.UtcNow - written < Quiet || ReadJson(path) is not { } data) return null;
        JsonObject state = new() { ["journal"] = data["journal"]?.DeepClone(), ["before"] = data["preFine"]?.DeepClone(), ["after"] = data["tuning"]?.DeepClone() };
        lock (_gate) _states[path] = (written.Ticks, state);
        return state;
    }

    /// <summary>Tracé ou génération d'un couple. Le tracé ne dépend que du circuit et du couloir : à défaut, celui du même couple dans une autre copie.</summary>
    public byte[]? File(string id, string name)
    {
        if (name != "course.json" && !Generation().IsMatch(name) || Folder(id) is not { } folder) return null;
        List<string> places = [Path.Combine(folder, name)];
        if (name == "course.json") places.AddRange(_trees.SelectMany(t => new[] { Path.Combine(t, "artifacts", Observed, "_traces", Path.GetFileName(folder), name) }));
        return places.FirstOrDefault(System.IO.File.Exists) is { } found ? Read(found) : null;
    }
}
