using System.Diagnostics;
using System.Text.Json;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--export-mltp --vehicle id --stage id [--out dossier]</c> : écrit <c>track.json</c>, <c>vehicle.json</c> et <c>ident.json</c>
/// (contrat <c>docs/plans/97-tour-optimal/contrat-export.md</c>) dans <c>artifacts/optimal/&lt;stage&gt;/&lt;vehicule&gt;/</c>.
/// Pas de verdict : l'export alimente l'outil Python hors ligne.
/// </summary>
internal static class MltpExportTool
{
    public static int Run(string vehicleId, in VehicleSpecs specs, string stageId, StageSetup stage, string? outDirectory)
    {
        string directory = Path.GetFullPath(outDirectory ?? Path.Combine("artifacts", "optimal", stageId, vehicleId));
        Directory.CreateDirectory(directory);
        Stopwatch clock = Stopwatch.StartNew();
        File.WriteAllText(Path.Combine(directory, "track.json"), JsonSerializer.Serialize(MltpExport.Track(stageId, stage, in specs), MltpExport.Json));
        File.WriteAllText(Path.Combine(directory, "vehicle.json"), JsonSerializer.Serialize(Vehicle(in specs), MltpExport.Json));
        File.WriteAllText(Path.Combine(directory, "ident.json"), JsonSerializer.Serialize(MltpIdentificationRuns.Identify(in specs), MltpExport.Json));
        Console.WriteLine($"Export MLTP : {directory} ({clock.Elapsed.TotalSeconds:F1} s)");
        return 0;
    }

    /// <summary><c>vehicle.json</c> : les caractéristiques que le modèle à deux voies utilise.</summary>
    public static object Vehicle(in VehicleSpecs specs)
    {
        float front = specs.GetSuspension(true).AntiRollRateNPerMeter, rear = specs.GetSuspension(false).AntiRollRateNPerMeter;
        // Raideur de roulis : barres anti-roulis des deux essieux, à défaut 0,5 (le contrat laisse le repli).
        float roll = front + rear > 0f ? front / (front + rear) : .5f;
        return new
        {
            massKg = specs.MassKg,
            wheelbaseMeters = specs.WheelbaseMeters,
            frontWeightFraction = specs.FrontWeightDistribution,
            cogHeightMeters = specs.CenterOfMassHeightMeters,
            frontTrackMeters = specs.FrontTrackMeters,
            rearTrackMeters = specs.RearTrackMeters,
            yawInertiaKgM2 = specs.InertiaTensorKgM2.Z,
            steeringRatio = specs.SteeringRatio,
            maxSteerWheelRad = specs.EffectiveMaximumRoadWheelAngleRadians * specs.SteeringRatio,
            brakeBiasFront = specs.DefaultFrontBrakeSharePercent / 100f,
            rollStiffnessFrontFraction = roll,
            wheelRadiusMeters = specs.WheelRadiusMeters,
        };
    }
}
