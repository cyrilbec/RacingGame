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

    [Fact(DisplayName = "ressenti : une borne atteinte donne NON ATTEINT, jamais OK, et compte comme échec")]
    public void Bound_reached_is_not_ok()
    {
        const string vehicle = "2024_porsche_992_gt3_r";
        FeelReport.VehicleResult built = FeelReport.Build(vehicle, new Dictionary<string, FeelMeasure>
        {
            ["WARM_T"] = new(240f, "borne", NotReached: true), ["WARM_T60"] = new(60f), ["SLOPE"] = new(0.4f)
        });
        Assert.Equal(FeelReport.NotReached, built.Rows.First(row => row.Id == "WARM_T").Verdict);
        Assert.Equal(FeelReport.Ok, built.Rows.First(row => row.Id == "SLOPE").Verdict);
        Assert.Equal(1, new FeelReport.Result([built]).AllRows.Count(row => row.Verdict == FeelReport.NotReached));
        Assert.True(new FeelReport.Result([built]).Failing >= 1);
        string json = FeelReport.ToJson(new FeelReport.Result([built]));
        Assert.Equal(FeelReport.NotReached, FeelReport.FromJson(json).Vehicles[0].Rows.First(row => row.Id == "WARM_T").Verdict);
    }

    [Fact(DisplayName = "ressenti : le couple reçu par le joueur a pour bande la bande physique × le poids de direction")]
    public void Player_band_scales_with_gain()
    {
        const string vehicle = "2024_porsche_992_gt3_r";
        IReadOnlyDictionary<string, FeelReport.Band> bands = FeelReport.BandsFor(vehicle, .4f);
        foreach (FeelReport.Item item in FeelReport.Catalog.Where(item => item.PlayerOf.Length > 0 && item.Id != "KERB_NM_P"))
        {
            Assert.Equal(bands[item.PlayerOf].Min * .4f, bands[item.Id].Min, 5);
            Assert.Equal(bands[item.PlayerOf].Max * .4f, bands[item.Id].Max, 5);
            Assert.Equal("estimate", bands[item.Id].Confidence);
        }
        Assert.Equal(12f, bands["KERB_NM_P"].Max);
    }

    [Fact(DisplayName = "ressenti : --only filtre par préfixe et un relevé ancien sans les mesures nouvelles se compare")]
    public void Only_filter_and_compare_with_an_old_report()
    {
        const string vehicle = "2024_porsche_992_gt3_r";
        string[] only = ["rear_pull", "ABS"];
        Assert.True(FeelReport.Matches(only, "REAR_PULL_50_P"));
        Assert.True(FeelReport.Matches(only, "ABS_HZ"));
        Assert.False(FeelReport.Matches(only, "R98"));
        Assert.True(FeelReport.Matches(null, "R98"));
        FeelReport.Result oldReport = new([FeelReport.Build(vehicle, new Dictionary<string, FeelMeasure> { ["R98"] = new(80f) }, null, ["R98"])]);
        FeelReport.Result current = new([FeelReport.Build(vehicle, new Dictionary<string, FeelMeasure> { ["R98"] = new(85f), ["REAR_PULL_50"] = new(12f), ["REAR_PULL_50_P"] = new(5f) }, .42f, ["R98", "REAR_PULL"])]);
        Assert.Equal(new[] { "R98", "REAR_PULL_50", "REAR_PULL_50_P", "REAR_PULL_300", "REAR_PULL_300_P", "REAR_PULL_R50", "REAR_PULL_R300" }, current.Vehicles[0].Rows.Select(row => row.Id));
        string table = FeelReport.MarkdownCompare(FeelReport.FromJson(FeelReport.ToJson(oldReport)), current);
        Assert.Contains("| R98 |", table);
        Assert.Contains("- → OK", table);
    }

    [Fact(DisplayName = "ressenti : la ligne ~ du coût du pas reste hors tableau, hors JSON et hors comparaison")]
    public void Machine_lines_stay_out_of_table_json_and_compare()
    {
        const string vehicle = "2024_porsche_992_gt3_r";
        FeelReport.VehicleResult built = FeelReport.Build(vehicle, new Dictionary<string, FeelMeasure> { ["R98"] = new(80f) }, null, ["R98"]) with { MachineLines = ["STEP_US : 50 µs"] };
        FeelReport.Result result = new([built]);
        Assert.Contains("~ STEP_US : 50 µs", FeelReport.Markdown(result));
        Assert.DoesNotContain("STEP_US", FeelReport.ToJson(result));
        Assert.DoesNotContain("STEP_US", FeelReport.MarkdownCompare(result, result));
    }

    [Fact(DisplayName = "ressenti : le spectre retrouve la bande d'une sinusoïde et rejette les autres")]
    public void Spectrum_finds_the_band_of_a_sine()
    {
        float[] signal = new float[4096];
        for (int i = 0; i < signal.Length; i++) signal[i] = 2f * MathF.Sin(MathF.Tau * 20f * i / 1000f);
        float[] bands = FeelSpectrum.BandRms(signal, 1000, [0f, 10f, 30f, 60f, 120f]);
        Assert.InRange(bands[1], 1.35f, 1.45f);
        Assert.InRange(bands[0], 0f, .05f);
        Assert.InRange(bands[2], 0f, .05f);
        (float hertz, _) = FeelSpectrum.Dominant(signal, 1000, 3f, 40f);
        Assert.InRange(hertz, 19.5f, 20.5f);
    }
}
