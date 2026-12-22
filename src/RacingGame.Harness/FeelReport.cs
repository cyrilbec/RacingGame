using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>
/// Rapport de ressenti (<c>--feel-report</c>) : mesures headless à 1 000 Hz, déterministes, comparées à des bandes cibles.
/// Les bandes de L9, L10 et F1 viennent de <c>targets/&lt;véhicule&gt;.json</c> ; les autres de <c>feel/feel-bands.json</c> (toutes <c>estimate</c>).
/// Le rapport ne juge rien d'autre que la bande : aucune assertion, aucune exception sur une valeur hors bande.
/// </summary>
public static class FeelReport
{
    /// <summary>Fréquence du solveur du rapport : celle du jeu.</summary>
    public const int Hz = 1000;

    public const string Ok = "OK", Out = "HORS BANDE", Missing = "NON MESURÉ", NoBand = "SANS BANDE";

    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Une mesure du rapport : identifiant stable (clé de bande et de comparaison), libellé, unité, groupe de <c>targets/</c> si la bande y est.</summary>
    public readonly record struct Item(string Id, string Label, string Unit, string TargetsGroup = "");

    public readonly record struct Band(float Min, float Max, string Confidence, string Source, string Note)
    {
        public bool Contains(float value) => value >= Min && value <= Max;
    }

    public readonly record struct Row(string Id, string Label, string Unit, float Value, Band? Band, string Verdict, string Note)
    {
        /// <summary>Statut de la bande (<c>sourced</c>, <c>derived</c>, <c>validated</c>, <c>estimate</c>), « - » sans bande.</summary>
        public string Status => Band?.Confidence ?? "-";
    }

    public sealed record VehicleResult(string Vehicle, IReadOnlyList<Row> Rows);

    public sealed record Result(IReadOnlyList<VehicleResult> Vehicles)
    {
        public IEnumerable<Row> AllRows => Vehicles.SelectMany(vehicle => vehicle.Rows);

        /// <summary>Lignes hors bande ou non mesurées : le critère de <c>--strict</c>.</summary>
        public int Failing => AllRows.Count(row => row.Verdict is Out or Missing);
    }

    /// <summary>L'ordre du rapport. Une mesure de plus s'ajoute ici, dans <c>FeelMeasurements*.cs</c> et dans <c>feel/feel-bands.json</c>.</summary>
    public static IReadOnlyList<Item> Catalog =>
    [
        new("R98", "couple de colonne à 98 % du pic d'effort latéral avant / maximum", "%"),
        new("L9", "couple à a_y max / couple max", "-", "limit"),
        new("F1", "couple de colonne à 1 g", "N·m", "ffb"),
        new("L10", "angle de volant à 2·α_pic (0,95 a_y max)", "°", "limit"),
        new("LEAD", "avance du pic de couple sur le pic d'effort latéral", "° de volant"),
        new("SLOPE", "pente du couple au centre", "N·m/°"),
        new("STEP_TQ", "échelon de volant : temps à 90 % du couple", "ms"),
        new("STEP_YAW", "échelon de volant : temps à 90 % du lacet", "ms"),
        new("STEP_OVT", "échelon de volant : dépassement du couple", "%"),
        new("STEP_OVY", "échelon de volant : dépassement du lacet", "%"),
        new("BUMP_NM", "bosse 10 mm x 25 cm à 20 m/s : pic de couple", "N·m"),
        new("BUMP_DFZ", "bosse : variation de charge avant", "N"),
        new("BUMP_DAMP", "bosse : temps d'amortissement de la caisse", "s"),
        new("KERB_NM", "vibreur 7 cm à 20 m/s : pic de couple", "N·m"),
        new("KERB_DFZ", "vibreur : variation de charge avant", "N"),
        new("KERB_DAMP", "vibreur : temps d'amortissement de la caisse", "s"),
        new("GRIP_COLD", "adhérence à 20 °C / milieu de la fenêtre", "-"),
        new("GRIP_HOT", "adhérence à milieu + 30 °C / milieu de la fenêtre", "-"),
        new("PRES_PLUS", "adhérence latérale à +0,2 bar", "%"),
        new("PRES_MINUS", "adhérence latérale à -0,2 bar", "%"),
        new("WARM_T", "temps pour entrer dans la fenêtre (pneu froid, virage tenu)", "s"),
        new("SLALOM_REAR", "slalom : dérive arrière maximale", "°"),
        new("SLALOM_CAUGHT", "slalom : voiture rattrapée (1) ou non (0)", "-"),
    ];

