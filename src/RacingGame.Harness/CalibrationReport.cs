using RacingGame.Physics;
using System.Globalization;
using System.Text;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>
/// Rapport de calibrage : chaque bande de <c>targets/&lt;véhicule&gt;.json</c> face à la mesure du banc, partagé par
/// <c>--calibration-report</c> et par le contrôle transitoire « calibrage : bandes bloquantes ».
/// </summary>
public static class CalibrationReport
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Une bande et sa mesure ; <see cref="Gap"/> vaut 0 dans la bande, sinon la distance signée à la borne la plus proche.</summary>
    public readonly record struct Row(string Vehicle, CalibrationTargets.Band Band, string Id, float Value, float Gap)
    {
        public bool Inside => Gap == 0f;

        /// <summary>Hors bande et sans effet sur le verdict : estimation sans source, ou bande informative.</summary>
        public bool Informative => !Inside && (!Band.Blocking || CalibrationTargets.Informative.Contains((Vehicle, Band.Id)));

        public string State => Inside ? "OK" : Informative ? "HORS-INFO" : "HORS";
    }

    public readonly record struct Result(IReadOnlyList<Row> Rows, IReadOnlyList<string> NotMeasured)
    {
        public int Outside => Rows.Count(row => !row.Inside);
        public int OutsideBlocking => Rows.Count(row => !row.Inside && !row.Informative);
    }

    /// <summary>Mesure toutes les bandes d'un véhicule ; la sortie console des bancs est avalée.</summary>
    public static Result Measure(string vehicle, string packagesDirectory)
    {
        string manifest = HarnessLoader.VehicleManifest(packagesDirectory, vehicle);
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(manifest);
        IReadOnlyList<CalibrationTargets.Band> bands = CalibrationTargets.For(vehicle);
        List<(string Id, float Value)> values = [];
        TextWriter console = Console.Out;
        Console.SetOut(TextWriter.Null);
        try
        {
            HandlingBenchGroups.Sink = values;
            foreach (string group in new[] { "dry", "wet", "qss" }.Intersect(CalibrationTargets.GroupsOf(vehicle)))
                HandlingBenchGroups.RunGroup(group, vehicle, configuration, id => HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(packagesDirectory, id)));
            if (bands.Any(band => band.Group is "limit" or "ffb"))
                foreach ((string id, string axle, float value) in LimitBenchMeasures.Rows(LimitBenchMeasures.Measure(configuration)))
                    values.Add((axle.Length == 0 ? id : $"{id} {axle}", value));
            if (bands.Any(band => band.Group == "straight" && band.Id is "E1" or "E2" or "E4"))
            {
                CalibrationScenarios.Bench bench = CalibrationScenarios.Measure(configuration.ToVehicleSpecs());
                values.Add(("E1", bench.To100));
                values.Add(("E2", bench.To200));
                values.Add(("E4", bench.VmaxKph));
            }
        }
        finally
        {
            HandlingBenchGroups.Sink = null;
            Console.SetOut(console);
        }
        List<Row> rows = [];
        List<string> notMeasured = [];
        foreach (CalibrationTargets.Band band in bands)
        {
            bool found = false;
            foreach ((string id, float value) in values)
            {
                if (id != band.Id && !id.StartsWith(band.Id + " ", StringComparison.Ordinal)) continue;
                found = true;
                float gap = value < band.Min ? value - band.Min : value > band.Max ? value - band.Max : float.IsFinite(value) ? 0f : float.NaN;
                rows.Add(new Row(vehicle, band, id, value, gap));
            }
            if (!found) notMeasured.Add($"{vehicle} {band.Id}");
        }
        return new Result(rows, notMeasured);
    }

    /// <summary>Rapport de tous les véhicules (ou de <paramref name="vehicle"/> seul).</summary>
    public static Result MeasureAll(string? vehicle, string packagesDirectory)
    {
        List<Row> rows = [];
        List<string> notMeasured = [];
        foreach (string id in vehicle is null ? CalibrationTargets.VehiclesWithTargets() : [vehicle])
        {
            Result one = Measure(id, packagesDirectory);
            rows.AddRange(one.Rows);
            notMeasured.AddRange(one.NotMeasured);
        }
        return new Result(rows, notMeasured);
    }

    public const string Header = "véhicule  id  libellé  mesure unité  [min ; max]  écart  confiance  état";

    public static string Line(Row row) => string.Create(C,
        $"{row.Vehicle}  {row.Id}  {row.Band.Label}  {row.Value:G4} {row.Band.Unit}  [{row.Band.Min:G3} ; {row.Band.Max:G3}]  {row.Gap:G3}  {row.Band.Confidence}  {row.State}");

    public static string Summary(Result result) => $"Bandes : {result.Rows.Count}, hors : {result.Outside}, hors bloquantes : {result.OutsideBlocking}";

    /// <summary>Mêmes colonnes en TSV UTF-8 sans BOM, avec une ligne d'en-tête.</summary>
    public static void WriteTsv(string path, Result result)
    {
        StringBuilder text = new("vehicule\tid\tlibelle\tmesure\tunite\tmin\tmax\tecart\tconfiance\tetat\n");
        foreach (Row row in result.Rows)
            text.Append(C, $"{row.Vehicle}\t{row.Id}\t{row.Band.Label}\t{row.Value:G4}\t{row.Band.Unit}\t{row.Band.Min:G3}\t{row.Band.Max:G3}\t{row.Gap:G3}\t{row.Band.Confidence}\t{row.State}\n");
        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }

    /// <summary>Bandes bloquantes hors cible, une phrase par bande ; vide si tout est dans les bandes.</summary>
    public static IReadOnlyList<string> BlockingFailures(Result result) => result.Rows.Where(row => !row.Inside && !row.Informative)
        .Select(row => string.Create(C, $"{row.Vehicle} {row.Id} {row.Value:G4} hors [{row.Band.Min:G3} ; {row.Band.Max:G3}]")).ToList();
}
