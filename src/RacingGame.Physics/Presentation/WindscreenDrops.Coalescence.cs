namespace RacingGame.Physics.Presentation;

public sealed partial class WindscreenDrops
{
    private const int MaxCoalescencePasses = 4;

    private int _gridX, _gridY;
    private int[] _gridCell = [];   // cell of each drop at insertion; the table is all -1 between two passes sets
    private float _minCell;
    private int[] _touched = [], _touchedNext = [];
    private float[] _checkedX = [], _checkedY = [], _checkedRadius = [];   // state when the drop was last tested; unchanged pairs cannot newly overlap
    private int _touchedCount;
    private float _gridInverseCell;
    private int[] _gridHead = [];
    private int[] _gridNext = [];

    private void InitializeCoalescenceGrid(int capacity)
    {
        // Finest cell (4 mm) sizes the table; each pass uses c = 2 * largest live radius (>= 4 mm, <= 2 * max), so the 3 x 3 cells still cover every contact.
        _minCell = MathF.Min(.004f, 2f * _specs.MaxContactRadiusMeters);
        if (!(_minCell > 0f) || !float.IsFinite(_minCell)) _minCell = .004f;
        _gridHead = new int[((int)MathF.Ceiling(_width / _minCell) + 1) * ((int)MathF.Ceiling(_height / _minCell) + 1)];
        _gridNext = new int[capacity];
        _gridCell = new int[capacity];
        Array.Fill(_gridHead, -1);
        _checkedX = new float[capacity]; _checkedY = new float[capacity]; _checkedRadius = new float[capacity];
        ClearChecked();
        _touched = new int[capacity];
        _touchedNext = new int[capacity];
    }

    /// <summary>Merges overlapping drops (volume-weighted), hash grid, up to 4 passes, then compaction.</summary>
    private void StepCoalescence()
    {
        if (_count < 2) return;
        _touchedCount = 0;
        bool merged = MergePass();
        // Next passes only revisit the drops that grew, in the grid of the first pass (positions and radii are current).
        if (merged)
            for (int pass = 1; pass < MaxCoalescencePasses && _touchedCount > 0; pass++) RevisitTouched();
        for (int i = 0; i < _count; i++) _gridHead[_gridCell[i]] = -1;   // cheaper than clearing the whole table
        if (merged) CompactDead();
        for (int i = 0; i < _count; i++) { _checkedX[i] = _x[i]; _checkedY[i] = _y[i]; _checkedRadius[i] = _radius[i]; }
    }

    private void ClearChecked()
    {
        Array.Fill(_checkedX, float.NaN); Array.Fill(_checkedY, float.NaN); Array.Fill(_checkedRadius, float.NaN);
    }

    private int CellX(float x) => Math.Clamp((int)(x * _gridInverseCell), 0, _gridX - 1);
    private int CellY(float y) => Math.Clamp((int)(y * _gridInverseCell), 0, _gridY - 1);

    private bool MergePass()
    {
        float largest = 0f;
        for (int i = 0; i < _count; i++) if (_volume[i] > 0f && _radius[i] > largest) largest = _radius[i];
        float cell = MathF.Max(_minCell, 2f * largest);
        _gridInverseCell = 1f / cell;
        _gridX = Math.Max(1, (int)MathF.Ceiling(_width / cell));
        _gridY = Math.Max(1, (int)MathF.Ceiling(_height / cell));
        for (int i = 0; i < _count; i++)
        {
            if (_volume[i] <= 0f) { _gridCell[i] = 0; continue; }
            int c = CellY(_y[i]) * _gridX + CellX(_x[i]);
            _gridCell[i] = c;
            _gridNext[i] = _gridHead[c];
            _gridHead[c] = i;
        }
        bool merged = false;
        for (int i = 0; i < _count; i++)
        {
            if (_volume[i] <= 0f) continue;
            int cx = CellX(_x[i]), cy = CellY(_y[i]);
            if (_x[i] == _checkedX[i] && _y[i] == _checkedY[i] && _radius[i] == _checkedRadius[i]) continue;
            int x0 = Math.Max(0, cx - 1), x1 = Math.Min(_gridX - 1, cx + 1);
            int y0 = Math.Max(0, cy - 1), y1 = Math.Min(_gridY - 1, cy + 1);
            for (int gy = y0; gy <= y1 && _volume[i] > 0f; gy++)
            for (int gx = x0; gx <= x1 && _volume[i] > 0f; gx++)
            {
                for (int j = _gridHead[gy * _gridX + gx]; j >= 0; j = _gridNext[j])
                {
                    if (j == i || _volume[j] <= 0f) continue;
                    float dx = _x[i] - _x[j], dy = _y[i] - _y[j];
                    float reach = _radius[i] + _radius[j];
                    if (dx * dx + dy * dy >= reach * reach) continue;
                    merged = true;
                    if (j > i) { MergeInto(i, j); _touched[_touchedCount++] = i; }
                    else { MergeInto(j, i); _touched[_touchedCount++] = j; break; }
                }
            }
        }
        return merged;
    }

