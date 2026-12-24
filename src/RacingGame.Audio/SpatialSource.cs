using System.Numerics;

namespace RacingGame.Audio;

/// <summary>Chemin du son entre une source et l'auditeur : longueur (m), niveau, côté (-1 à gauche) et part d'aigus gardée, de 0 à 1.</summary>
public readonly record struct SoundPath(float DistanceMeters, float Gain, float Pan, float Bright01);

/// <summary>Murs de part et d'autre de la voiture et toit au-dessus : distance (m) et force de l'écho, de 0 (rien) à 1.</summary>
public readonly record struct AudioSurroundings(float LeftMeters, float Left01, float RightMeters, float Right01, float RoofMeters, float Roof01);

/// <summary>Géométrie du son d'une source : trajet direct selon l'angle d'écoute, puis image de la source derrière chaque mur.</summary>
public static class SpatialModel
{
    public const int Paths = 4;
    private const float NearMeters = 7f, WallLoss = .75f;

    /// <summary>Trajet direct. <paramref name="directivity"/> assourdit la source quand l'auditeur est devant elle (échappement).</summary>
    public static SoundPath Direct(Vector3 source, Vector3 listener, Vector3 right, Vector3 forward, float directivity)
    {
        Vector3 to = listener - source;
        float distance = to.Length();
        if (!float.IsFinite(distance)) return default;
        // Devant la voiture, la caisse cache la sortie : moins fort et surtout moins aigu.
        float ahead = distance > .1f ? Math.Clamp(.5f + .5f * Vector3.Dot(to / distance, forward), 0f, 1f) : 0f;
        float hidden = Math.Clamp(directivity, 0f, 1f) * ahead * ahead;
        return new SoundPath(distance, Spread(distance) * (1f - .5f * hidden), Pan(source, listener, right), 1f - .85f * hidden);
    }

    /// <summary>Remplit les trajets : direct, mur de gauche, mur de droite, toit.</summary>
    public static void Fill(Span<SoundPath> paths, Vector3 source, Vector3 car, Vector3 listener, Vector3 right, Vector3 forward,
        in AudioSurroundings walls, float directivity, float echo)
    {
        paths[0] = Direct(source, listener, right, forward, directivity);
        Vector3 side = new(-forward.Y, forward.X, 0f);
        float length = side.Length();
        side = length > 1e-3f ? side / length : Vector3.UnitY;
        paths[1] = Image(source, side, walls.LeftMeters - Vector3.Dot(source - car, side), walls.Left01, listener, right, echo);
        paths[2] = Image(source, -side, walls.RightMeters + Vector3.Dot(source - car, side), walls.Right01, listener, right, echo);
        paths[3] = Image(source, Vector3.UnitZ, walls.RoofMeters - (source.Z - car.Z), walls.Roof01, listener, right, echo);
    }

    /// <summary>Le mur renvoie le son comme une source placée de l'autre côté, à la même distance.</summary>
    private static SoundPath Image(Vector3 source, Vector3 normal, float wallMeters, float strength, Vector3 listener, Vector3 right, float echo)
    {
        if (!(strength > 0f) || !(wallMeters > 0f)) return default;
        Vector3 image = source + normal * (2f * wallMeters);
        float distance = Vector3.Distance(image, listener);
        return float.IsFinite(distance)
            ? new SoundPath(distance, Spread(distance) * strength * echo * WallLoss, Pan(image, listener, right), .55f) : default;
    }

    private static float Spread(float distance) => NearMeters / (NearMeters + Math.Max(0f, distance - NearMeters));

    private static float Pan(Vector3 source, Vector3 listener, Vector3 right)
    {
        Vector3 to = source - listener;
        float length = to.Length();
        return length > 1e-3f && float.IsFinite(length) ? Math.Clamp(Vector3.Dot(to / length, right), -1f, 1f) : 0f;
    }
}

/// <summary>
/// Source placée : chaque trajet lit la même ligne à retard à sa propre distance. La variation du retard produit l'effet Doppler,
/// l'écart entre le trajet direct et un mur proche le passage « en peigne » le long d'un muret. <see cref="Set"/> vient du thread
/// principal (<c>Volatile</c>), <see cref="Next"/> du seul thread de rendu ; sans verrou ni allocation.
/// </summary>
public sealed class SpatialSource
{
    public const double SoundSpeed = 343, MaxDistanceMeters = 300;
    private const double SnapMeters = 12;
    private readonly int _rate;
    private readonly float[] _line, _sideLine;
    private readonly int[] _distance, _gain, _pan, _bright;
    private readonly double[] _step, _delay, _level, _tone, _side;
    private readonly double _delayAlpha, _levelAlpha;
    private int _write, _snap = 1;

