using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Mesures de la carte de drainage, lues par l'outil <c>--build-drainage-map</c> et par ses contrôles.</summary>
public static class DrainageMapStats
{
    public const float HalfWidthMeters = StageSetup.DefaultDrainageHalfWidthMeters;
    public const float PoolThresholdMeters = .002f;

    public readonly record struct Stats(int Pools, float CapacityP50, float CapacityP95, float CapacityMax, float MedianCrossSlope);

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
