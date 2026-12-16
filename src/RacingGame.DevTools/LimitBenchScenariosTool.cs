using System.Globalization;
using System.Text;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.DevTools;

/// <summary>Rapports <c>--limit</c> et <c>--limit-wet</c> ; les mesures sont dans <see cref="LimitBenchMeasures"/>.</summary>
internal static class LimitBenchScenariosTool
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary><c>--limit</c> : affiche les douze mesures et écrit les courbes dans <c>artifacts/calibrage-reel/&lt;id&gt;_limit.csv</c>.</summary>
    public static int Report(string vehicle, VehicleConfiguration configuration)
    {
        LimitBenchMeasures.Measures m = LimitBenchMeasures.Measure(configuration);
        LimitBenchMeasures.Print(vehicle, m);
        Console.WriteLine(string.Create(C, $"  a_y max {m.Car.PeakLateralG:F2} g, volant à 1 g sur R 80 m {m.Car.Wheel1gDeg:F0} deg, couple de colonne max {m.Car.PeakTorqueNm:F1} N·m, L10 {(m.Car.SteerWindowReached ? "atteint" : "butée de direction avant 2·α_pic")}, L12 {(m.Car.PowerSpun ? "tête-à-queue" : "rattrapé")}"));
        float encoderStep = LimitBenchMeasures.EncoderStepRadians;
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        foreach ((string label, float speed) in new[] { ("arrêtée", 0f), ("100 km/h", 100f / 3.6f), ("200 km/h", 200f / 3.6f) })
        {
            HandlingBench.StraightNoiseResult n = HandlingBench.StraightNoise(specs, speed, encoderStep);
            Console.WriteLine(string.Create(C, $"  bruit en ligne droite, {label} : colonne {n.ColumnMeanNm:F2} N·m moyen, écart type {n.ColumnRmsNm:F3}, pic {n.ColumnPeakNm:F2} ; base écart type {n.BaseCleanRmsNm:F3} (angle exact) / {n.BaseJitterRmsNm:F3} N·m, pic {n.BaseJitterPeakNm:F2} (angle ±1 pas du codeur supposé, 16 bits sur 900° ; part mécanique de direction {n.MechanicsJitterRmsNm:F3} : frottement {n.FrictionRmsNm:F3}, amortissement {n.DampingRmsNm:F3}, inertie {n.InertiaRmsNm:F3})"));
        }
        string directory = Path.Combine("artifacts", "calibrage-reel");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, vehicle + "_limit.csv");
        File.WriteAllText(path, Csv(m), new UTF8Encoding(false));
        Console.WriteLine($"  courbes : {path}");
        return 0;
    }

    /// <summary><c>--limit --limit-wet</c> : L1, L2, L6, L7 du composé donné sur <c>TarmacWet</c>, à côté du slick sec ; mesure seulement, aucune bande.</summary>
    public static int ReportWet(string vehicle, string compound, VehicleConfiguration configuration)
    {
        foreach ((string label, string name, SurfaceType surface) in new[] { ("slick sec", "slick", SurfaceType.TarmacDry), (compound + " mouillé", compound, SurfaceType.TarmacWet) })
        {
            VehicleSpecs specs = configuration.ToVehicleSpecs(tireCompound: name);
            foreach ((string axle, bool front) in new[] { ("av", true), ("ar", false) })
            {
                TireLimitResult t = HandlingBench.TireLimit(specs, front, surface);
                Console.WriteLine(string.Create(C, $"  {label} {axle} : L1 {t.PeakSlipDeg:F2} deg, L2 {t.LateralDrop:F3}, L6 {t.PeakSlipRatio:F3}, L7 {t.LongitudinalDrop:F3}"));
            }
        }
        return 0;
    }

    private static string Csv(LimitBenchMeasures.Measures m)
    {
        StringBuilder text = new("curve,axle,x,y\n");
        foreach ((string axle, TireLimitResult t) in new[] { ("av", m.Front), ("ar", m.Rear) })
        {
            for (int i = 0; i < t.AlphaDeg.Length; i++) text.Append(C, $"Fy_alpha,{axle},{t.AlphaDeg[i]:G9},{t.FyNewtons[i]:G9}\n");
            for (int i = 0; i < t.AlphaDeg.Length; i++) text.Append(C, $"Mz_alpha,{axle},{t.AlphaDeg[i]:G9},{t.MzNewtonMeters[i]:G9}\n");
            for (int i = 0; i < t.Kappa.Length; i++) text.Append(C, $"Fx_kappa,{axle},{t.Kappa[i]:G9},{t.FxNewtons[i]:G9}\n");
        }
        for (int i = 0; i < m.Car.CurveLateralG.Length; i++) text.Append(C, $"torque_ay,-,{m.Car.CurveLateralG[i]:G9},{m.Car.CurveTorqueNm[i]:G9}\n");
        for (int i = 0; i < (m.Car.CurveProcessedNm?.Length ?? 0); i++) text.Append(C, $"base_ay,-,{m.Car.CurveLateralG[i]:G9},{m.Car.CurveProcessedNm![i]:G9}\n");
        return text.ToString();
    }
}
