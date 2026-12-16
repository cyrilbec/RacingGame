using RacingGame.Harness;
using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

/// <summary>Contrôles du banc mouillé (scénario « banc réel ») et groupes <c>dry</c> (suite), <c>wet</c> et <c>qss</c> de <c>--calibrate-real</c>.</summary>
internal static class WetCalibrationBenchScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const int H1 = 1, H2 = 2, H3 = 3, H4 = 4;

    public static void Verify(VehicleConfiguration configuration)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        float[] lateral = WetCalibrationBench.DepthsMeters.Select(d => WetCalibrationBench.LateralPeakG(specs, 0, d, 80f)).ToArray();
        Console.WriteLine(string.Create(C, $"  a_y slick 80 km/h : {string.Join(" > ", lateral.Select(g => g.ToString("F3", C)))} g (sec, 0,1, 0,5, 1, 2,5 mm)"));
        for (int i = 1; i < lateral.Length; i++)
            Require(float.IsFinite(lateral[i]) && lateral[i] < lateral[i - 1], $"a_y slick à 80 km/h non strictement décroissant : {lateral[i - 1]:F3} g à {WetCalibrationBench.DepthsMeters[i - 1] * 1000f:G3} mm, {lateral[i]:F3} g à {WetCalibrationBench.DepthsMeters[i] * 1000f:G3} mm");
        Console.WriteLine(string.Create(C, $"  a_y slick 80 km/h : H2 {lateral[H2]:F3} g, H4 {lateral[H4]:F3} g ({lateral[H4] / lateral[H2] - 1f:+0.0%;-0.0%} de H2 à H4)"));

        float[] decel = WetCalibrationBench.BrakingDecelG(specs, 0, 0f);
        float distance = WetCalibrationBench.BrakingDistanceMeters(specs, 200f);
        Console.WriteLine(string.Create(C, $"  freinage sec slick : {decel[0]:F2} g à 80, {decel[1]:F2} g à 150, {decel[2]:F2} g à 220 km/h ; 200-0 km/h {distance:F1} m"));
        Require(decel.All(g => float.IsFinite(g) && g > .3f) && float.IsFinite(distance) && distance > 20f, $"décélérations ou distance de freinage non finies : {string.Join(" ", decel)}, {distance}");

        if (specs.Abs is null)
        {
            ThresholdBraking threshold = WetCalibrationBench.BrakingAtThreshold(specs, 0f, 80f);
            Console.WriteLine(string.Create(C, $"  freinage au seuil à 80 km/h (sans ABS) : pédale {threshold.Pedal:F3}, {threshold.DecelG:F2} g, blocage max {threshold.LockedSeconds:F3} s"));
            Require(threshold.Pedal > .2f && threshold.Pedal < 1f, $"pédale au seuil {threshold.Pedal:F3} hors de ]0,2 ; 1[");
            Require(threshold.LockedSeconds <= .05f, $"blocage de {threshold.LockedSeconds:F3} s dans la passe rendue (au plus 0,05 s)");
        }

        float qss = CalibrationQss.SebringSeconds(specs, 0, 0f);
        CalibrationEnvelope.Envelope reference = CalibrationEnvelope.MeasureEnvelope(specs);
        float lap = new LapDriver(CalibrationQss.Stage, specs, reference).QuasiSteadySeconds;
        Console.WriteLine(string.Create(C, $"  QSS Sebring sec slick : banc {qss:F2} s, chemin LAP_QSS_ONLY {lap:F2} s (écart {qss - lap:+0.000;-0.000;0.000} s)"));
        Require(MathF.Abs(qss - lap) <= .1f && BitConverter.SingleToInt32Bits(qss) == BitConverter.SingleToInt32Bits(lap), $"QSS sec du banc {qss:F3} s contre {lap:F3} s (enveloppe sèche différente)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
