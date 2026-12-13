using System.Numerics;

namespace RacingGame.Session;

/// <summary>
/// Broad phase of the mobile world: uniform 2D grid over the initial poses (CSR layout, built once) plus a
/// sorted list of every body woken since the last <see cref="Reset"/>. A body never woken has not moved, so its
/// initial cell is exact; a body woken once stays a candidate until the next reset, whatever its later sleep.
/// The candidates are processed in increasing index, which reproduces the contacts of the full loop in the same order.
/// </summary>
internal sealed partial class MobileObjectWorld
{
    private const float CellMeters = 8f;
    private const int MaxCells = 1 << 22;
    private const float QueryMarginMeters = .05f;

    /// <summary>Internal switch of the headless fingerprint scenario: false runs the full loops.</summary>
    internal bool UseGrid { get; set; } = true;

    private int[] _cellStart = [0];
    private int[] _cellBodies = [];
    private int[] _stamp = [];
    private int[] _candidates = [];
    private int[] _moved = [];
    private bool[] _isMoved = [];
    private Vector3[] _initialPosition = [];
    private int _movedCount, _stampValue, _gridWidth, _gridHeight;
    private double _gridMinX, _gridMinY, _cellSize = CellMeters;

    private void AllocateGridStorage()
    {
        int n = _bodies.Length;
        _stamp = new int[n];
        _candidates = new int[n];
        _moved = new int[n];
        _isMoved = new bool[n];
        _initialPosition = new Vector3[n];
    }

    private void ClearMoved()
    {
        Array.Clear(_isMoved);
        _movedCount = 0;
    }

    /// <summary>Called on every wake or displacement of a body, in sorted insertion without allocation.</summary>
    private void MarkMoved(int i)
    {
        if (_isMoved[i]) return;
        _isMoved[i] = true;
        int p = _movedCount++;
        while (p > 0 && _moved[p - 1] > i) { _moved[p] = _moved[p - 1]; p--; }
        _moved[p] = i;
    }

    private void BuildGrid()
    {
        int n = _bodies.Length;
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = States[i].PositionMeters;
            _initialPosition[i] = p;
            if (_bodies[i].Parent >= 0) continue; // pieces join the moved list when they separate
            float r = _bodies[i].Half.Length();
            minX = Math.Min(minX, p.X - r); maxX = Math.Max(maxX, p.X + r);
            minY = Math.Min(minY, p.Y - r); maxY = Math.Max(maxY, p.Y + r);
        }
        if (!double.IsFinite(minX + maxX + minY + maxY)) { _gridWidth = _gridHeight = 0; _cellStart = [0]; _cellBodies = []; return; }

        double cell = CellMeters;
        int width, height;
        while (true)
        {
            width = (int)Math.Floor((maxX - minX) / cell) + 1;
            height = (int)Math.Floor((maxY - minY) / cell) + 1;
            if ((long)width * height <= MaxCells) break;
            cell *= 2;
        }
        _gridMinX = minX; _gridMinY = minY; _cellSize = cell; _gridWidth = width; _gridHeight = height;

        int[] start = new int[width * height + 1];
        for (int i = 0; i < n; i++)
        {
            if (_bodies[i].Parent >= 0 || !CellRange(_initialPosition[i], _bodies[i].Half.Length(), out int x0, out int x1, out int y0, out int y1)) continue;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) start[y * width + x + 1]++;
        }
        for (int c = 0; c < width * height; c++) start[c + 1] += start[c];
        int[] bodies = new int[start[^1]];
        int[] fill = (int[])start.Clone();
        for (int i = 0; i < n; i++) // ascending index: each cell lists its bodies in increasing order
        {
            if (_bodies[i].Parent >= 0 || !CellRange(_initialPosition[i], _bodies[i].Half.Length(), out int x0, out int x1, out int y0, out int y1)) continue;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) bodies[fill[y * width + x]++] = i;
        }
        _cellStart = start;
        _cellBodies = bodies;
    }

    private bool CellRange(Vector3 center, float radius, out int x0, out int x1, out int y0, out int y1)
    {
        x0 = x1 = y0 = y1 = 0;
        double lowX = Math.Floor((center.X - radius - _gridMinX) / _cellSize), highX = Math.Floor((center.X + radius - _gridMinX) / _cellSize);
        double lowY = Math.Floor((center.Y - radius - _gridMinY) / _cellSize), highY = Math.Floor((center.Y + radius - _gridMinY) / _cellSize);
        if (!double.IsFinite(lowX + highX + lowY + highY) || highX < 0 || lowX >= _gridWidth || highY < 0 || lowY >= _gridHeight) return false;
        x0 = (int)Math.Max(lowX, 0); x1 = (int)Math.Min(highX, _gridWidth - 1);
        y0 = (int)Math.Max(lowY, 0); y1 = (int)Math.Min(highY, _gridHeight - 1);
        return true;
    }

    /// <summary>Bodies of the cells touched by the swept car sphere, then the moved bodies, once each, in increasing index.</summary>
    private int CollectCarCandidates(Vector3 center, float radius)
    {
        if (++_stampValue == int.MaxValue) { Array.Clear(_stamp); _stampValue = 1; }
        int count = 0;
        if (CellRange(center, radius, out int x0, out int x1, out int y0, out int y1))
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int cell = y * _gridWidth + x;
                    for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                    {
                        int b = _cellBodies[k];
                        if (_stamp[b] == _stampValue) continue;
                        _stamp[b] = _stampValue;
                        _candidates[count++] = b;
                    }
                }
        for (int m = 0; m < _movedCount; m++)
        {
            int b = _moved[m];
            if (_stamp[b] == _stampValue) continue;
            _stamp[b] = _stampValue;
            _candidates[count++] = b;
        }
        _candidates.AsSpan(0, count).Sort();
        return count;
    }

    /// <summary>First moved body with an index of at least <paramref name="from"/>, or -1. Reads the live list.</summary>
    private int NextMoved(int from)
    {
        int low = 0, high = _movedCount;
        while (low < high)
        {
            int mid = (low + high) >> 1;
            if (_moved[mid] < from) low = mid + 1; else high = mid;
        }
        return low < _movedCount ? _moved[low] : -1;
    }

    /// <summary>
    /// Same pairs in the same order as the full double loop: a body never woken is asleep, so against an unmoved
    /// first body only the moved bodies can form a pair. The moved list is re-read at each step because a contact can grow it.
    /// </summary>
    private void ContactPairsWithMoved()
    {
        for (int i = 0; i < States.Length; i++)
        {
            if (!States[i].Active) continue;
            int next = i + 1;
            while (true)
            {
                int j = _isMoved[i] ? (next < States.Length ? next : -1) : NextMoved(next);
                if (j < 0) break;
                next = j + 1;
                if (States[j].Active && !(States[i].Sleeping && States[j].Sleeping)) ContactPair(i, j);
            }
        }
    }

    /// <summary>After a snapshot load, every body that left its rest state or its initial place becomes a candidate again.</summary>
    private void RebuildMoved()
    {
        ClearMoved();
        for (int i = 0; i < States.Length; i++)
        {
            ref var s = ref States[i];
            if (s.Active && (!s.Sleeping || _bodies[i].Parent >= 0) || s.Broken || s.PositionMeters != _initialPosition[i]
                || s.VelocityMps != default || s.AngularVelocityRadPerSec != default)
                MarkMoved(i);
        }
    }
}
