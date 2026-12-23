using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Catalogue des mesures que les cibles de <c>fit/*.json</c> peuvent citer. Les mesures statiques ne simulent rien ; <c>bench.*</c> et <c>lap.*</c> lancent
/// les bancs de <see cref="CalibrationScenarios"/> et de <see cref="LapDriver"/> (quelques secondes à quelques dizaines de secondes par évaluation).
/// Chaque évaluation est indépendante et ne partage aucun état modifiable : elle peut tourner sur plusieurs fils.
/// </summary>
public static class PublicFitMeasures
{
    public const string LapPrefix = "lap.qssSeconds:";

    private static readonly string[] Static =
    [
        "mass.totalKg", "mass.withoutFuelKg", "mass.carWithoutDriverFuelKg", "geometry.wheelbaseMeters", "geometry.frontTrackMeters", "geometry.rearTrackMeters",
        "engine.peakPowerKw", "engine.peakPowerRpm", "engine.peakTorqueNm", "engine.peakTorqueRpm", "engine.redlineRpm",
    ];

    private static readonly string[] Bench =
        ["bench.to100Seconds", "bench.to200Seconds", "bench.vmaxKph", "bench.brake200Meters", "bench.circle40G", "bench.circle160G"];

    /// <summary>Noms des mesures sans argument, plus <c>lap.qssSeconds:&lt;circuit&gt;</c>.</summary>
    public static IReadOnlyList<string> Catalogue => [.. Static, .. Bench, LapPrefix + "<circuit>"];

    /// <summary>Circuit cité par une mesure <c>lap.*</c>, ou <c>null</c>.</summary>
    public static string? StageOf(string measure) => measure.StartsWith(LapPrefix, StringComparison.Ordinal) ? measure[LapPrefix.Length..] : null;

    /// <summary>Message d'erreur si <paramref name="measure"/> n'est pas au catalogue, sinon <c>null</c>.</summary>
    public static string? Validate(string measure)
    {
        if (Static.Contains(measure, StringComparer.Ordinal) || Bench.Contains(measure, StringComparer.Ordinal)) return null;
        if (StageOf(measure) is { Length: > 0 } && StagePackage.IsId(StageOf(measure)!)) return null;
        return $"mesure « {measure} » inconnue (catalogue : {string.Join(", ", Catalogue)})";
    }

    /// <summary>Mesures demandées pour <paramref name="configuration"/>, dans l'ordre de <paramref name="measures"/>.</summary>
    public static double[] Evaluate(VehicleConfiguration configuration, IReadOnlyList<string> measures, IReadOnlyDictionary<string, StageSetup> stages)
    {
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        CalibrationScenarios.Bench? bench = null;
        CalibrationEnvelope.Envelope? envelope = null;
        double[] values = new double[measures.Count];
        for (int i = 0; i < measures.Count; i++)
        {
            string measure = measures[i];
            if (StageOf(measure) is { } stageId)
            {
                if (!stages.TryGetValue(stageId, out StageSetup? stage)) throw new InvalidOperationException($"Circuit « {stageId} » non chargé.");
                VehicleSpecs slick = CalibrationBenchSetup.SpecsFor(configuration, 0);
                envelope ??= CalibrationQss.Envelope(slick, 0, 0f);
                values[i] = new LapDriver(stage, slick, envelope).QuasiSteadySeconds;
                continue;
            }
            if (measure.StartsWith("bench.", StringComparison.Ordinal))
            {
                bench ??= CalibrationScenarios.Measure(specs);
                values[i] = measure switch
                {
                    "bench.to100Seconds" => bench.Value.To100,
                    "bench.to200Seconds" => bench.Value.To200,
                    "bench.vmaxKph" => bench.Value.VmaxKph,
                    "bench.brake200Meters" => bench.Value.Brake200Meters,
                    "bench.circle40G" => bench.Value.Circle40G,
                    "bench.circle160G" => bench.Value.Circle160G,
                    _ => throw new InvalidOperationException($"Mesure {measure} inconnue."),
                };
                continue;
            }
            values[i] = measure switch
            {
                "mass.totalKg" => specs.MassKg,
                "mass.withoutFuelKg" => specs.MassKg - configuration.DefaultFuelLoadKg,
                "mass.carWithoutDriverFuelKg" => specs.MassKg - configuration.DefaultDriverMassKg - configuration.DefaultFuelLoadKg,
                "geometry.wheelbaseMeters" => specs.WheelbaseMeters,
                "geometry.frontTrackMeters" => specs.FrontTrackMeters,
                "geometry.rearTrackMeters" => specs.RearTrackMeters,
                "engine.redlineRpm" => specs.EngineRedlineRpm,
                "engine.peakPowerKw" => Peak(specs, power: true, rpm: false),
                "engine.peakPowerRpm" => Peak(specs, power: true, rpm: true),
                "engine.peakTorqueNm" => Peak(specs, power: false, rpm: false),
                "engine.peakTorqueRpm" => Peak(specs, power: false, rpm: true),
                _ => throw new InvalidOperationException($"Mesure {measure} inconnue."),
            };
        }
        return values;
    }

    /// <summary>Maximum de la courbe de couple (interpolée linéairement, pas de 10 tr/min) : puissance en kW ou couple en N·m, ou le régime où il se produit.</summary>
    private static double Peak(VehicleSpecs specs, bool power, bool rpm)
    {
        EngineTorquePoint[] curve = specs.EngineTorqueCurveNm ?? throw new InvalidOperationException("Courbe de couple absente.");
        double bestValue = double.MinValue, bestRpm = 0.0;
        for (int k = 0; k + 1 < curve.Length; k++)
        {
            double a = curve[k].EngineRpm, b = curve[k + 1].EngineRpm;
            for (double r = a; r <= b + 1e-9; r += 10.0)
            {
                double t = b > a ? (Math.Min(r, b) - a) / (b - a) : 0.0;
                double torque = curve[k].TorqueNm + t * (curve[k + 1].TorqueNm - curve[k].TorqueNm);
                double value = power ? torque * Math.Min(r, b) * 2.0 * Math.PI / 60.0 / 1000.0 : torque;
                if (value > bestValue) { bestValue = value; bestRpm = Math.Min(r, b); }
            }
        }
        return rpm ? bestRpm : bestValue;
    }
}
