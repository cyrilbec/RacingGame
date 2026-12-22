using System.Text.Json.Nodes;
using RacingGame.Harness;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles du rapport de ressenti (<c>--feel-report</c>) qui ne lancent aucune simulation : bandes, verdicts, JSON et comparaison.</summary>
public sealed class FeelReportTests
{
    private static readonly string[] Shipped = ["2024_porsche_992_gt3_r", "mercedes_amg_gt3", "porsche_992_gt3_cup", "indycar_2026_road"];
    private static readonly string[] Confidences = ["sourced", "derived", "validated", "estimate"];

    [Fact(DisplayName = "ressenti : chaque mesure du catalogue a une bande ordonnée, un statut connu et une justification")]
    public void Bands_cover_the_catalog()
    {
        string[] ids = FeelReport.Catalog.Select(item => item.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
        foreach (string vehicle in Shipped)
        {
            IReadOnlyDictionary<string, FeelReport.Band> bands = FeelReport.BandsFor(vehicle);
            foreach (string id in ids)
            {
                Assert.True(bands.TryGetValue(id, out FeelReport.Band band), $"{vehicle} {id} : aucune bande");
                Assert.True(band.Min <= band.Max, $"{vehicle} {id} : min > max");
                Assert.Contains(band.Confidence, Confidences);
                Assert.True(band.Source.Trim().Length > 0, $"{vehicle} {id} : bande sans justification");
            }
        }
    }

    [Fact(DisplayName = "ressenti : les bandes du fichier de données sont toutes des mesures du catalogue, estimées, et L9, L10, F1 viennent de targets/")]
    public void Band_file_matches_the_catalog()
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(FeelReport.FeelPath("feel-bands.json")))!;
        string[] ids = FeelReport.Catalog.Select(item => item.Id).ToArray();
        foreach (JsonNode? entry in root["bands"]!.AsArray())
        {
            string id = (string)entry!["id"]!;
            Assert.Contains(id, ids);
            Assert.DoesNotContain(FeelReport.Catalog, item => item.Id == id && item.TargetsGroup.Length > 0);
            Assert.Equal("estimate", (string)entry["confidence"]!);
        }
        foreach (FeelReport.Item item in FeelReport.Catalog.Where(item => item.TargetsGroup.Length > 0))
            foreach (string vehicle in Shipped)
                Assert.Equal(CalibrationTargets.For(vehicle).First(b => b.Id == item.Id && b.Group == item.TargetsGroup).Min, FeelReport.BandsFor(vehicle)[item.Id].Min);
    }

    [Fact(DisplayName = "ressenti : verdicts OK, HORS BANDE, NON MESURÉ et SANS BANDE")]
    public void Verdicts()
    {
        FeelReport.Band band = new(1f, 2f, "estimate", "est.", "");
        Assert.Equal(FeelReport.Ok, FeelReport.Verdict(1.5f, band));
        Assert.Equal(FeelReport.Ok, FeelReport.Verdict(2f, band));
        Assert.Equal(FeelReport.Out, FeelReport.Verdict(2.01f, band));
        Assert.Equal(FeelReport.Missing, FeelReport.Verdict(float.NaN, band));
        Assert.Equal(FeelReport.NoBand, FeelReport.Verdict(1f, null));
    }

    [Fact(DisplayName = "ressenti : le JSON se relit à l'identique et la comparaison donne avant, après et écart")]
    public void Json_round_trip_and_compare()
    {
        const string vehicle = "2024_porsche_992_gt3_r";
        FeelReport.Result before = new([FeelReport.Build(vehicle, new Dictionary<string, FeelMeasure> { ["R98"] = new(80f), ["SLOPE"] = new(0.4f) })]);
        FeelReport.Result after = new([FeelReport.Build(vehicle, new Dictionary<string, FeelMeasure> { ["R98"] = new(90f), ["SLOPE"] = new(float.NaN, "non mesuré : essai") })]);
        string json = FeelReport.ToJson(before);
        Assert.Equal(json, FeelReport.ToJson(FeelReport.FromJson(json)));
        FeelReport.Row r98 = FeelReport.FromJson(json).Vehicles[0].Rows.First(row => row.Id == "R98");
        Assert.Equal(80f, r98.Value);
        Assert.Equal(FeelReport.Ok, r98.Verdict);

        string table = FeelReport.MarkdownCompare(FeelReport.FromJson(json), after);
        Assert.Contains("| R98 |", table);
        Assert.Contains("| 80 | 90 | +10 |", table);
        Assert.Contains("OK → OK", table);
        Assert.Contains("OK → NON MESURÉ", table);
        Assert.Equal(after.AllRows.Count(row => row.Verdict is FeelReport.Out or FeelReport.Missing), after.Failing);
    }
}
