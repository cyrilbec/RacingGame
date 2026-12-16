using RacingGame.Physics;
using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Harness;

/// <summary>Groupes <c>wet</c> et <c>qss</c> (et le reste du <c>dry</c>) du banc réel, partagés par <c>--calibrate-real</c>, <c>--calibration-report</c> et les contrôles de bandes.</summary>
public static class WetCalibrationGroups
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const int H1 = 1, H2 = 2, H3 = 3, H4 = 4;

    /// <summary>Bandes du groupe <c>wet</c> propres au slick ; toutes les autres relèvent du pneu pluie.</summary>
    public static readonly HashSet<string> SlickWetBands = ["W1", "W3", "W5", "W11"];

    /// <summary>Groupe <c>wet</c> : tableau mouillé des deux composés, W1 à W11, W14 à W16. <paramref name="part"/> : 0 slick seul
    /// (<see cref="SlickWetBands"/>), 1 pneu pluie seul (les autres, avec le slick sec au dénominateur), null les deux.</summary>
    public static void Wet(string vehicle, VehicleConfiguration configuration, int? part = null)
    {
        InfoTimingBench timer = InfoTimingBench.Start();
        IReadOnlyList<CalibrationTargets.Band> bands = CalibrationTargets.For(vehicle);
        WetTable table = WetCalibrationBench.Measure(configuration, part is null ? null : (compound, depth) => compound == part || (compound == 0 && depth == 0));
        bool slick = part is null or 0, rain = part is null or 1;
        string[] names = ["sec", "H1", "H2", "H3", "H4"];
        for (int compound = 0; compound < 2; compound++)
            for (int d = 0; d < names.Length && (part is null || compound == part); d++)
                Console.WriteLine(string.Create(C, $"TAB {(compound == 0 ? "slick" : "pluie")} {names[d]} : lat {table.Ratio(compound, d, WetKind.Lateral, 0):F3} ({table.LateralG(compound, d):F2} g), frein 80/150/220 km/h {table.Ratio(compound, d, WetKind.Braking, 0):F3}/{table.Ratio(compound, d, WetKind.Braking, 1):F3}/{table.Ratio(compound, d, WetKind.Braking, 2):F3} ({table.DecelG(compound, d, 0):F2}/{table.DecelG(compound, d, 1):F2}/{table.DecelG(compound, d, 2):F2} g)"));
        // Ordre d'affichage du groupe entier inchangé : chaque ligne ne sort que dans la partie qui mesure son composé.
        if (slick) Pair(bands, table, "W1", 0, H1);
        if (rain) Pair(bands, table, "W2", 1, H1);
        if (slick) Pair(bands, table, "W3", 0, H2);
        if (rain) Pair(bands, table, "W4", 1, H2);
        if (slick) Pair(bands, table, "W5", 0, H3);
        if (rain)
        {
            Pair(bands, table, "W6", 1, H3);
            Pair(bands, table, "W7", 1, H4);
            HandlingBenchGroups.Line(bands, "W8", SpeedRatio(table, H2));
            HandlingBenchGroups.Line(bands, "W9", SpeedRatio(table, H3));
            HandlingBenchGroups.Line(bands, "W10", SpeedRatio(table, H4));
        }
        if (slick) HandlingBenchGroups.Line(bands, "W11", table.Ratio(0, H3, WetKind.Braking, 1) / table.Ratio(0, H3, WetKind.Braking, 0));
        if (rain)
        {
            TrackWaterState water = CalibrationBenchSetup.NewWater(WeatherTimeline.Dry);
            water.Fill(WetCalibrationBench.DepthsMeters[H3]);
            HandlingBenchGroups.Line(bands, "W14", HandlingBench.UndersteerConstantRadius(CalibrationBenchSetup.SpecsFor(configuration, 1), 40f, 1, water).GradientDegPerG);
            HandlingBenchGroups.Line(bands, "W15", table.Ratio(1, 0, WetKind.Lateral, 0));
            HandlingBenchGroups.Line(bands, "W16", table.Ratio(1, H4, WetKind.Lateral, 0) / table.Ratio(1, H2, WetKind.Lateral, 0));
        }
        Console.WriteLine(string.Create(C, $"~ DUREE wet {timer.Seconds:F1}"));
    }

    /// <summary>
    /// Perte de freinage mouillé entre 80 et 220 km/h pour un même pneu pluie : le ratio mouillé/sec de chaque vitesse est pris sur le sec du
    /// <b>même composé</b> (W8 à W10, Persson 2005, Moore 1975, Horne 1963 décrivent l'effet de l'eau, pas celui de la fenêtre thermique
    /// du composé, qui réchauffe le pneu pluie entre 80 et 220 km/h : sec pluie / sec slick 0,85 puis 0,93).
    /// </summary>
    private static float SpeedRatio(WetTable table, int depth) =>
        table.Ratio(1, depth, WetKind.Braking, 2) / table.Ratio(1, 0, WetKind.Braking, 2) /
        (table.Ratio(1, depth, WetKind.Braking, 0) / table.Ratio(1, 0, WetKind.Braking, 0));

    /// <summary>Groupe <c>qss</c> : Sebring sec slick, pluie H3 et H4 ; la Cup se compare à la GT3 R (C1).</summary>
    public static void Qss(string vehicle, VehicleConfiguration configuration, Func<string, VehicleConfiguration> load)
    {
        InfoTimingBench timer = InfoTimingBench.Start();
        IReadOnlyList<CalibrationTargets.Band> bands = CalibrationTargets.For(vehicle);
        float dry = CalibrationQss.SebringSeconds(CalibrationBenchSetup.SpecsFor(configuration, 0), 0, 0f);
        VehicleSpecs rain = CalibrationBenchSetup.SpecsFor(configuration, 1);
        float h3 = CalibrationQss.SebringSeconds(rain, 1, WetCalibrationBench.DepthsMeters[H3]), h4 = CalibrationQss.SebringSeconds(rain, 1, WetCalibrationBench.DepthsMeters[H4]);
        Console.WriteLine(string.Create(C, $"QSS Sebring : sec slick {dry:F2} s, pluie H3 {h3:F2} s, pluie H4 {h4:F2} s"));
        HandlingBenchGroups.Line(bands, "P1", dry);
        HandlingBenchGroups.Line(bands, "M1", dry);
        HandlingBenchGroups.Line(bands, "W12", h3 / dry - 1f);
        HandlingBenchGroups.Line(bands, "W13", h4 / dry - 1f);
        if (CalibrationTargets.ClassOf(vehicle) == "cup")
        {
            float gt3 = CalibrationQss.SebringSeconds(CalibrationBenchSetup.SpecsFor(load("2024_porsche_992_gt3_r"), 0), 0, 0f);
            Console.WriteLine(string.Create(C, $"QSS Sebring : GT3 R sec slick {gt3:F2} s"));
            HandlingBenchGroups.Line(bands, "C1", dry / gt3);
        }
        Console.WriteLine(string.Create(C, $"~ DUREE qss {timer.Seconds:F1}"));
    }

    /// <summary>Suite du groupe <c>dry</c> : freinage, distance et vitesse de pointe (D3 à D5, P2, C2).</summary>
    public static void DryRest(string vehicle, VehicleSpecs specs)
    {
        IReadOnlyList<CalibrationTargets.Band> bands = CalibrationTargets.For(vehicle);
        float[] decel = WetCalibrationBench.BrakingDecelG(specs, 0, 0f);
        HandlingBenchGroups.Line(bands, "D3", decel[2]);
        HandlingBenchGroups.Line(bands, "D4", decel[0]);
        HandlingBenchGroups.Line(bands, "D5", WetCalibrationBench.BrakingDistanceMeters(specs, 200f));
        float vmax = CalibrationScenarios.Measure(specs).VmaxKph;
        HandlingBenchGroups.Line(bands, "P2", vmax);
        HandlingBenchGroups.Line(bands, "C2", vmax);
        if (specs.Abs is null)
        {
            ThresholdBraking threshold = WetCalibrationBench.BrakingAtThreshold(specs, 0f, 80f);
            Console.WriteLine(string.Create(C, $"FREIN seuil 80 km/h (sans ABS) : pédale {threshold.Pedal:F3}, {threshold.DecelG:F2} g"));
        }
    }

    private static void Pair(IReadOnlyList<CalibrationTargets.Band> bands, WetTable table, string id, int compound, int depth)
    {
        HandlingBenchGroups.Line(bands, id, table.Ratio(compound, depth, WetKind.Lateral, 0), " lat");
        HandlingBenchGroups.Line(bands, id, table.Ratio(compound, depth, WetKind.Braking, 0), " frein");
    }
}
