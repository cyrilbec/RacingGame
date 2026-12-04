using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Measurement only: cross slope and height regularity of an imported stage along its route.</summary>
internal static class BankReportTool
{
    public const float StepMeters = .5f, BankThresholdDegrees = 20f;
    private static readonly float[] Offsets = [-6, -3, 0, 3, 6];
    /// <summary>Cross slope is read at 0 and +-3 m only: points at +-6 m often sit on an edge or a wall.</summary>
    private const float BankMaxOffset = 3f;

    public static int Report(StageSetup stage, string id)
    {
        RoadAlignment road = stage.Course.Road;
        int count = (int)(road.Length / StepMeters) + 1;
        int lateral = Offsets.Length;
        float[] height = new float[count * lateral];
        float[] bank = new float[count * lateral];
        bool[] ground = new bool[count * lateral];
        int missing = 0;
        for (int i = 0; i < count; i++)
        {
            RoadFrame frame = road.At(MathF.Min(i * StepMeters, road.Length));
            Vector2 right = frame.Right;
            for (int k = 0; k < lateral; k++)
            {
                Vector3 point = frame.AtOffset(-Offsets[k]);
                if (!stage.Terrain.TryQuery(in point, out TrackSurfaceSample sample)) { missing++; continue; }
                int at = i * lateral + k;
                ground[at] = true;
                height[at] = sample.HeightMeters;
                float across = Vector2.Dot(new Vector2(sample.Normal.X, sample.Normal.Y), right);
                bank[at] = MathF.Abs(MathF.Atan2(across, sample.Normal.Z)) * 180f / MathF.PI;
            }
        }

        float maxBank = 0, maxBankStation = 0;
        List<float> banks = [];
        bool[] steep = new bool[count];
        for (int i = 0; i < count; i++)
            for (int k = 0; k < lateral; k++)
            {
                if (!ground[i * lateral + k] || MathF.Abs(Offsets[k]) > BankMaxOffset) continue;
                float value = bank[i * lateral + k];
                banks.Add(value);
                if (value > maxBank) { maxBank = value; maxBankStation = i * StepMeters; }
                if (value > BankThresholdDegrees) steep[i] = true;
            }

        List<float> inside = [], outside = [];
        float insideMax = 0, insideStation = 0, outsideMax = 0, outsideStation = 0;
        List<(float Value, float Station)> all = [];
        for (int i = 1; i < count - 1; i++)
            for (int k = 0; k < lateral; k++)
            {
                int at = i * lateral + k;
                if (!ground[at] || !ground[at - lateral] || !ground[at + lateral]) continue;
                float second = MathF.Abs(height[at + lateral] - 2 * height[at] + height[at - lateral]);
                float station = i * StepMeters;
                all.Add((second, station));
                if (steep[i]) { inside.Add(second); if (second > insideMax) { insideMax = second; insideStation = station; } }
                else { outside.Add(second); if (second > outsideMax) { outsideMax = second; outsideStation = station; } }
            }

        string ranges = Ranges(steep);
        Console.WriteLine($"{id} : {count} stations, {count * lateral} points, sans sol {missing}");
        Console.WriteLine($"  dévers p99 {P99(banks):F1}° (critère), max {maxBank:F1}° à la station {maxBankStation:F1} m ; > {BankThresholdDegrees:F0}° : {ranges}");
        Console.WriteLine($"  différence seconde dans ces plages : max {insideMax * 1000:F2} mm à {insideStation:F1} m, p99 {P99(inside) * 1000:F2} mm ({inside.Count} points)");
        Console.WriteLine($"  différence seconde ailleurs : max {outsideMax * 1000:F2} mm à {outsideStation:F1} m, p99 {P99(outside) * 1000:F2} mm ({outside.Count} points)");
        List<(float Value, float Station)> top = [];
        foreach (var item in all.OrderByDescending(item => item.Value))
        {
            if (top.Any(other => MathF.Abs(other.Station - item.Station) < 20f)) continue;
            top.Add(item);
            if (top.Count == 5) break;
        }
        Console.WriteLine("  plus fortes différences secondes : " + string.Join(", ", top.Select(item => $"{item.Value * 1000:F1} mm à {item.Station:F1} m")));
        return 0;
    }

    private static float P99(List<float> values)
    {
        if (values.Count == 0) return 0;
        float[] sorted = values.ToArray();
        Array.Sort(sorted);
        return sorted[(int)Math.Clamp(Math.Ceiling(.99 * sorted.Length) - 1, 0, sorted.Length - 1)];
    }

    private static string Ranges(bool[] steep)
    {
        List<string> parts = [];
        for (int i = 0; i < steep.Length; i++)
        {
            if (!steep[i]) continue;
            int start = i;
            while (i + 1 < steep.Length && steep[i + 1]) i++;
            parts.Add($"{start * StepMeters:F1}-{i * StepMeters:F1} m");
        }
        return parts.Count == 0 ? "aucune" : string.Join(", ", parts);
    }
}
