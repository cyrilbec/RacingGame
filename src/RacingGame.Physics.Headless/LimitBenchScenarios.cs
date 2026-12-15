using System.Globalization;
using System.Text;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Banc de limite : contrôle des bandes L1-L12, invariants du banc et rapport <c>--limit</c>.</summary>
internal static class LimitBenchScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    internal readonly record struct Measures(TireLimitResult Front, TireLimitResult Rear, VehicleLimitResult Car);

    public static Measures Measure(VehicleConfiguration configuration)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        TireLimitResult front = HandlingBench.TireLimit(specs, true), rear = HandlingBench.TireLimit(specs, false);
        return new Measures(front, rear, HandlingBench.VehicleLimit(specs, front.PeakSlipDeg, rear.PeakSlipDeg));
    }

    /// <summary>Les douze mesures dans l'ordre des identifiants : L1 à L7 par essieu (av, ar), L8 à L12 pour la voiture.</summary>
    internal static IEnumerable<(string Id, string Axle, float Value)> Rows(Measures m)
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
    private static List<string> Print(string vehicle, Measures m)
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
    public static void Verify(string vehicle, VehicleConfiguration configuration)
    {
        List<string> failures = Print(vehicle, Measure(configuration));
        if (failures.Count > 0) throw new InvalidOperationException($"{failures.Count} mesure(s) : {string.Join(" ; ", failures)}");
    }

    /// <summary><c>--limit</c> : affiche les douze mesures et écrit les courbes dans <c>artifacts/calibrage-reel/&lt;id&gt;_limit.csv</c>.</summary>
    public static int Report(string vehicle, VehicleConfiguration configuration)
    {
        Measures m = Measure(configuration);
        Print(vehicle, m);
        Console.WriteLine(string.Create(C, $"  a_y max {m.Car.PeakLateralG:F2} g, volant à 1 g sur R 80 m {m.Car.Wheel1gDeg:F0} deg, couple de colonne max {m.Car.PeakTorqueNm:F1} N·m, L10 {(m.Car.SteerWindowReached ? "atteint" : "butée de direction avant 2·α_pic")}, L12 {(m.Car.PowerSpun ? "tête-à-queue" : "rattrapé")}"));
        float encoderStep = EncoderStepRadians;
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

    private static string Csv(Measures m)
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

    /// <summary>
    /// Pas du codeur supposé de la base : axe DirectInput de 16 bits sur 900° de rotation (la résolution réelle n'est pas publiée).
    /// </summary>
    internal static readonly float EncoderStepRadians = 900f * MathF.PI / 180f / 65536f;

    /// <summary>
    /// Volant droit et immobile (arrêtée, 100 km/h) : le couple physique est muet (sol plat) et la mécanique de direction, alimentée par un angle lu à ±1 pas de codeur,
    /// ne doit pas faire vibrer la base (le frottement et l'inertie dérivent un angle quantifié : 0,42 N·m efficaces et 1,0 N·m de crête avant le filtrage de l'accélération
    /// et l'élargissement de la zone de frottement, sur une base de 12 N·m).
    /// </summary>
    public static void StraightNoise(VehicleConfiguration configuration)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        foreach (float speed in new[] { 0f, 100f / 3.6f })
        {
            HandlingBench.StraightNoiseResult n = HandlingBench.StraightNoise(specs, speed, EncoderStepRadians);
            Console.WriteLine(string.Create(C, $"  {speed * 3.6f:F0} km/h : colonne écart type {n.ColumnRmsNm:F4} N·m ; base {n.BaseJitterRmsNm:F3} N·m efficaces, pic {n.BaseJitterPeakNm:F2} (frottement {n.FrictionRmsNm:F3}, amortissement {n.DampingRmsNm:F3}, inertie {n.InertiaRmsNm:F3})"));
            // Moteur au ralenti (0 km/h) : les à-coups de combustion et le régime de ralenti agissent sur la caisse par −I_e·α_e (0,04 et 0,02 N·m
            // efficaces mesurés au volant), à l'arrêt seulement ; en roulant (rapport engagé) la colonne reste muette.
            Require(n.ColumnRmsNm <= (speed == 0f ? .06f : .01f), $"le couple physique d'une ligne droite sur sol plat doit être muet ({n.ColumnRmsNm:F4} N·m efficaces à {speed * 3.6f:F0} km/h)");
            Require(n.BaseJitterRmsNm <= .15f && n.BaseJitterPeakNm <= .5f,
                $"angle de volant à ±1 pas de codeur : {n.BaseJitterRmsNm:F3} N·m efficaces et {n.BaseJitterPeakNm:F2} N·m de crête à la base à {speed * 3.6f:F0} km/h (limites 0,15 et 0,5 N·m)");
        }
    }

    /// <summary>Déterminisme (deux exécutions identiques au bit), pneu synthétique à courbe connue, signes et mesures finies.</summary>
    public static void Invariants(VehicleConfiguration configuration)
    {
        Synthetic();
        Measures first = Measure(configuration), second = Measure(configuration);
        Require(Same(first.Front, second.Front) && Same(first.Rear, second.Rear) && Same(first.Car, second.Car), "deux exécutions du banc de limite diffèrent");
        foreach ((string id, string axle, float value) in Rows(first))
            Require(float.IsFinite(value), $"{id} {axle} non finie ({value})");
        TireLimitResult tire = first.Front;
        Require(tire.FyNewtons[8] < 0f && tire.MzNewtonMeters[8] > 0f && tire.FxNewtons[8] > 0f,
            $"signes du pneu : Fy {tire.FyNewtons[8]:F0} N (attendu < 0 pour une dérive positive), Mz {tire.MzNewtonMeters[8]:F1} N·m (> 0), Fx {tire.FxNewtons[8]:F0} N (> 0 en traction)");
        Require(first.Car.TorqueOpposesSteering, "le couple de colonne en virage stabilisé doit s'opposer au braquage");
    }

    /// <summary>Profil de pneu à pic de glissement imposé : le banc doit retrouver κ_pic à 0,01 près et un α_pic qui émerge de la brosse (indépendant du pic imposé), avec Fy opposé à la vitesse latérale et Mz de rappel.</summary>
    private static void Synthetic()
    {
        PhysicsModelAxleSpecs axle = new()
        {
            BrushStiffnessLongitudinalNPerM2 = 6.3e6f, BrushStiffnessLateralNPerM2 = 9.3e6f, CarcassLongitudinalStiffnessNPerM = 4.8e5f,
            CarcassLateralStiffnessNPerM = 5.15e5f, CarcassTorsionalStiffnessNmPerRad = 600f
        };
        HandlingBench.DiscreteTire tire = new(.3475f, 275000f, axle, 0);
        foreach (float peakDeg in new[] { 5f, 7f, 9f })
        {
            SurfacePhysicsProfile profile = new(1.3f, 1.3f, peakDeg * MathF.PI / 180f, 0.012f, 0f, 0f, 0f, 0f)
            {
                LateralSlidingGripFraction = .8f,
                TractionSlip = new(.10f, .85f),
                SlidingVelocityScaleMps = 4f,
            };
            TireLimitResult result = HandlingBench.TireLimit(profile, TireModelSettings.Generic, 4000f, 100f / 3.6f, 0f, axle, tire);
            // Brosse discrétisée : l'angle du pic émerge de la raideur de brosse, de la carcasse et de μ, et ne suit plus peakSlipAngleDegrees
            // (mesuré 3,75° pour 5, 7 et 9° imposés, au lieu de l'angle imposé à 0,25° près) : il doit rester le même et dans la plage du pneu de course.
            Require(result.PeakSlipDeg is > 2f and < 6f && MathF.Abs(result.PeakSlipDeg - 3.75f) <= .25f,
                $"pneu synthétique : α_pic {result.PeakSlipDeg:F2}° pour {peakDeg:F2}° imposés (attendu 3,75° ±0,25°, indépendant de l'angle imposé)");
            Require(MathF.Abs(result.PeakSlipRatio - .10f) <= .01f, $"pneu synthétique : κ_pic {result.PeakSlipRatio:F3} au lieu de 0,100 (±0,01)");
            Require(result.FyNewtons[4] < 0f && result.MzNewtonMeters[4] > 0f, "pneu synthétique : Fy doit s'opposer à la vitesse latérale et Mz ramener la roue");
        }
    }

    private static bool Same(TireLimitResult a, TireLimitResult b) =>
        Bits(a.PeakSlipDeg, b.PeakSlipDeg) && Bits(a.LateralDrop, b.LateralDrop) && Bits(a.MzPeakRatio, b.MzPeakRatio) && Bits(a.MzResidual, b.MzResidual) &&
        Bits(a.LoadSensitivity, b.LoadSensitivity) && Bits(a.PeakSlipRatio, b.PeakSlipRatio) && Bits(a.LongitudinalDrop, b.LongitudinalDrop) &&
        Same(a.FyNewtons, b.FyNewtons) && Same(a.MzNewtonMeters, b.MzNewtonMeters) && Same(a.FxNewtons, b.FxNewtons);

    private static bool Same(VehicleLimitResult a, VehicleLimitResult b) =>
        Bits(a.AyAtTorquePeakRatio, b.AyAtTorquePeakRatio) && Bits(a.TorqueAtAyPeakRatio, b.TorqueAtAyPeakRatio) && Bits(a.SteerWindowDeg, b.SteerWindowDeg) &&
        Bits(a.TrailBrakeRearSlipDeg, b.TrailBrakeRearSlipDeg) && Bits(a.PowerRearSlipDeg, b.PowerRearSlipDeg) && Bits(a.PeakLateralG, b.PeakLateralG) &&
        Bits(a.PeakTorqueNm, b.PeakTorqueNm) && Bits(a.Torque1gNm, b.Torque1gNm) && Bits(a.Processed1gNm, b.Processed1gNm) &&
        Bits(a.ProcessedPeakNm, b.ProcessedPeakNm) && Bits(a.Wheel1gDeg, b.Wheel1gDeg) && Bits(a.WeightedTorqueAtAyPeakRatio, b.WeightedTorqueAtAyPeakRatio) && Bits(a.ProcessedTorqueAtAyPeakRatio, b.ProcessedTorqueAtAyPeakRatio) && Same(a.CurveLateralG, b.CurveLateralG) && Same(a.CurveTorqueNm, b.CurveTorqueNm);

    private static bool Same(float[] a, float[] b) => a.Length == b.Length && a.Zip(b).All(p => Bits(p.First, p.Second));

    private static bool Bits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