    // ---- Mesure --------------------------------------------------------------------------------------------------------------

    /// <summary>Mesure toutes les lignes d'une voiture ; la sortie console des bancs est avalée.</summary>
    public static VehicleResult Measure(string vehicle, string packagesDirectory)
    {
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(packagesDirectory, vehicle));
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        Dictionary<string, FeelMeasure> values = new(StringComparer.Ordinal);
        TextWriter console = Console.Out;
        Console.SetOut(TextWriter.Null);
        try
        {
            foreach ((string id, FeelMeasure measure) in new FfbPhysicsScenarios(specs, null, Hz).MeasureFeel()) values[id] = measure;
            try
            {
                foreach ((string id, string axle, float value) in LimitBenchMeasures.Rows(LimitBenchMeasures.Measure(configuration)))
                    if (axle.Length == 0 && id is "L9" or "L10" or "F1") values[id] = new FeelMeasure(value);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or InvalidDataException)
            {
                foreach (string id in new[] { "L9", "L10", "F1" }) values[id] = new FeelMeasure(float.NaN, "non mesuré : " + ex.Message);
            }
        }
        finally { Console.SetOut(console); }
        return Build(vehicle, values);
    }

    /// <summary>Assemble les lignes d'une voiture à partir des valeurs mesurées (clé = identifiant du catalogue) ; une valeur absente est « non mesurée ».</summary>
    public static VehicleResult Build(string vehicle, IReadOnlyDictionary<string, FeelMeasure> values)
    {
        IReadOnlyDictionary<string, Band> bands = BandsFor(vehicle);
        List<Row> rows = [];
        foreach (Item item in Catalog)
        {
            FeelMeasure measure = values.TryGetValue(item.Id, out FeelMeasure found) ? found : new FeelMeasure(float.NaN, "non mesuré");
            Band? band = bands.TryGetValue(item.Id, out Band known) ? known : null;
            rows.Add(new Row(item.Id, item.Label, item.Unit, measure.Value, band, Verdict(measure.Value, band), measure.Note));
        }
        return new VehicleResult(vehicle, rows);
    }

    public static string Verdict(float value, Band? band) =>
        !float.IsFinite(value) ? Missing : band is not { } known ? NoBand : known.Contains(value) ? Ok : Out;

    // ---- Bandes --------------------------------------------------------------------------------------------------------------

    /// <summary>Bande de chaque mesure de la voiture : <c>targets/&lt;véhicule&gt;.json</c> pour L9, L10 et F1, <c>feel/feel-bands.json</c> pour le reste.</summary>
    public static IReadOnlyDictionary<string, Band> BandsFor(string vehicle)
    {
        Dictionary<string, Band> bands = new(StringComparer.Ordinal);
        JsonNode root = JsonNode.Parse(File.ReadAllText(FeelPath("feel-bands.json")))!;
        foreach (JsonNode? entry in root["bands"]!.AsArray())
        {
            string id = (string)entry!["id"]!;
            float min = (float)entry["min"]!, max = (float)entry["max"]!;
            string confidence = (string)entry["confidence"]!, source = (string)entry["source"]!;
            if (entry["perVehicle"]?[vehicle] is { } over)
            {
                min = (float?)over["min"] ?? min;
                max = (float?)over["max"] ?? max;
                confidence = (string?)over["confidence"] ?? confidence;
                source = (string?)over["source"] ?? source;
            }
            bands[id] = new Band(min, max, confidence, source, (string?)entry["note"] ?? "");
        }
        foreach (Item item in Catalog.Where(item => item.TargetsGroup.Length > 0))
        {
            CalibrationTargets.Band target = CalibrationTargets.For(vehicle).FirstOrDefault(b => b.Id == item.Id && b.Group == item.TargetsGroup);
            if (target.Id is not null) bands[item.Id] = new Band(target.Min, target.Max, target.Confidence, target.Source, target.Note);
        }
        return bands;
    }

    /// <summary>Chemin d'un fichier de <c>feel/</c>, résolu comme <c>targets/</c>.</summary>
    public static string FeelPath(string file, [CallerFilePath] string source = "")
    {
        string relative = Path.Combine("feel", file);
        string fromRoot = Path.Combine(Directory.GetCurrentDirectory(), "src", "RacingGame.Harness", relative);
        if (File.Exists(fromRoot)) return fromRoot;
        string beside = Path.Combine(Path.GetDirectoryName(source) ?? "", relative);
        if (File.Exists(beside)) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "RacingGame.Harness", relative);
            if (File.Exists(candidate)) return candidate;
        }
        return beside;
    }

    // ---- JSON ----------------------------------------------------------------------------------------------------------------

    /// <summary>Le rapport en JSON indenté, sans horodatage (deux relevés identiques donnent deux fichiers identiques).</summary>
    public static string ToJson(Result result)
    {
        JsonArray vehicles = [];
        foreach (VehicleResult vehicle in result.Vehicles)
        {
            JsonArray rows = [];
            foreach (Row row in vehicle.Rows)
                rows.Add(new JsonObject
                {
                    ["id"] = row.Id, ["label"] = row.Label, ["unit"] = row.Unit, ["value"] = Number(row.Value),
                    ["min"] = row.Band is { } band ? Number(band.Min) : null, ["max"] = row.Band is { } band2 ? Number(band2.Max) : null,
                    ["status"] = row.Status, ["verdict"] = row.Verdict, ["source"] = row.Band?.Source, ["note"] = row.Note
                });
            vehicles.Add(new JsonObject { ["vehicle"] = vehicle.Vehicle, ["rows"] = rows });
        }
        JsonObject root = new() { ["schema"] = 1, ["hz"] = Hz, ["vehicles"] = vehicles };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    private static JsonNode? Number(float value) => float.IsFinite(value) ? JsonValue.Create(double.Parse(value.ToString("G7", C), C)) : null;

    /// <summary>Relit un rapport écrit par <see cref="ToJson"/> (valeurs, bandes et verdicts ; les sources ne sont pas reprises).</summary>
    public static Result FromJson(string json)
    {
        JsonNode root = JsonNode.Parse(json) ?? throw new InvalidDataException("rapport de ressenti vide");
        if ((int?)root["schema"] != 1) throw new InvalidDataException("rapport de ressenti : schéma inconnu");
        List<VehicleResult> vehicles = [];
        foreach (JsonNode? vehicle in root["vehicles"]!.AsArray())
        {
            List<Row> rows = [];
            foreach (JsonNode? row in vehicle!["rows"]!.AsArray())
            {
                Band? band = row!["min"] is { } min && row["max"] is { } max
                    ? new Band((float)min, (float)max, (string?)row["status"] ?? "-", (string?)row["source"] ?? "", "") : null;
                rows.Add(new Row((string)row["id"]!, (string?)row["label"] ?? "", (string?)row["unit"] ?? "", row["value"] is { } value ? (float)value : float.NaN,
                    band, (string?)row["verdict"] ?? Missing, (string?)row["note"] ?? ""));
            }
            vehicles.Add(new VehicleResult((string)vehicle["vehicle"]!, rows));
        }
        return new Result(vehicles);
    }

    // ---- Tableaux ------------------------------------------------------------------------------------------------------------

    public static string Format(float value) => float.IsFinite(value) ? value.ToString("G4", C) : "-";

    private static string BandText(Row row) => row.Band is { } band ? string.Create(C, $"[{band.Min:G3} ; {band.Max:G3}]") : "-";

    /// <summary>Tableau Markdown d'un relevé : une section par voiture, une ligne par mesure.</summary>
    public static string Markdown(Result result)
    {
        StringBuilder text = new();
        foreach (VehicleResult vehicle in result.Vehicles)
        {
            text.Append("### ").Append(vehicle.Vehicle).Append("\n\n");
            text.Append("| Id | Mesure | Valeur | Unité | Bande | Statut | Résultat | Note |\n|---|---|---:|---|---|---|---|---|\n");
            foreach (Row row in vehicle.Rows)
                text.Append("| ").Append(row.Id).Append(" | ").Append(row.Label).Append(" | ").Append(Format(row.Value)).Append(" | ").Append(row.Unit)
                    .Append(" | ").Append(BandText(row)).Append(" | ").Append(row.Status).Append(" | ").Append(row.Verdict).Append(" | ").Append(row.Note).Append(" |\n");
            text.Append('\n').Append(Summary(vehicle)).Append("\n\n");
        }
        return text.ToString();
    }

    /// <summary>Comparaison de deux relevés (colonnes avant, après, écart) ; une ligne absente d'un côté s'affiche « - ».</summary>
    public static string MarkdownCompare(Result before, Result after)
    {
        StringBuilder text = new();
        foreach (VehicleResult vehicle in after.Vehicles)
        {
            VehicleResult? old = before.Vehicles.FirstOrDefault(v => v.Vehicle == vehicle.Vehicle);
            text.Append("### ").Append(vehicle.Vehicle).Append("\n\n");
            text.Append("| Id | Mesure | Unité | Avant | Après | Écart | Bande | Statut | Résultat avant → après |\n|---|---|---|---:|---:|---:|---|---|---|\n");
            foreach (Row row in vehicle.Rows)
            {
                Row? previous = Find(old, row.Id);
                float oldValue = previous?.Value ?? float.NaN;
                string gap = float.IsFinite(oldValue) && float.IsFinite(row.Value) ? (row.Value - oldValue).ToString("+0.####;-0.####;0", C) : "-";
                text.Append("| ").Append(row.Id).Append(" | ").Append(row.Label).Append(" | ").Append(row.Unit).Append(" | ").Append(Format(oldValue))
                    .Append(" | ").Append(Format(row.Value)).Append(" | ").Append(gap).Append(" | ").Append(BandText(row)).Append(" | ").Append(row.Status)
                    .Append(" | ").Append(previous?.Verdict ?? "-").Append(" → ").Append(row.Verdict).Append(" |\n");
            }
            text.Append('\n').Append(Summary(vehicle)).Append("\n\n");
        }
        return text.ToString();
    }

    private static Row? Find(VehicleResult? vehicle, string id)
    {
        if (vehicle is null) return null;
        foreach (Row row in vehicle.Rows) if (row.Id == id) return row;
        return null;
    }

    public static string Summary(VehicleResult vehicle) =>
        $"{vehicle.Vehicle} : {vehicle.Rows.Count(r => r.Verdict == Ok)} OK, {vehicle.Rows.Count(r => r.Verdict == Out)} hors bande, " +
        $"{vehicle.Rows.Count(r => r.Verdict == Missing)} non mesurées, {vehicle.Rows.Count(r => r.Verdict == NoBand)} sans bande sur {vehicle.Rows.Count}.";
}

/// <summary>Une valeur mesurée et, si elle n'est pas telle quelle, ce qu'il faut en savoir (borne atteinte, échec de la mesure).</summary>
public readonly record struct FeelMeasure(float Value, string Note = "");
