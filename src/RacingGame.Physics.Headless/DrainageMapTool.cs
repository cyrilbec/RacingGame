using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Builds the drainage map (puddle basins and runoff slopes) of a stage from its contact surface.</summary>
internal static class DrainageMapTool
{
    public const float HalfWidthMeters = StageSetup.DefaultDrainageHalfWidthMeters;
    public const float PoolThresholdMeters = .002f;

    internal readonly record struct Stats(int Pools, float CapacityP50, float CapacityP95, float CapacityMax, float MedianCrossSlope);

    public static int Build(StageSetup stage, string stageJsonPath)
    {
        Stopwatch clock = Stopwatch.StartNew();
        TrackDrainageMap map = TrackDrainageMap.Build(stage.Course.Road, stage.Terrain, HalfWidthMeters);
        double seconds = clock.Elapsed.TotalSeconds;
        string mapPath = Path.Combine(Path.GetDirectoryName(stageJsonPath)!, "water.bin");
        using (FileStream output = File.Create(mapPath)) map.Write(output);
        JsonObject root = JsonNode.Parse(File.ReadAllText(stageJsonPath))!.AsObject();
        JsonObject water = root["water"] as JsonObject ?? new JsonObject();
        water["map"] = "water.bin"; water["halfWidthMeters"] = HalfWidthMeters;
        root["water"] = water;
        File.WriteAllText(stageJsonPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
        Stats stats = Measure(map);
        Console.WriteLine($"drainage {map.Layout.StationCells}x{map.Layout.LateralCells}, {new FileInfo(mapPath).Length / 1024} Ko, {seconds:F1} s ; " +
            $"cuvettes > 2 mm : {stats.Pools} ; capacité p50/p95/max {stats.CapacityP50 * 1000:F3}/{stats.CapacityP95 * 1000:F2}/{stats.CapacityMax * 1000:F1} mm ; " +
            $"dévers médian {stats.MedianCrossSlope * 100:F2} %");
        return 0;
    }

    /// <summary>Basins above 2 mm are counted as 4-connected groups of cells; the cross slope is the median |dz/dd| on asphalt and kerbs.</summary>
    public static Stats Measure(TrackDrainageMap map)
    {
        int stations = map.Layout.StationCells, laterals = map.Layout.LateralCells;
        ReadOnlySpan<float> capacity = map.CapacityMeters;
        float[] sorted = capacity.ToArray();
        Array.Sort(sorted);
        float At(float[] values, double fraction) => values.Length == 0 ? 0f : values[(int)Math.Clamp(Math.Ceiling(fraction * values.Length) - 1, 0, values.Length - 1)];

        bool[] seen = new bool[capacity.Length];
        Stack<int> pending = new();
        int pools = 0;
        for (int start = 0; start < capacity.Length; start++)
        {
            if (seen[start] || capacity[start] <= PoolThresholdMeters) continue;
            pools++; seen[start] = true; pending.Push(start);
            while (pending.Count > 0)
            {
                int cell = pending.Pop(), s = cell / laterals, l = cell % laterals;
                Visit(((s + 1) % stations) * laterals + l); Visit(((s + stations - 1) % stations) * laterals + l);
                if (l > 0) Visit(cell - 1);
                if (l < laterals - 1) Visit(cell + 1);
            }
        }
        void Visit(int index)
        {
            if (seen[index] || map.CapacityMeters[index] <= PoolThresholdMeters) return;
            seen[index] = true; pending.Push(index);
        }

        ReadOnlySpan<float> lateral = map.SlopeLateral;
        ReadOnlySpan<byte> material = map.Material;
        List<float> cross = new();
        for (int i = 0; i < lateral.Length; i++)
            if (material[i] is (byte)SurfaceMaterialId.Asphalt or (byte)SurfaceMaterialId.Curb) cross.Add(MathF.Abs(lateral[i]));
        if (cross.Count == 0) for (int i = 0; i < lateral.Length; i++) cross.Add(MathF.Abs(lateral[i]));
        float[] crossSorted = cross.ToArray();
        Array.Sort(crossSorted);
        return new Stats(pools, At(sorted, .5), At(sorted, .95), sorted.Length == 0 ? 0f : sorted[^1], At(crossSorted, .5));
    }
}
