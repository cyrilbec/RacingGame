using RacingGame.Physics.Configuration;
using System.Diagnostics;
using System.Globalization;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>Scénario « banc réel » (partie tenue de route) et rapport <c>--calibrate-real</c>.</summary>
internal static class HandlingBenchScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const float Kph = 1f / 3.6f;

    public static void Verify(VehicleConfiguration configuration)
    {
        Formula();
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        UndersteerResult first = HandlingBench.UndersteerConstantRadius(specs, 40f, 0, null), second = HandlingBench.UndersteerConstantRadius(specs, 40f, 0, null);
        Require(BitConverter.SingleToInt32Bits(first.GradientDegPerG) == BitConverter.SingleToInt32Bits(second.GradientDegPerG)
            && BitConverter.SingleToInt32Bits(first.PeakLateralG) == BitConverter.SingleToInt32Bits(second.PeakLateralG), $"K sec R 40 m différent entre deux exécutions : {first.GradientDegPerG:R} contre {second.GradientDegPerG:R}");
        UndersteerResult speed = HandlingBench.UndersteerConstantSpeed(specs, 150f * Kph, 0, null);
        StepSteerResult step = HandlingBench.StepSteer(specs, 100f * Kph, .4f, 0, null);
        Console.WriteLine(string.Create(C, $"  R 40 m : K {first.GradientDegPerG:F2} °/g (R² {first.FitR2:F3}, {first.Samples} éch.), a_y max {first.PeakLateralG:F2} g ; 150 km/h : K {speed.GradientDegPerG:F2} °/g, a_y max {speed.PeakLateralG:F2} g"));
        Console.WriteLine(string.Create(C, $"  échelon 100 km/h, {step.SteadyLateralG:F2} g : T90 lacet {step.YawT90S:F3} s, dépassement {step.YawOvershoot * 100f:F1} %, T90 a_y {step.LateralT90S:F3} s"));
        foreach (UndersteerResult r in new[] { first, speed })
            Require(float.IsFinite(r.GradientDegPerG) && float.IsFinite(r.FitR2) && float.IsFinite(r.PeakLateralG) && r.Samples >= 20 && r.PeakLateralG > .3f, $"résultat de sous-virage non fini ou sans échantillons : {r}");
        Require(float.IsFinite(step.YawT90S) && float.IsFinite(step.LateralT90S) && float.IsFinite(step.YawOvershoot) && float.IsFinite(step.YawGainPerS) && step.SteadyLateralG > .1f, $"échelon non fini : {step}");
        WetCalibrationBenchScenarios.Verify(configuration);
    }

    private static void Formula()
    {
        UndersteerResult fit = HandlingBench.Fit([(.2f, .30f), (.4f, .50f), (.6f, .70f)], 1f);
        Require(MathF.Abs(fit.GradientDegPerG - 1f) < 1e-5f && MathF.Abs(fit.FitR2 - 1f) < 1e-5f && fit.Samples == 3, $"cas de référence de K : {fit.GradientDegPerG:F6} °/g, R² {fit.FitR2:F6} (attendu 1 et 1)");
    }

    /// <summary>Rapport <c>--calibrate-real</c> : sans groupe, les trois ; une ligne <c>DUREE</c> par groupe calculé.</summary>
    public static int Report(string vehicle, VehicleConfiguration configuration, string? group, Func<string, VehicleConfiguration> load)
    {
        foreach (string name in group is null ? new[] { "dry", "wet", "qss" } : new[] { group })
            RunGroup(name, vehicle, configuration, load);
        return 0;
    }

    /// <summary>Calcul d'un groupe, partagé par le rapport et par le scénario des bandes.</summary>
    internal static void RunGroup(string group, string vehicle, VehicleConfiguration configuration, Func<string, VehicleConfiguration> load, int? wetPart = null)
    {
        switch (group)
        {
            case "dry": Dry(vehicle, configuration); break;
            case "wet": WetCalibrationBenchScenarios.Wet(vehicle, configuration, wetPart); break;
            default: WetCalibrationBenchScenarios.Qss(vehicle, configuration, load); break;
        }
    }

    private static void Dry(string vehicle, VehicleConfiguration configuration)
    {
        long start = Stopwatch.GetTimestamp();
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        IReadOnlyList<CalibrationTargets.Band> bands = CalibrationTargets.For(vehicle);
        UndersteerResult radius = HandlingBench.UndersteerConstantRadius(specs, 40f, 0, null), speed = HandlingBench.UndersteerConstantSpeed(specs, 150f * Kph, 0, null);
        StepSteerResult step = HandlingBench.StepSteer(specs, 100f * Kph, .4f, 0, null);
        Line(bands, "D1", radius.PeakLateralG);
        Line(bands, "D2", speed.PeakLateralG);
        Line(bands, "D6", radius.GradientDegPerG);
        Line(bands, "D7", speed.GradientDegPerG);
        Line(bands, "D8", step.YawT90S);
        Line(bands, "D9", step.YawOvershoot * 100f);
        Line(bands, "D10", step.LatLagS);
        WetCalibrationBenchScenarios.DryRest(vehicle, specs);
        Console.WriteLine(string.Create(C, $"~ DUREE dry {Stopwatch.GetElapsedTime(start).TotalSeconds:F1}"));
    }

    /// <summary>Valeurs mesurées recueillies par <see cref="Line"/> quand un scénario les demande (même calcul que le rapport).</summary>
    [ThreadStatic] internal static List<(string Id, float Value)>? Sink;

    internal static void Line(IReadOnlyList<CalibrationTargets.Band> bands, string id, float value, string suffix = "")
    {
        foreach (CalibrationTargets.Band b in bands)
        {
            if (b.Id != id) continue;
            Sink?.Add((b.Id + suffix, value));
            string state = b.Contains(value) ? "OK" : b.Blocking ? "HORS" : "HORS(est)";
            Console.WriteLine(string.Create(C, $"REF {b.Id}{suffix} {b.Label} : {value.ToString("G3", C)} {b.Unit} [{b.Min:G3} ; {b.Max:G3}] {state} ({b.Source})"));
            return;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
