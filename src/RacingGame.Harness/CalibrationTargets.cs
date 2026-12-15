using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace RacingGame.Harness;

/// <summary>Bandes de référence. Source « est. » = estimation non sourcée.</summary>
public static class CalibrationTargets
{
    public readonly record struct Band(string Id, string Label, float Min, float Max, string Unit, string Source, string Group, string Confidence, string Note = "")
    {
        public bool Contains(float v) => v >= Min && v <= Max;

        /// <summary>Seule l'estimation sans source n'est pas bloquante.</summary>
        public bool Blocking => Confidence != "estimate";
    }

    /// <summary>Une bande listée ici est affichée mais n'est plus exigée par le scénario. Cup W10 et W11 : la Cup n'a pas d'ABS, le freinage au seuil bloque et la mesure de référence n'existe pas (NaN attendu).</summary>
    public static readonly HashSet<(string Vehicle, string Id)> Informative = new()
    {
        ("porsche_992_gt3_cup", "W10"),
        ("porsche_992_gt3_cup", "W11"),
    };

    public static string ClassOf(string vehicleFolder) => vehicleFolder switch
    {
        "2024_porsche_992_gt3_r" or "mercedes_amg_gt3" => "gt3",
        "porsche_992_gt3_cup" => "cup",
        "indycar_2026_road" => "indycar",
        _ => throw new ArgumentException($"Dossier véhicule inconnu : {vehicleFolder}", nameof(vehicleFolder)),
    };

    private static readonly Dictionary<string, IReadOnlyList<Band>> Cache = new();
    private static readonly object CacheLock = new();

    /// <summary>Bandes du fichier <c>targets/&lt;véhicule&gt;.json</c>, lu une fois.</summary>
    public static IReadOnlyList<Band> For(string vehicleFolder)
    {
        _ = ClassOf(vehicleFolder);
        lock (CacheLock)
        {
            if (Cache.TryGetValue(vehicleFolder, out IReadOnlyList<Band>? cached)) return cached;
            IReadOnlyList<Band> loaded = Load(TargetsPath(vehicleFolder + ".json"));
            Cache[vehicleFolder] = loaded;
            return loaded;
        }
    }

    public static IReadOnlyList<Band> Load(string path)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        List<Band> list = [];
        foreach (JsonNode? t in root["targets"]!.AsArray())
            list.Add(new Band((string)t!["id"]!, (string)t["label"]!, (float)t["min"]!, (float)t["max"]!, (string)t["unit"]!,
                (string)t["source"]!, (string)t["group"]!, (string)t["confidence"]!, (string?)t["note"] ?? ""));
        return list;
    }

    /// <summary>Groupes présents dans le fichier du véhicule, dans l'ordre d'apparition.</summary>
    public static IReadOnlyList<string> GroupsOf(string vehicleFolder) => For(vehicleFolder).Select(b => b.Group).Distinct().ToList();

    /// <summary>Chemin d'un fichier de <c>targets/</c>, résolu comme <c>fingerprints/</c>.</summary>
    public static string TargetsPath(string file, [CallerFilePath] string source = "")
    {
        string relative = Path.Combine("targets", file);
        // Dossier courant : racine du dépôt (outils lancés depuis le dépôt).
        string fromRoot = Path.Combine(Directory.GetCurrentDirectory(), "src", "RacingGame.Physics.Headless", relative);
        if (File.Exists(fromRoot)) return fromRoot;
        string beside = Path.Combine(Path.GetDirectoryName(source) ?? "", relative);
        if (File.Exists(beside) || Directory.Exists(Path.GetDirectoryName(beside))) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "RacingGame.Physics.Headless", relative);
            if (Directory.Exists(Path.GetDirectoryName(candidate))) return candidate;
        }
        return beside;
    }

    /// <summary>Véhicules qui ont un fichier de cibles, dans l'ordre alphabétique.</summary>
    public static IReadOnlyList<string> VehiclesWithTargets()
    {
        string directory = Path.GetDirectoryName(TargetsPath("targets.schema.json"))!;
        return Directory.GetFiles(directory, "*.json").Select(Path.GetFileNameWithoutExtension)
            .Where(name => name is not null && name != "targets.schema").Select(name => name!).Order(StringComparer.Ordinal).ToList();
    }
}