    public SpatialSource(int rate, int paths = SpatialModel.Paths)
    {
        _rate = rate;
        _line = new float[(int)(MaxDistanceMeters / SoundSpeed * rate) + 8];
        _sideLine = new float[_line.Length];
        (_distance, _gain, _pan, _bright) = (new int[paths], new int[paths], new int[paths], new int[paths]);
        (_step, _delay, _level, _tone, _side) = (new double[paths], new double[paths], new double[paths], new double[paths], new double[paths]);
        _delayAlpha = 1 - Math.Exp(-1 / (.03 * rate));
        _levelAlpha = 1 - Math.Exp(-1 / (.04 * rate));
    }

    public void Set(int path, in SoundPath p)
    {
        Write(ref _distance[path], Math.Clamp(Finite(p.DistanceMeters), 0f, (float)MaxDistanceMeters));
        Write(ref _gain[path], Math.Clamp(Finite(p.Gain), 0f, 2f));
        Write(ref _pan[path], Math.Clamp(Finite(p.Pan), -1f, 1f));
        Write(ref _bright[path], Math.Clamp(Finite(p.Bright01), 0f, 1f));
    }

    public void Clear()
    {
        Array.Clear(_line);
        Array.Clear(_sideLine);
        Array.Clear(_tone);
        _snap = 1;
    }

    /// <summary>
    /// Un échantillon : <paramref name="x"/> et sa demi-différence <paramref name="side"/> entrent, le son entendu sort.
    /// <paramref name="direct"/> et <paramref name="echoes"/> dosent les deux familles de trajets (habitacle).
    /// </summary>
    public void Next(double x, double side, double direct, double echoes, out double left, out double right)
    {
        _line[_write] = (float)x;
        _sideLine[_write] = (float)side;
        left = right = 0;
        bool snap = _snap == 1;
        _snap = 0;
        for (int p = 0; p < _delay.Length; p++)
        {
            double distance = Read(ref _distance[p]), wanted = distance / SoundSpeed * _rate, gain = Read(ref _gain[p]);
            _level[p] += (gain - _level[p]) * _levelAlpha;
            // Un saut (caméra, mur qui apparaît) recale sans glissando ; sinon deux filtres lissent les pas de l'image.
            if (snap || Math.Abs(wanted - _step[p]) > SnapMeters / SoundSpeed * _rate) _step[p] = _delay[p] = wanted;
            _step[p] += (wanted - _step[p]) * _delayAlpha;
            _delay[p] += (_step[p] - _delay[p]) * _delayAlpha;
            double mix = p == 0 ? direct : echoes;
            if (_level[p] * mix < 1e-5) continue;

            double at = _write - _delay[p] + _line.Length;
            int i = (int)at;
            double f = at - i;
            int a = i % _line.Length, b = (i + 1) % _line.Length;
            double heard = _line[a] * (1 - f) + _line[b] * f;
            // L'air, puis la caisse ou le mur, éteignent les aigus.
            double air = 21 / (21 + Math.Max(0, distance - 7)), bright = Read(ref _bright[p]);
            _tone[p] += air * (bright * bright * .9 + .1 * bright + .04 * (1 - bright)) * (heard - _tone[p]);
            double y = _tone[p] * _level[p] * mix, pan = Read(ref _pan[p]) * .6;
            double wide = 0;
            if (p == 0)
            {
                // Les deux sorties se séparent de près ; au loin elles ne font plus qu'un point.
                wide = (_sideLine[a] * (1 - f) + _sideLine[b] * f) * _level[p] * _level[p] * mix * bright;
            }
            left += y * (1 - Math.Max(0, pan)) + wide;
            right += y * (1 + Math.Min(0, pan)) - wide;
        }
        _write = (_write + 1) % _line.Length;
    }

    private static void Write(ref int slot, float value) => Volatile.Write(ref slot, BitConverter.SingleToInt32Bits(value));
    private static float Read(ref int slot) => BitConverter.Int32BitsToSingle(Volatile.Read(ref slot));
    private static float Finite(float x) => float.IsFinite(x) ? x : 0f;
}
