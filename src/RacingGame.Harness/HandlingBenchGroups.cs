using RacingGame.Physics;
using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>Calcul des groupes <c>dry</c>, <c>wet</c> et <c>qss</c> du banc réel et recueil des mesures par bande.</summary>
public static class HandlingBenchGroups
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const float Kph = 1f / 3.6f;

    /// <summary>Calcul d'un groupe, partagé par le rapport et par le scénario des bandes.</summary>
    public static void RunGroup(string group, string vehicle, VehicleConfiguration configuration, Func<string, VehicleConfiguration> load, int? wetPart = null)
    {
        switch (group)
        {
            case "dry": Dry(vehicle, configuration); break;
            case "wet": WetCalibrationGroups.Wet(vehicle, configuration, wetPart); break;
            default: WetCalibrationGroups.Qss(vehicle, configuration, load); break;
        }
    }

    private static void Dry(string vehicle, VehicleConfiguration configuration)
    {
        InfoTimingBench timer = InfoTimingBench.Start();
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
        WetCalibrationGroups.DryRest(vehicle, specs);
        Console.WriteLine(string.Create(C, $"~ DUREE dry {timer.Seconds:F1}"));
    }

    /// <summary>Valeurs mesurées recueillies par <see cref="Line"/> quand un scénario les demande (même calcul que le rapport).</summary>
    [ThreadStatic] public static List<(string Id, float Value)>? Sink;

    public static void Line(IReadOnlyList<CalibrationTargets.Band> bands, string id, float value, string suffix = "")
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
}
