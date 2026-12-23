namespace RacingGame.Physics;

using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

/// <summary>Circumferential profile of removed material, 64 bins per wheel, non-uniform part only (minimum brought back to 0).</summary>
public sealed partial class TireFlatSpotState
{
    public const int Bins = 64;
    private const float TwoPi = 2f * MathF.PI;
    private const double BinWidth = 2.0 * Math.PI / Bins;
    private const double InverseBinWidth = Bins / (2.0 * Math.PI);
    private readonly float[] _profileMeters = new float[4 * Bins];
    // Prefix sums of the centred profile (profile - mean), one extra entry per wheel; rebuilt lazily.
    private readonly float[] _cumulative = new float[4 * (Bins + 1)];
    private readonly bool[] _dirty = new bool[4];
    private readonly bool[] _active = new bool[4];
    private readonly double[] _meanCache = new double[4];
    // Depth added since the last normalisation (min subtraction, cap, lookup rebuild). A rolling wheel deposits ~1e-10 m per step:
    // normalising only past this tolerance (0.0001 mm) keeps the 64-bin passes off the hot path, with no visible effect on a flat spot.
    private const float NormalizeToleranceMeters = 1e-7f;
    private readonly float[] _pendingMeters = new float[4];

    public void Reset()
    {
        Array.Clear(_profileMeters);
        Array.Clear(_cumulative);
        Array.Clear(_dirty);
        Array.Clear(_active);
        Array.Clear(_meanCache);
        Array.Clear(_pendingMeters);
        ResetHeat();
    }

    // The lazily rebuilt prefix sums, the dirty flags and the mean cache are state too: a load must not change when they are rebuilt.
    internal void Save(ref StateWriter w)
    {
        w.WriteArray(_profileMeters); w.WriteArray(_cumulative); w.WriteArray(_dirty); w.WriteArray(_active);
        w.WriteArray(_meanCache); w.WriteArray(_pendingMeters);
        SaveHeat(ref w);
    }

    internal void Load(ref StateReader r)
    {
        r.ReadArray(_profileMeters); r.ReadArray(_cumulative); r.ReadArray(_dirty); r.ReadArray(_active);
        r.ReadArray(_meanCache); r.ReadArray(_pendingMeters);
        LoadHeat(ref r);
    }

    /// <summary>Deposits energyJ on the material interval [fromRad, toRad] widened by halfPatchRad on each side, shared in proportion to bin overlap.
    /// The energy is diluted by 2 × halfPatchRad / width, so a locked wheel digs the full depth and a rolling one a uniform (ignored) layer.
    /// referencePatchAreaM2 (0 = patchAreaM2) is the nominal footprint used for the area scaling.</summary>
    public void Deposit(int wheel, float fromRad, float toRad, float halfPatchRad, float energyJ,
        in TireModelSettings settings, float patchAreaM2, float referencePatchAreaM2 = 0f)
    {
        if ((uint)wheel >= 4) throw new ArgumentOutOfRangeException(nameof(wheel));
        if (!(energyJ > 0f) || !(settings.FlatSpotDepthMmPerMJ > 0f) || !(settings.FlatSpotMaxDepthMm > 0f) ||
            !(patchAreaM2 > 0f) || !(halfPatchRad > 0f)) return;
        if (toRad < fromRad) (fromRad, toRad) = (toRad, fromRad);
        double width = (double)toRad - fromRad + 2.0 * halfPatchRad;
        if (width >= 2.0 * Math.PI) return;
        float reference = referencePatchAreaM2 > 0f ? referencePatchAreaM2 : patchAreaM2;
        double depth = energyJ * (double)settings.FlatSpotDepthMmPerMJ * 1e-9 * (reference / patchAreaM2)
            * (2.0 * halfPatchRad / width);
        double lo = Wrap((double)fromRad - halfPatchRad);
        double hi = lo + width;
        int first = (int)(lo * InverseBinWidth);
        int last = (int)(hi * InverseBinWidth);
        int start = wheel * Bins;
        for (int b = first; b <= last; b++)
        {
            double binLo = b * BinWidth;
            double overlap = Math.Min(hi, binLo + BinWidth) - Math.Max(lo, binLo);
            if (overlap <= 0.0) continue;
            _profileMeters[start + (b >= Bins ? b - Bins : b)] += (float)(depth * overlap * InverseBinWidth);
        }
        _pendingMeters[wheel] += (float)depth;
        if (_active[wheel] && _pendingMeters[wheel] < NormalizeToleranceMeters) return;
        _pendingMeters[wheel] = 0f;
        float minimum = float.MaxValue;
        for (int i = 0; i < Bins; i++) minimum = MathF.Min(minimum, _profileMeters[start + i]);
        float cap = settings.FlatSpotMaxDepthMm * 1e-3f, deepest = 0f;
        for (int i = 0; i < Bins; i++)
        {
            float value = MathF.Min(_profileMeters[start + i] - minimum, cap);
            _profileMeters[start + i] = value;
            deepest = MathF.Max(deepest, value);
        }
        _depthCache[wheel] = deepest;
        _dirty[wheel] = true;
        _active[wheel] = true;
    }

