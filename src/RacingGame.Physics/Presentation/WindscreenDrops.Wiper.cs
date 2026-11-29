using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Blade: bead by radial classes, centrifugal transport, deposit at the end of the stroke, striated residual film (contract blade).</summary>
public sealed partial class WindscreenDrops
{
    private const int BeadClasses = 16;
    private const float MinDepositVolume = 1.413717e-11f;
    private const float BeadGapMeters = 1e-3f;

    private WindscreenBladeGeometry[] _blades = Array.Empty<WindscreenBladeGeometry>();
    private float[] _bead = Array.Empty<float>();
    private int[] _dir = Array.Empty<int>();
    private float[] _lastAngle = Array.Empty<float>();
    private bool _bladeStarted;

    private void InitializeBlades(WindscreenGlass glass, int blades)
    {
        _blades = new WindscreenBladeGeometry[blades];
        for (int b = 0; b < blades; b++) _blades[b] = glass.Blades[b];
        _bead = new float[blades * BeadClasses];
        _dir = new int[blades];
        _lastAngle = new float[blades];
    }

    private void ResetBlades()
    {
        Array.Clear(_bead);
        Array.Clear(_dir);
        Array.Clear(_lastAngle);
        _bladeStarted = false;
    }

    internal ReadOnlySpan<float> BeadBins(int blade) =>
        (uint)blade < (uint)_dir.Length ? new ReadOnlySpan<float>(_bead, blade * BeadClasses, BeadClasses) : ReadOnlySpan<float>.Empty;

    public float BladeBeadVolume(int blade)
    {
        if ((uint)blade >= (uint)_dir.Length) return 0f;
        float sum = 0f;
        int o = blade * BeadClasses;
        for (int k = 0; k < BeadClasses; k++) sum += _bead[o + k];
        return sum;
    }

    /// <summary>Lip irregularities, frozen: S(r) in [0,4 ; 1,6].</summary>
    private static float Streak(float r) => 1f + .6f * MathF.Sin(2f * MathF.PI * r / .011f) * MathF.Sin(2f * MathF.PI * r / .037f);

