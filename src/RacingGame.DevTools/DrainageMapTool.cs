using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Harness;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>Builds the drainage map (puddle basins and runoff slopes) of a stage from its contact surface.</summary>
internal static class DrainageMapTool
{
    public static int Build(StageSetup stage, string stageJsonPath)
    {
        Stopwatch clock = Stopwatch.StartNew();
        TrackDrainageMap map = TrackDrainageMap.Build(stage.Course.Road, stage.Terrain, DrainageMapStats.HalfWidthMeters);
        double seconds = clock.Elapsed.TotalSeconds;
        string mapPath = Path.Combine(Path.GetDirectoryName(stageJsonPath)!, "water.bin");
        using (FileStream output = File.Create(mapPath)) map.Write(output);
        JsonObject root = JsonNode.Parse(File.ReadAllText(stageJsonPath))!.AsObject();
        JsonObject water = root["water"] as JsonObject ?? new JsonObject();
        water["map"] = "water.bin"; water["halfWidthMeters"] = DrainageMapStats.HalfWidthMeters;
        root["water"] = water;
        File.WriteAllText(stageJsonPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
        DrainageMapStats.Stats stats = DrainageMapStats.Measure(map);
        Console.WriteLine($"drainage {map.Layout.StationCells}x{map.Layout.LateralCells}, {new FileInfo(mapPath).Length / 1024} Ko, {seconds:F1} s ; " +
            $"cuvettes > 2 mm : {stats.Pools} ; capacité p50/p95/max {stats.CapacityP50 * 1000:F3}/{stats.CapacityP95 * 1000:F2}/{stats.CapacityMax * 1000:F1} mm ; " +
            $"dévers médian {stats.MedianCrossSlope * 100:F2} %");
        return 0;
    }
}
