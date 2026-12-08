using System.Text.Json;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// <c>--export-mltp --vehicle id --stage id [--out dossier]</c> : écrit <c>track.json</c>, <c>vehicle.json</c> et <c>ident.json</c>
/// (contrat <c>docs/plans/97-tour-optimal/contrat-export.md</c>) dans <c>artifacts/optimal/&lt;stage&gt;/&lt;vehicule&gt;/</c>.
/// Pas de verdict : l'export alimente l'outil Python hors ligne.
/// </summary>
internal static class MltpExport
{
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false };

    public static int Run(string vehicleId, in VehicleSpecs specs, string stageId, StageSetup stage, string? outDirectory)
    {
        string directory = Path.GetFullPath(outDirectory ?? Path.Combine("artifacts", "optimal", stageId, vehicleId));
        Directory.CreateDirectory(directory);
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        File.WriteAllText(Path.Combine(directory, "track.json"), JsonSerializer.Serialize(Track(stageId, stage, in specs), Json));
        File.WriteAllText(Path.Combine(directory, "vehicle.json"), JsonSerializer.Serialize(Vehicle(in specs), Json));
        File.WriteAllText(Path.Combine(directory, "ident.json"), JsonSerializer.Serialize(MltpIdentificationRuns.Identify(in specs), Json));
        Console.WriteLine($"Export MLTP : {directory} ({clock.Elapsed.TotalSeconds:F1} s)");
        return 0;
    }

    /// <summary><c>track.json</c> : couloir Curbs (marge d'une demi-largeur de voiture), repère à gauche positif.</summary>
    public static object Track(string stageId, StageSetup stage, in VehicleSpecs specs)
    {
        DrivableCorridor corridor = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
        RoadAlignment road = stage.Course.Road;
        List<object> nodes = new(corridor.Count);
        RoadFrame[] frames = new RoadFrame[corridor.Count];
        for (int i = 0; i < frames.Length; i++) frames[i] = road.At(corridor.FirstStation + i * corridor.SpacingMeters);
        for (int i = 0; i < corridor.Count; i++)
        {
            float s = i * corridor.SpacingMeters;
            RoadFrame frame = frames[i];
            // Courbure : variation du cap sur deux pas (la route importée ne porte pas de courbure) ; la somme sur une boucle vaut 2π.
            RoadFrame before = frames[corridor.Index(i - 1)], after = frames[corridor.Index(i + 1)];
            float turn = MathF.IEEERemainder(MathF.Atan2(after.Forward.Y, after.Forward.X) - MathF.Atan2(before.Forward.Y, before.Forward.X), MathF.Tau);
            float span = (i == 0 || i == frames.Length - 1) && !corridor.IsLoop ? corridor.SpacingMeters : 2f * corridor.SpacingMeters;
            nodes.Add(new
            {
                s,
                x = frame.Center.X,
                y = frame.Center.Y,
                z = frame.Center.Z,
                heading = MathF.Atan2(frame.Forward.Y, frame.Forward.X),
                curvature = turn / span,
                slope = MathF.Asin(Math.Clamp(corridor.Grade(i), -1f, 1f)),
                bank = frame.Bank,
                left = -corridor.LowerOffset(i),
                right = -corridor.UpperOffset(i),
            });
        }
        return new
        {
            schemaVersion = 1, stageId, loop = corridor.IsLoop, spacingMeters = corridor.SpacingMeters,
            limits = "Curbs", carHalfWidthMeters = TrackLimitsExtensions.CarHalfWidthMeters(in specs), nodes,
        };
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
