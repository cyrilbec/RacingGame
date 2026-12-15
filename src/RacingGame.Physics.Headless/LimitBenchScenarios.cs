using System.Globalization;
using System.Text;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Banc de limite : contrôle des mesures L1-L12 et invariants du banc.</summary>
internal static class LimitBenchScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Invariants du banc : une bande par mesure, mesures finies. La comparaison aux bandes se lit dans <c>--calibration-report</c>.</summary>
    public static void Verify(string vehicle, VehicleConfiguration configuration)
    {
        List<string> failures = LimitBenchMeasures.Print(vehicle, LimitBenchMeasures.Measure(configuration)).Where(failure => !failure.EndsWith(" HORS", StringComparison.Ordinal)).ToList();
        if (failures.Count > 0) throw new InvalidOperationException($"{failures.Count} mesure(s) : {string.Join(" ; ", failures)}");
    }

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
            HandlingBench.StraightNoiseResult n = HandlingBench.StraightNoise(specs, speed, LimitBenchMeasures.EncoderStepRadians);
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
        LimitBenchMeasures.Measures first = LimitBenchMeasures.Measure(configuration), second = LimitBenchMeasures.Measure(configuration);
        Require(Same(first.Front, second.Front) && Same(first.Rear, second.Rear) && Same(first.Car, second.Car), "deux exécutions du banc de limite diffèrent");
        foreach ((string id, string axle, float value) in LimitBenchMeasures.Rows(first))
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
