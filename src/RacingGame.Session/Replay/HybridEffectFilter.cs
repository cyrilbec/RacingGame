using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>Where the player is allowed to touch the track, to keep of the effects of the other cars only the writes that its replay needs.</summary>
public readonly record struct HybridTrackFootprint(RoadGridLayout? Rubber, RoadGridLayout? Water, float MarginMeters = HybridTrackFootprint.DefaultMarginMeters)
{
    /// <summary>Half length of the stretch of road (m) on each side of the player in which its wheels may read or write a cell: patches, kernel of the deposits, interpolation.</summary>
    public const float DefaultMarginMeters = 15f;
}

/// <summary>
/// Keeps, among the cells the other cars wrote, those the player's replay reads. A write sets the absolute value of a cell until the next write of
/// the same cell; it matters only if the player is near the cell (along the road) in that interval. The other writes are dropped: the player never
/// reads them, and the next write kept is absolute. The state of the player stays identical; the marks of the other cars far from its path are not replayed.
/// </summary>
internal static class HybridEffectFilter
{
    public static HybridEffectEntry[] Apply(HybridEffectEntry[] effects, HybridStateSample[] states, int intervalSteps, in HybridTrackFootprint footprint)
    {
        List<(int Step, float Station)> player = [];
        foreach (HybridStateSample s in states)
            if (s.Car == 0 && float.IsFinite(s.Station)) player.Add((s.Step, s.Station));
        if (player.Count == 0 || (footprint.Rubber is null && footprint.Water is null)) return effects;

        List<int>[]? rubberRows = footprint.Rubber is { } rubberLayout ? Visits(player, rubberLayout, footprint.MarginMeters) : null;
        List<int>[]? waterRows = footprint.Water is { } waterLayout ? Visits(player, waterLayout, footprint.MarginMeters) : null;

        // Reverse pass: the step of the next write of each cell, then the selection.
        HybridEffectEntry[] result = new HybridEffectEntry[effects.Length];
        Dictionary<int, long> nextRubber = [], nextWater = [];
        for (int k = effects.Length - 1; k >= 0; k--)
        {
            HybridEffectEntry e = effects[k];
            (int[] rubberCells, RubberCell[] rubber) = Keep(e.RubberCells, e.Rubber, e.Step, nextRubber, rubberRows, footprint.Rubber?.LateralCells ?? 1, intervalSteps);
            (int[] waterCells, WaterCell[] water) = Keep(e.WaterCells, e.Water, e.Step, nextWater, waterRows, footprint.Water?.LateralCells ?? 1, intervalSteps);
            result[k] = new HybridEffectEntry(e.Step, rubberCells, rubber, waterCells, water);
        }
        return result;
    }

    private static (int[] Cells, T[] Values) Keep<T>(int[] cells, T[] values, long step, Dictionary<int, long> nextWrite, List<int>[]? rows, int laterals, int interval)
    {
        List<int> keptCells = [];
        List<T> kept = [];
        for (int i = 0; i < cells.Length; i++)
        {
            int cell = cells[i];
            long next = nextWrite.TryGetValue(cell, out long following) ? following : long.MaxValue;
            nextWrite[cell] = step;
            if (rows is null || NeededBetween(rows[Math.Min(rows.Length - 1, cell / laterals)], step - interval, next == long.MaxValue ? long.MaxValue : next + interval))
            {
                keptCells.Add(cell);
                kept.Add(values[i]);
            }
        }
        return ([.. keptCells], [.. kept]);
    }

    // True if a sample step of the list lies in [from, to].
    private static bool NeededBetween(List<int> steps, long from, long to)
    {
        int low = 0, high = steps.Count;
        while (low < high)
        {
            int mid = (low + high) >> 1;
            if (steps[mid] < from) low = mid + 1; else high = mid;
        }
        return low < steps.Count && steps[low] <= to;
    }

    // For each row of the grid, the steps at which the player is within the margin of the row (circular road).
    private static List<int>[] Visits(List<(int Step, float Station)> player, RoadGridLayout layout, float margin)
    {
        int rows = layout.StationCells;
        float rowMeters = layout.LengthMeters / rows;
        int span = (int)MathF.Ceiling(margin / rowMeters) + 1;
        List<int>[] visits = new List<int>[rows];
        for (int i = 0; i < rows; i++) visits[i] = [];
        foreach ((int step, float station) in player)
        {
            float wrapped = (station % layout.LengthMeters + layout.LengthMeters) % layout.LengthMeters;
            int center = Math.Min(rows - 1, (int)(wrapped / rowMeters));
            for (int d = -span; d <= span; d++)
            {
                int row = ((center + d) % rows + rows) % rows;
                List<int> list = visits[row];
                if (list.Count == 0 || list[^1] != step) list.Add(step);
            }
        }
        return visits;
    }
}
