using System.Text.Json;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary><c>track.json</c> de l'export MLTP, lu par l'outil <c>--export-mltp</c> et par ses contrôles.</summary>
public static class MltpExport
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false };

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
}
