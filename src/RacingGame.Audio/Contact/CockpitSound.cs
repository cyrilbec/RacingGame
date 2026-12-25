using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Audio;

/// <summary>
/// Habitacle : volume intérieur (m), et <paramref name="Open01"/>, 1 sans toit. La longueur et la largeur suivent l'empattement et la
/// voie de la voiture ; la hauteur est celle d'une GT (estimation).
/// </summary>
public sealed record CabinAcoustics(double LengthM, double WidthM, double HeightM, double Open01)
{
    public static CabinAcoustics From(in VehicleSpecs specs, double open01) =>
        new(Math.Clamp(.72 * specs.WheelbaseMeters, 1, 3), Math.Clamp(specs.FrontTrackMeters - .25, .6, 2), 1.02, Math.Clamp(open01, 0, 1));
}

/// <summary>
/// Les contacts entendus depuis la place du pilote. La coque arrête d'autant mieux un son qu'il est aigu et qu'elle est lourde (loi
/// de masse) ; le reste passe par les ouvertures. Dedans, le son rebondit entre les parois : quatre lignes à retard, longues comme
/// l'aller et retour d'une paroi à l'autre, en rendent les résonances et l'extinction. Chaque source arrive aux oreilles selon la
/// direction de la tête. Un seul thread, sans allocation.
/// </summary>
internal sealed class CockpitSound
{
    private const double AirImpedance = 412, SoundSpeed = SpatialSource.SoundSpeed;
    /// <summary>Part du son qui entre par les ouvertures et les joints d'une voiture fermée (estimation).</summary>
    private const double Leak = .2;
    /// <summary>Absorption moyenne d'une coque nue avec baquet et pilote (estimation).</summary>
    private const double Absorption = .25;
    private const int Lines = 4;

    private readonly int _rate, _mask, _center, _sources;
    private readonly double[] _ring;
    private readonly EarPair[] _ears;
    private readonly int[] _silent;
    private readonly double[] _level, _levelNow;
    private readonly double[][] _lines = new double[Lines][];
    private readonly int[] _lineAt = new int[Lines];
    private readonly double[] _keep = new double[Lines], _tone = new double[Lines], _out = new double[Lines];
    private readonly double _shellAlpha, _shell, _leak, _wet, _toneAlpha, _shade, _glide;
    private readonly Vector3 _low, _high;
    private readonly float _open;
    private double _shellLeft, _shellRight, _left, _right;
    private int _at;

    public CockpitSound(int rate, CabinAcoustics cabin, in PlateMaterial shell, int sources)
    {
        (_rate, _sources, _open) = (rate, sources, (float)cabin.Open01);
        _center = (int)Math.Ceiling(EarPair.MostLagSeconds * rate) + 1;
        int size = 1;
        while (size < 2 * _center + 2) size *= 2;
        (_mask, _ring, _ears, _silent) = (size - 1, new double[size * sources], new EarPair[sources], new int[sources]);
        Array.Fill(_silent, size);
        (_level, _levelNow) = (new double[sources], new double[sources]);
        Array.Fill(_level, 1);
        Array.Fill(_levelNow, 1);
        _shellAlpha = 1 - Math.Exp(-2 * AirImpedance / shell.SurfaceMass / rate);
        (_shell, _leak, _wet) = (1 - cabin.Open01, Leak + (1 - Leak) * cabin.Open01, .9 * (1 - cabin.Open01));
        _toneAlpha = 1 - Math.Exp(-2 * Math.PI * 4500 / rate);
        _shade = EarPair.ShadeAlpha(rate);
        _glide = 1 - Math.Exp(-1 / (.04 * rate));
        double l = cabin.LengthM, w = cabin.WidthM, h = cabin.HeightM;
        // Durée d'extinction de Sabine : volume sur surface absorbante.
        double seconds = .161 * l * w * h / (Absorption * 2 * (l * w + l * h + w * h));
        double[] trips = [2 * l, 2 * w, 2 * h, 2 * Math.Sqrt(l * l + w * w)];
        for (int i = 0; i < Lines; i++)
        {
            _lines[i] = new double[Math.Max(2, (int)(trips[i] / SoundSpeed * rate))];
            _keep[i] = Math.Pow(10, -3 * trips[i] / SoundSpeed / seconds);
        }
        _low = new((float)(-.5 * l - .1), (float)(-.5 * w), .1f);
        _high = new((float)(.5 * l - .1), (float)(.5 * w), (float)h);
        for (int i = 0; i < sources; i++) _ears[i].Aim(0, 1, false, 0, rate, true);
    }

