using RacingGame.Harness;
using RacingGame.Physics.Configuration;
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