    /// <summary>Mean radius deficit (m, ≥ 0 = smaller radius than average) over [fromRad − halfPatchRad, toRad + halfPatchRad]; 0 without flat spot.</summary>
    public float MeanDeficitMeters(int wheel, float fromRad, float toRad, float halfPatchRad)
    {
        if ((uint)wheel >= 4) throw new ArgumentOutOfRangeException(nameof(wheel));
        return (float)MeanDeficit(wheel, fromRad, toRad, halfPatchRad);
    }

    private double MeanDeficit(int wheel, double fromRad, double toRad, double halfPatchRad)
    {
        if (!_active[wheel]) return 0d;
        Rebuild(wheel);
        if (toRad < fromRad) (fromRad, toRad) = (toRad, fromRad);
        double length = toRad - fromRad + 2.0 * halfPatchRad;
        if (length >= 2.0 * Math.PI) return 0d;
        double lo = Wrap(fromRad - halfPatchRad);
        if (length < 1e-9) return Centered(wheel, (int)(lo * InverseBinWidth) % Bins);
        double hi = lo + length;
        double integral;
        if (hi <= 2.0 * Math.PI) integral = Antiderivative(wheel, hi) - Antiderivative(wheel, lo);
        else integral = Antiderivative(wheel, 2.0 * Math.PI) - Antiderivative(wheel, lo) + Antiderivative(wheel, hi - 2.0 * Math.PI);
        return integral / length;
    }

    /// <summary>Depth of the deepest flat spot (max − min of the profile), m.</summary>
    public float DepthMeters(int wheel)
    {
        if ((uint)wheel >= 4) throw new ArgumentOutOfRangeException(nameof(wheel));
        int start = wheel * Bins;
        float minimum = float.MaxValue, maximum = float.MinValue;
        for (int i = 0; i < Bins; i++)
        {
            minimum = MathF.Min(minimum, _profileMeters[start + i]);
            maximum = MathF.Max(maximum, _profileMeters[start + i]);
        }
        return maximum - minimum;
    }

    private double Mean(int wheel)
    {
        int start = wheel * Bins;
        double total = 0.0;
        for (int i = 0; i < Bins; i++) total += _profileMeters[start + i];
        return total / Bins;
    }

    private double Centered(int wheel, int bin) => _profileMeters[wheel * Bins + bin] - _meanCache[wheel];

    private void Rebuild(int wheel)
    {
        if (!_dirty[wheel]) return;
        double mean = _meanCache[wheel] = Mean(wheel);
        int start = wheel * Bins, cumulativeStart = wheel * (Bins + 1);
        double sum = 0.0;
        _cumulative[cumulativeStart] = 0f;
        for (int i = 0; i < Bins; i++)
        {
            sum += (_profileMeters[start + i] - mean) * BinWidth;
            _cumulative[cumulativeStart + i + 1] = (float)sum;
        }
        _dirty[wheel] = false;
    }

    // Integral of the centred profile from 0 to angle (0 ≤ angle ≤ 2π).
    private double Antiderivative(int wheel, double angle)
    {
        int bin = Math.Min((int)(angle * InverseBinWidth), Bins - 1);
        double fraction = angle - bin * BinWidth;
        double centred = _profileMeters[wheel * Bins + bin] - _meanCache[wheel];
        return _cumulative[wheel * (Bins + 1) + bin] + centred * fraction;
    }

    private static double Wrap(double angle)
    {
        const double turn = 2.0 * Math.PI;
        // Material angles are almost always within one turn of [0, 2π): avoid the slow floating-point remainder.
        if (angle >= 0.0 && angle < turn) return angle;
        if (angle >= turn && angle < 2.0 * turn) return angle - turn;
        if (angle < 0.0 && angle >= -turn) return angle + turn < turn ? angle + turn : 0.0;
        double wrapped = angle % turn;
        return wrapped < 0.0 ? wrapped + turn : wrapped;
    }
}