    public void Clear()
    {
        Array.Clear(_ring);
        for (int i = 0; i < Lines; i++) Array.Clear(_lines[i]);
        for (int i = 0; i < _sources; i++) _ears[i].Clear();
        Array.Clear(_tone);
        Array.Fill(_silent, _mask + 1);
        (_shellLeft, _shellRight, _left, _right) = (0, 0, 0, 0);
    }

    /// <summary>
    /// Place une source pour la tête du pilote, dans le repère de la voiture. Le son d'une voiture fermée entre par la paroi la plus
    /// proche de la source, pas par l'endroit où il naît.
    /// </summary>
    public void Set(int index, Vector3 source, Vector3 head, Vector3 right, Vector3 facing, bool headphones, bool snap)
    {
        Vector3 wall = Vector3.Clamp(source, _low, _high), way = Vector3.Lerp(wall, source, _open) - Vector3.Clamp(head, _low, _high + new Vector3(0, 0, _open));
        float length = way.Length();
        // Le son est donné à un mètre : sans toit, il s'affaiblit jusqu'au pilote. Fermé, la part qui entre par la paroi le compte déjà.
        _level[index] = 1 / (1 + _open * Math.Max(0, length - 1));
        if (snap) _levelNow[index] = _level[index];
        way = length > 1e-3f ? way / length : facing;
        _ears[index].Aim(Vector3.Dot(way, right), Vector3.Dot(way, facing), headphones, .1 / SoundSpeed * _rate, _rate, snap);
    }

    /// <summary>Un échantillon d'une source, avant <see cref="Step"/>.</summary>
    public void Add(int index, double x)
    {
        if (x != 0) _silent[index] = 0;
        else if (_silent[index] > _mask) return;
        else _silent[index]++;
        int line = index * (_mask + 1);
        _levelNow[index] += (_level[index] - _levelNow[index]) * _glide;
        _ring[line + _at] = x * _levelNow[index];
        ref EarPair ears = ref _ears[index];
        ears.Glide(_glide);
        double left = Read(line, _center + ears.Lag), right = Read(line, _center - ears.Lag);
        ears.Hear(ref left, ref right, _shade);
        _left += left;
        _right += right;
    }

    /// <summary>Ajoute les échos des murs, déjà répartis sur les deux oreilles, puis rend ce que le pilote entend.</summary>
    public void Step(double echoLeft, double echoRight, out double left, out double right)
    {
        double l = _left + echoLeft, r = _right + echoRight;
        (_left, _right, _at) = (0, 0, (_at + 1) & _mask);
        _shellLeft += (l - _shellLeft) * _shellAlpha + 1e-20;
        _shellRight += (r - _shellRight) * _shellAlpha + 1e-20;
        l = _shell * _shellLeft + _leak * l;
        r = _shell * _shellRight + _leak * r;
        double sum = 0;
        for (int i = 0; i < Lines; i++) sum += _out[i] = _lines[i][_lineAt[i]];
        for (int i = 0; i < Lines; i++)
        {
            // Matrice de Householder : l'énergie se mélange sans croître ; les parois éteignent d'abord l'aigu.
            _tone[i] += (_out[i] - .5 * sum - _tone[i]) * _toneAlpha;
            _lines[i][_lineAt[i]] = .5 * (i % 2 == 0 ? l : r) + _keep[i] * _tone[i] + 1e-20;
            if (++_lineAt[i] == _lines[i].Length) _lineAt[i] = 0;
        }
        left = l + _wet * .5 * (_out[0] + _out[1] + _out[2] + _out[3]);
        right = r + _wet * .5 * (_out[0] - _out[1] + _out[2] - _out[3]);
    }

    private double Read(int line, double delay)
    {
        int whole = (int)delay;
        double f = delay - whole;
        return _ring[line + ((_at - whole) & _mask)] * (1 - f) + _ring[line + ((_at - whole - 1) & _mask)] * f;
    }
}
