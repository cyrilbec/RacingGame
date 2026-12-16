using RacingGame.Physics;
using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>Mesures du banc de limite (L1 à L12, F1, F2), partagées par <c>--limit</c>, <c>--calibration-report</c> et le contrôle du banc.</summary>
public static class LimitBenchMeasures
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public readonly record struct Measures(TireLimitResult Front, TireLimitResult Rear, VehicleLimitResult Car);

    public static Measures Measure(VehicleConfiguration configuration)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        TireLimitResult front = HandlingBench.TireLimit(specs, true), rear = HandlingBench.TireLimit(specs, false);
        return new Measures(front, rear, HandlingBench.VehicleLimit(specs, front.PeakSlipDeg, rear.PeakSlipDeg));
    }

    /// <summary>Les douze mesures dans l'ordre des identifiants : L1 à L7 par essieu (av, ar), L8 à L12 pour la voiture.</summary>
    public static IEnumerable<(string Id, string Axle, float Value)> Rows(Measures m)
    {
        foreach ((string axle, TireLimitResult t) in new[] { ("av", m.Front), ("ar", m.Rear) })
        {
            yield return ("L1", axle, t.PeakSlipDeg);
            yield return ("L2", axle, t.LateralDrop);
            yield return ("L3", axle, t.MzPeakRatio);
            yield return ("L4", axle, t.MzResidual);
            yield return ("L5", axle, t.LoadSensitivity);
            yield return ("L6", axle, t.PeakSlipRatio);
            yield return ("L7", axle, t.LongitudinalDrop);
        }
        yield return ("L8", "", m.Car.AyAtTorquePeakRatio);
        yield return ("L9", "", m.Car.TorqueAtAyPeakRatio);
        yield return ("L10", "", m.Car.SteerWindowDeg);
        yield return ("L11", "", m.Car.TrailBrakeRearSlipDeg);
        yield return ("L12", "", m.Car.PowerRearSlipDeg);
        yield return ("F1", "", m.Car.Torque1gNm);
        yield return ("F2", "", m.Car.PeakTorqueNm);
    }

    /// <summary>Retour de force : couple de colonne et couple demandé à la base (chaîne par défaut, base de 12 N·m) sur l'essai R 80 m.</summary>
    private static void PrintChain(VehicleLimitResult car)
    {
        float reference = new RacingGame.ForceFeedback.ForceFeedbackSettings().ReferenceTorqueNm;
        Console.WriteLine(string.Create(C, $"  chaîne FFB (R 80 m) : à 1 g {car.Torque1gNm:F1} N·m colonne -> {car.Processed1gNm:F2} N·m base ({car.Processed1gNm / reference:P0} de {reference:F0} N·m), " +
            $"maximum {car.PeakTorqueNm:F1} -> {car.ProcessedPeakNm:F2} N·m ({car.ProcessedPeakNm / reference:P0}), L9 colonne {car.TorqueAtAyPeakRatio:F3} / base (poids seul) {car.WeightedTorqueAtAyPeakRatio:F3} (écart {MathF.Abs(car.TorqueAtAyPeakRatio - car.WeightedTorqueAtAyPeakRatio):F3}) / base avec mécanique de direction {car.ProcessedTorqueAtAyPeakRatio:F3}"));
    }

    /// <summary>Une ligne par mesure (<c>L3 av 0.48 [0.35-0.65] OK</c>) ; l'échec porte sur une mesure non finie ou une bande bloquante dépassée.</summary>
    public static List<string> Print(string vehicle, Measures m)
    {
        IReadOnlyList<CalibrationTargets.Band> bands = CalibrationTargets.For(vehicle);
        List<string> failures = [];
        foreach ((string id, string axle, float value) in Rows(m).OrderBy(r => r.Id[0] == 'F').ThenBy(r => int.Parse(r.Id[1..], C)).ThenBy(r => r.Axle == "ar"))
        {
            CalibrationTargets.Band band = bands.FirstOrDefault(b => b.Group == (id[0] == 'F' ? "ffb" : "limit") && b.Id == id);
            string label = axle.Length == 0 ? id : $"{id} {axle}";
            if (band.Id is null) { failures.Add($"{label} : aucune bande"); continue; }
            string state = !float.IsFinite(value) ? "NON FINI" : band.Contains(value) ? "OK" : band.Blocking ? "HORS" : "HORS(est)";
            Console.WriteLine(string.Create(C, $"  {label} {value:G3} [{band.Min:G3}-{band.Max:G3}] {state}"));
            if (state is "NON FINI" or "HORS") failures.Add($"{label} {value:G3} {state}");
        }
        PrintChain(m.Car);
        return failures;
    }

    /// <summary>Contrôle de réglage : mesure et compare aux cibles du groupe <c>limit</c>.</summary>
    /// <summary>
    /// Pas du codeur supposé de la base : axe DirectInput de 16 bits sur 900° de rotation (la résolution réelle n'est pas publiée).
    /// </summary>
    public static readonly float EncoderStepRadians = 900f * MathF.PI / 180f / 65536f;
}