    private void RevisitTouched()
    {
        int[] list = _touched;
        int n = _touchedCount, next = 0;
        for (int q = 0; q < n; q++)
        {
            int t = list[q];
            if (_volume[t] <= 0f) continue;
            int cx = CellX(_x[t]), cy = CellY(_y[t]);
            int x0 = Math.Max(0, cx - 1), x1 = Math.Min(_gridX - 1, cx + 1);
            int y0 = Math.Max(0, cy - 1), y1 = Math.Min(_gridY - 1, cy + 1);
            for (int gy = y0; gy <= y1 && _volume[t] > 0f; gy++)
            for (int gx = x0; gx <= x1 && _volume[t] > 0f; gx++)
            {
                for (int j = _gridHead[gy * _gridX + gx]; j >= 0; j = _gridNext[j])
                {
                    if (_volume[j] <= 0f || j == t) continue;
                    float dx = _x[t] - _x[j], dy = _y[t] - _y[j];
                    float reach = _radius[t] + _radius[j];
                    if (dx * dx + dy * dy >= reach * reach) continue;
                    if (j > t) { MergeInto(t, j); _touchedNext[next++] = t; }
                    else { MergeInto(j, t); _touchedNext[next++] = j; break; }
                }
            }
        }
        (_touched, _touchedNext) = (_touchedNext, _touched);
        _touchedCount = next;
    }

    private void MergeInto(int i, int j)
    {
        float vi = _volume[i], vj = _volume[j], v = vi + vj;
        float inv = 1f / v;
        _x[i] = (vi * _x[i] + vj * _x[j]) * inv;
        _y[i] = (vi * _y[i] + vj * _y[j]) * inv;
        _vx[i] = (vi * _vx[i] + vj * _vx[j]) * inv;
        _vy[i] = (vi * _vy[i] + vj * _vy[j]) * inv;
        _pinned[i] = _pinned[i] && _pinned[j];
        _volume[j] = 0f;
        _volume[i] = v;
        float a = WindscreenDropPhysics.ContactRadiusMeters(v, _specs.ContactAngleRad);
        float aMax = _specs.MaxContactRadiusMeters;
        if (a > aMax)
        {
            float capped = WindscreenDropPhysics.CapFactor(_specs.ContactAngleRad) * aMax * aMax * aMax;
            _film.AddVolume(_x[i], _y[i], v - capped);
            _volume[i] = capped;
            a = aMax;
        }
        _radius[i] = a;
    }

    /// <summary>Removes merged drops (volume 0); the last live drop takes the slot.</summary>
    private void CompactDead()
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_volume[i] > 0f) continue;
            int last = --_count;
            if (i == last) continue;
            _x[i] = _x[last]; _y[i] = _y[last];
            _vx[i] = _vx[last]; _vy[i] = _vy[last];
            _volume[i] = _volume[last]; _radius[i] = _radius[last];
            _pinned[i] = _pinned[last];
        }
    }
}
