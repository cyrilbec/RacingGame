using System.Globalization;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;

namespace RacingGame.Physics.Headless;

/// <summary>Scénario « calibrage réel » : un contrôle par bande de <see cref="CalibrationTargets.For"/> du groupe.</summary>
internal static class CalibrationTargetScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Mesure le groupe comme <c>--calibrate-real</c> puis exige chaque bande ; toutes les bandes hors sont listées dans un seul échec.</summary>
    /// <param name="wetPart">Groupe <c>wet</c> scindé : 0 les bandes du slick, 1 les autres ; null le groupe entier.</param>
    public static void Verify(string vehicleFolder, VehicleConfiguration configuration, string group, Func<string, VehicleConfiguration> load, int? wetPart = null)
    {
        List<(string Id, float Value)> values = [];
        HandlingBenchScenarios.Sink = values;
        try { HandlingBenchScenarios.RunGroup(group, vehicleFolder, configuration, load, wetPart); }
        finally { HandlingBenchScenarios.Sink = null; }

        List<string> failures = [];
        foreach (CalibrationTargets.Band band in CalibrationTargets.For(vehicleFolder))
        {
            if (band.Group != group || CalibrationTargets.Informative.Contains((vehicleFolder, band.Id))) continue;
            if (wetPart is { } part && WetCalibrationBenchScenarios.SlickWetBands.Contains(band.Id) != (part == 0)) continue;
            bool found = false;
            foreach ((string id, float value) in values)
            {
                if (id != band.Id && !id.StartsWith(band.Id + " ", StringComparison.Ordinal)) continue;
                found = true;
                // Seule l'estimation sans source n'est pas bloquante (HORS(est) affiché par le banc, pas d'échec).
                if (band.Blocking && !band.Contains(value))
                    failures.Add(string.Create(C, $"REF {id} : {value.ToString("G3", C)} hors [{band.Min:G3} ; {band.Max:G3}]"));
            }
            if (!found) failures.Add($"REF {band.Id} : non mesurée");
        }
        if (failures.Count > 0)
            throw new InvalidOperationException($"{failures.Count} bande(s) hors : {string.Join(" ; ", failures)}");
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