    private static Vector2 Direction(in WindscreenBladeGeometry g, float phi)
    {
        (float s, float c) = MathF.SinCos(g.Sense * phi);
        return new Vector2(g.ZeroDirectionGlass.X * c - g.ZeroDirectionGlass.Y * s, g.ZeroDirectionGlass.X * s + g.ZeroDirectionGlass.Y * c);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private void StepBlades(float h)
    {
        for (int b = 0; b < _blades.Length; b++)
        {
            float phi1 = _angle[b];
            float phi0 = _bladeStarted ? _lastAngle[b] : phi1;
            _lastAngle[b] = phi1;
            StepBlade(b, phi0, phi1, h);
        }
        _bladeStarted = true;
    }

    private void StepBlade(int b, float phi0, float phi1, float h)
    {
        WindscreenBladeGeometry g = _blades[b];
        Vector2 pivot = g.PivotGlassMeters;
        float rIn = g.InnerRadiusMeters, rOut = g.OuterRadiusMeters;
        float dr = (rOut - rIn) / BeadClasses;
        int o = b * BeadClasses;
        int s = phi1 > phi0 ? 1 : phi1 < phi0 ? -1 : 0;
        if (s != 0)
        {
            float lo = MathF.Min(phi0, phi1), hi = MathF.Max(phi0, phi1);
            Vector2 dlo = Direction(g, lo), dhi = Direction(g, hi);
            float sense = g.Sense, r2In = rIn * rIn, r2Out = rOut * rOut;
            for (int i = _count - 1; i >= 0; i--)
            {
                float rx = _x[i] - pivot.X, ry = _y[i] - pivot.Y;
                float r2 = rx * rx + ry * ry;
                if (r2 < r2In || r2 > r2Out) continue;
                Vector2 rel = new(rx, ry);
                if (sense * Cross(dlo, rel) < 0f || sense * Cross(rel, dhi) < 0f) continue;
                int k = Math.Clamp((int)((MathF.Sqrt(r2) - rIn) / dr), 0, BeadClasses - 1);
                _bead[o + k] += _volume[i];
                int last = --_count;
                if (i != last)
                {
                    _x[i] = _x[last]; _y[i] = _y[last];
                    _vx[i] = _vx[last]; _vy[i] = _vy[last];
                    _volume[i] = _volume[last]; _radius[i] = _radius[last];
                    _pinned[i] = _pinned[last];
                }
            }
            SweepFilm(b, pivot, dlo, dhi, hi - lo, rIn, rOut, dr, sense);

            // The outermost class keeps its water: the blade pushes it to the end of the stroke, where it is deposited (deviation, see report).
            float omega = (phi1 - phi0) / h;
            float mobility = omega * omega * _specs.BeadMobilitySeconds * h / dr;
            for (int k = BeadClasses - 2; k >= 0; k--)
            {
                float volume = _bead[o + k];
                if (!(volume > 0f)) continue;
                float rk = rIn + (k + .5f) * dr;
                float m = volume * MathF.Min(1f, mobility * rk);
                if (!(m > 0f)) continue;
                _bead[o + k] -= m;
                _bead[o + k + 1] += m;
            }
        }

        int dir = _dir[b];
        if (dir != 0 && s != dir)
        {
            // A class too small to make a drop joins the largest class instead of drying in the film (deviation, see report).
            int big = 0;
            for (int k = 1; k < BeadClasses; k++) if (_bead[o + k] > _bead[o + big]) big = k;
            if (_bead[o + big] >= MinDepositVolume)
                for (int k = 0; k < BeadClasses; k++)
                {
                    float small = _bead[o + k];
                    if (k == big || !(small > 0f) || small >= MinDepositVolume) continue;
                    _bead[o + big] += small;
                    _bead[o + k] = 0f;
                }
            for (int k = 0; k < BeadClasses; k++)
            {
                float volume = _bead[o + k];
                if (!(volume > 0f)) continue;
                float rk = rIn + (k + .5f) * dr;
                float a = WindscreenDropPhysics.ContactRadiusMeters(volume, _specs.ContactAngleRad);
                float delta = (a + BeadGapMeters) / rk;
                _bead[o + k] = 0f;
                Deposit(pivot + rk * Direction(g, phi0 + dir * delta), volume);
            }
        }
        _dir[b] = s;
    }

    /// <summary>Film cells whose centre is in the swept sector: thickness brought down to the striated residual, excess into the bead.</summary>
    private void SweepFilm(int b, Vector2 pivot, Vector2 dlo, Vector2 dhi, float span, float rIn, float rOut, float dr, float sense)
    {
        WindscreenFilm film = _film;
        int nx = film.CellsX, ny = film.CellsY;
        float dx = _width / nx, dy = _height / ny;
        float minX, maxX, minY, maxY;
        if (span > .2f)
        {
            minX = pivot.X - rOut; maxX = pivot.X + rOut; minY = pivot.Y - rOut; maxY = pivot.Y + rOut;
        }
        else
        {
            Vector2 a = pivot + rIn * dlo, c = pivot + rOut * dlo, d = pivot + rIn * dhi, e = pivot + rOut * dhi;
            minX = MathF.Min(MathF.Min(a.X, c.X), MathF.Min(d.X, e.X)); maxX = MathF.Max(MathF.Max(a.X, c.X), MathF.Max(d.X, e.X));
            minY = MathF.Min(MathF.Min(a.Y, c.Y), MathF.Min(d.Y, e.Y)); maxY = MathF.Max(MathF.Max(a.Y, c.Y), MathF.Max(d.Y, e.Y));
        }
        int i0 = film.CellX(minX - dx), i1 = film.CellX(maxX + dx);
        int j0 = film.CellY(minY - dy), j1 = film.CellY(maxY + dy);
        float[] cells = film.Cells;
        float r2In = rIn * rIn, r2Out = rOut * rOut, area = film.CellArea, residual = _specs.WiperResidualMeters;
        int o = b * BeadClasses;
        for (int j = j0; j <= j1; j++)
        {
            float ry = (j + .5f) * dy - pivot.Y;
            int row = j * nx;
            for (int i = i0; i <= i1; i++)
            {
                float hc = cells[row + i];
                if (!(hc > 0f)) continue;
                float rx = (i + .5f) * dx - pivot.X;
                float r2 = rx * rx + ry * ry;
                if (r2 < r2In || r2 > r2Out) continue;
                Vector2 rel = new(rx, ry);
                if (sense * Cross(dlo, rel) < 0f || sense * Cross(rel, dhi) < 0f) continue;
                float r = MathF.Sqrt(r2);
                float res = residual * Streak(r);
                if (!(hc > res)) continue;
                int k = Math.Clamp((int)((r - rIn) / dr), 0, BeadClasses - 1);
                _bead[o + k] += (hc - res) * area;
                cells[row + i] = res;
            }
        }
    }

    /// <summary>Hands water back to the glass: a drop when large enough and the pool allows, else the film; outside the glass it is lost.</summary>
    private void Deposit(Vector2 p, float volume)
    {
        if (!(p.X >= 0f && p.X <= _width && p.Y >= 0f && p.Y <= _height)) { EdgeLostVolume += volume; return; }
        if (volume >= MinDepositVolume && _count < _x.Length) Add(p, volume);
        else _film.AddVolume(p.X, p.Y, volume);
    }
}
