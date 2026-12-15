using System.Globalization;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;

namespace RacingGame.Physics.Headless;

/// <summary>Contrôles des bandes de <c>targets/</c> : fichiers valides, et bandes bloquantes de toutes les voitures.</summary>
internal static class CalibrationTargetScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Même code que <c>--calibration-report --strict</c> : échoue en listant les bandes bloquantes hors cible, pour toutes les voitures qui ont des cibles.</summary>
    public static void BlockingBands(string packagesDirectory)
    {
        CalibrationReport.Result result = CalibrationReport.MeasureAll(null, packagesDirectory);
        IReadOnlyList<string> failures = CalibrationReport.BlockingFailures(result);
        if (failures.Count > 0)
            throw new InvalidOperationException($"{failures.Count} bande(s) bloquante(s) hors cible : {string.Join(" ; ", failures)}");
    }

    /// <summary>Chaque fichier de <c>targets/</c> est valide contre le schéma, chaque voiture livrée a le sien, bornes ordonnées, ids uniques, sources des cibles sourced/derived.</summary>
    public static void Invariants()
    {
        JsonNode schema = JsonNode.Parse(File.ReadAllText(CalibrationTargets.TargetsPath("targets.schema.json")))!;
        JsonNode item = schema["properties"]!["targets"]!["items"]!;
        string[] required = item["required"]!.AsArray().Select(n => (string)n!).ToArray();
        string[] confidences = item["properties"]!["confidence"]!["enum"]!.AsArray().Select(n => (string)n!).ToArray();
        string[] groups = item["properties"]!["group"]!["enum"]!.AsArray().Select(n => (string)n!).ToArray();
        string[] shipped = ["2024_porsche_992_gt3_r", "mercedes_amg_gt3", "porsche_992_gt3_cup", "indycar_2026_road"];
        List<string> failures = [];
        foreach (string vehicle in shipped)
        {
            string path = CalibrationTargets.TargetsPath(vehicle + ".json");
            if (!File.Exists(path)) { failures.Add($"{vehicle} : fichier de cibles absent"); continue; }
            JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
            if ((string?)root["vehicle"] != vehicle) failures.Add($"{vehicle} : champ vehicle différent");
            HashSet<string> ids = [];
            foreach (JsonNode? t in root["targets"]?.AsArray() ?? [])
            {
                string id = (string?)t?["id"] ?? "?";
                foreach (string field in required)
                    if (t?[field] is null) failures.Add($"{vehicle} {id} : champ {field} manquant");
                if (t?["id"] is null || t["min"] is null || t["max"] is null) continue;
                if (!ids.Add(id)) failures.Add($"{vehicle} {id} : id en double");
                string confidence = (string?)t["confidence"] ?? "";
                if (!confidences.Contains(confidence)) failures.Add($"{vehicle} {id} : confiance {confidence} inconnue");
                if (!groups.Contains((string?)t["group"] ?? "")) failures.Add($"{vehicle} {id} : groupe {(string?)t["group"]} inconnu");
                if ((float)t["min"]! > (float)t["max"]!) failures.Add($"{vehicle} {id} : min > max");
                string source = (string?)t["source"] ?? "";
                if (confidence is "sourced" or "derived" && (source.Trim().Length == 0 || source.Contains("est.", StringComparison.Ordinal)))
                    failures.Add($"{vehicle} {id} : cible {confidence} sans source valide");
            }
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" ; ", failures));
    }
}
