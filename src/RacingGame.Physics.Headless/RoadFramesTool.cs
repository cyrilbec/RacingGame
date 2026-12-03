using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.Frontend;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Exports the road frames, the GLB-to-ISO matrix and 200 projection checks (contrat-uv-route.md, section 1).</summary>
internal static class RoadFramesTool
{
    private const int CheckCount = 200;

    public static int Export(StageSetup stage, string stageId, string outputPath)
    {
        RoadAlignment road = stage.Course.Road;
        float length = road.Length;
        float half = stage.RubberBaseline?.HalfWidthMeters ?? stage.Drainage.Layout.HalfWidthMeters;

        // StageCatalog.LoadVisual poses no transform on the decor node: the GLB scene is in Godot axes (identity node transform).
        // The matrix is the inverse of the host conversion (row-major, column vectors), taken from the images of the Godot axes.
        EngineCoordinates godot = new(EngineAxes.Godot);
        Vector3 x = godot.ToIsoPosition(Vector3.UnitX), y = godot.ToIsoPosition(Vector3.UnitY), z = godot.ToIsoPosition(Vector3.UnitZ);
        float[] glbToIso = [x.X, y.X, z.X, 0, x.Y, y.Y, z.Y, 0, x.Z, y.Z, z.Z, 0, 0, 0, 0, 1];

        StringBuilder json = new();
        json.Append("{\"version\":1,\"stage\":\"").Append(stageId).Append("\",\"roadLengthMeters\":").Append(F(length))
            .Append(",\"closed\":").Append(road.IsLoop ? "true" : "false").Append(",\"halfWidthMeters\":").Append(F(half))
            .Append(",\"glbToIso\":[").Append(string.Join(",", glbToIso.Select(F))).Append("],\"frames\":[");
        for (int i = 0; i < road.Frames.Count; i++)
        {
            RoadFrame frame = road.Frames[i];
            json.Append(i == 0 ? "" : ",").Append('[').Append(F(frame.Station)).Append(',').Append(F(frame.Center.X)).Append(',')
                .Append(F(frame.Center.Y)).Append(',').Append(F(frame.Center.Z)).Append(']');
        }
        json.Append("],\"checks\":[");
        Random random = new(37);
        for (int i = 0; i < CheckCount; i++)
        {
            float station = (float)(random.NextDouble() * length) % length;
            float offset = (float)((random.NextDouble() * 2 - 1) * (half + 3));
            float jitter = (float)((random.NextDouble() * 2 - 1) * .5);
            RoadFrame at = road.At(station);
            Vector2 left = new(-at.Forward.Y, at.Forward.X);
            Vector2 xy = at.XY + left * offset + at.Forward * jitter;
            RoadProjection projection = road.Project(xy);
            json.Append(i == 0 ? "" : ",").Append('[').Append(F(xy.X)).Append(',').Append(F(xy.Y)).Append(',').Append(F(at.Center.Z)).Append(',')
                .Append(F(projection.Station)).Append(',').Append(F(projection.Offset)).Append(']');
        }
        json.Append("]}\n");
        string? directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (directory is not null) Directory.CreateDirectory(directory);
        File.WriteAllText(outputPath, json.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"road-frames : {road.Frames.Count} repères, L={length:F1} m, h={half:F1} m, {CheckCount} contrôles -> {outputPath}");
        return 0;
    }

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
}
