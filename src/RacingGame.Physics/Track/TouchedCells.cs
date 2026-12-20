namespace RacingGame.Physics.Track;

/// <summary>
/// Cells of a grid written by a replay, without duplicates, in the order of their first write. The marks and the list are allocated once;
/// a cell beyond the capacity is counted in <see cref="Overflow"/> and left out.
/// </summary>
public sealed class TouchedCells
{
    private readonly byte[] _marks;
    private readonly int[] _cells;

    public TouchedCells(int cellCount, int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _marks = new byte[cellCount];
        _cells = new int[Math.Min(capacity, cellCount)];
    }

    public int Capacity => _cells.Length;

    public int Count { get; private set; }

    /// <summary>Cells that did not fit since construction.</summary>
    public long Overflow { get; private set; }

    public ReadOnlySpan<int> Cells => _cells.AsSpan(0, Count);

    public void Mark(int cell)
    {
        if ((uint)cell >= (uint)_marks.Length || _marks[cell] != 0) return;
        if (Count >= _cells.Length) { Overflow++; return; }
        _marks[cell] = 1;
        _cells[Count++] = cell;
    }

    /// <summary>Marks the cells <paramref name="first"/> to <paramref name="last"/> included.</summary>
    public void MarkRange(int first, int last)
    {
        for (int cell = first; cell <= last; cell++) Mark(cell);
    }

    public void Clear()
    {
        for (int i = 0; i < Count; i++) _marks[_cells[i]] = 0;
        Count = 0;
    }
}
