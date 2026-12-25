using System.Numerics;

namespace RacingGame.Audio;

/// <summary>Chemin du son entre une source et l'auditeur : longueur (m), niveau, côté (-1 à gauche) et part d'aigus gardée, de 0 à 1.</summary>
public readonly record struct SoundPath(float DistanceMeters, float Gain, float Pan, float Bright01)
{
    /// <summary>De 1 (devant l'auditeur) à -1 (derrière) ; 0 : inconnu. Ne sert qu'au casque.</summary>
    public float Front { get; init; }
}

/// <summary>Murs de part et d'autre de la voiture et toit au-dessus : distance (m) et force de l'écho, de 0 (rien) à 1.</summary>
public readonly record struct AudioSurroundings(float LeftMeters, float Left01, float RightMeters, float Right01, float RoofMeters, float Roof01);

/// <summary>Géométrie du son d'une source : trajet direct selon l'angle d'écoute, puis image de la source derrière chaque mur.</summary>
public static class SpatialModel
{
    public const int Paths = 4;
    private const float NearMeters = 7f, WallLoss = .75f;

    /// <summary>Niveau d'une source ponctuelle selon sa distance : 1 jusqu'à <c>MinDistanceMeters</c> du profil, nul à <c>MaxDistanceMeters</c>.</summary>
    public static float DistanceGain(Vector3 source, Vector3 listener, AudioProfile profile)
    {
        float distance = (source - listener).Length();
        if (!float.IsFinite(distance)) return 0f;
        float min = Math.Max(0.1f, FiniteClamp(profile.MinDistanceMeters, 0.1f, 100f));
        float max = Math.Max(min + 0.1f, FiniteClamp(profile.MaxDistanceMeters, min + 0.1f, 10000f));
        if (distance >= max) return 0f;
        return distance <= min ? 1f : min / distance * Math.Clamp((max - distance) / (max - min), 0f, 1f);
    }

    private static float FiniteClamp(float value, float min, float max) => float.IsFinite(value) ? Math.Clamp(value, min, max) : min;

    /// <summary>
    /// Trajet direct. <paramref name="directivity"/> assourdit la source quand l'auditeur est devant elle (échappement).
    /// <paramref name="facing"/> : direction du regard, pour l'écoute au casque.
    /// </summary>
    public static SoundPath Direct(Vector3 source, Vector3 listener, Vector3 right, Vector3 forward, float directivity, Vector3 facing = default)
    {
        Vector3 to = listener - source;
        float distance = to.Length();
        if (!float.IsFinite(distance)) return default;
        // Devant la voiture, la caisse cache la sortie : moins fort et surtout moins aigu.
        float ahead = distance > .1f ? Math.Clamp(.5f + .5f * Vector3.Dot(to / distance, forward), 0f, 1f) : 0f;
        float hidden = Math.Clamp(directivity, 0f, 1f) * ahead * ahead;
        return new SoundPath(distance, Spread(distance) * (1f - .5f * hidden), Pan(source, listener, right), 1f - .85f * hidden) { Front = Pan(source, listener, facing) };
    }

    /// <summary>Remplit les trajets : direct, mur de gauche, mur de droite, toit.</summary>
    public static void Fill(Span<SoundPath> paths, Vector3 source, Vector3 car, Vector3 listener, Vector3 right, Vector3 forward,
        in AudioSurroundings walls, float directivity, float echo, Vector3 facing = default)
    {
        paths[0] = Direct(source, listener, right, forward, directivity, facing);
        Vector3 side = new(-forward.Y, forward.X, 0f);
        float length = side.Length();
        side = length > 1e-3f ? side / length : Vector3.UnitY;
        paths[1] = Image(source, side, walls.LeftMeters - Vector3.Dot(source - car, side), walls.Left01, listener, right, echo, facing);
        paths[2] = Image(source, -side, walls.RightMeters + Vector3.Dot(source - car, side), walls.Right01, listener, right, echo, facing);
        paths[3] = Image(source, Vector3.UnitZ, walls.RoofMeters - (source.Z - car.Z), walls.Roof01, listener, right, echo, facing);
    }

    /// <summary>Le mur renvoie le son comme une source placée de l'autre côté, à la même distance.</summary>
    private static SoundPath Image(Vector3 source, Vector3 normal, float wallMeters, float strength, Vector3 listener, Vector3 right, float echo, Vector3 facing)
    {
        if (!(strength > 0f) || !(wallMeters > 0f)) return default;
        Vector3 image = source + normal * (2f * wallMeters);
        float distance = Vector3.Distance(image, listener);
        return float.IsFinite(distance)
            ? new SoundPath(distance, Spread(distance) * strength * echo * WallLoss, Pan(image, listener, right), .55f) { Front = Pan(image, listener, facing) } : default;
    }

    private static float Spread(float distance) => NearMeters / (NearMeters + Math.Max(0f, distance - NearMeters));

    /// <summary>Côté d'une source vue de l'auditeur, de -1 (gauche) à 1.</summary>
    public static float Pan(Vector3 source, Vector3 listener, Vector3 right)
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
    private readonly double _delayAlpha, _levelAlpha, _earDelay, _shade;
    private readonly double[] _farTone;
    private readonly EarPair[] _ears;
    private readonly int[] _front;
    private int _write, _snap = 1, _tick, _headphones;

    /// <param name="earsMeters">
    /// Écart entre deux points d'écoute : un son de côté arrive à l'un avant l'autre, et la source, ponctuelle, n'a pas de
    /// demi-différence. Nul : les deux voies ne diffèrent que par leur niveau.
    /// </param>
    public SpatialSource(int rate, int paths = SpatialModel.Paths, double earsMeters = 0)
    {
        _rate = rate;
        _earDelay = .5 * Math.Clamp(earsMeters, 0, 1) / SoundSpeed * rate;
        _line = new float[(int)((MaxDistanceMeters / SoundSpeed + EarPair.MostLagSeconds) * rate + _earDelay) + 8];
        _sideLine = _earDelay > 0 ? [] : new float[_line.Length];
        (_farTone, _ears, _front, _shade) = (new double[paths], new EarPair[paths], new int[paths], EarPair.ShadeAlpha(rate));
        (_distance, _gain, _pan, _bright) = (new int[paths], new int[paths], new int[paths], new int[paths]);
        (_step, _delay, _level, _tone, _side) = (new double[paths], new double[paths], new double[paths], new double[paths], new double[paths]);
        _delayAlpha = 1 - Math.Exp(-1 / (.03 * rate));
        _levelAlpha = 1 - Math.Exp(-1 / (.04 * rate));
    }

    /// <summary>Écoute au casque : retard et ombre de la tête (<see cref="EarPair"/>). Réglable à tout moment, de tout thread.</summary>
    public bool Headphones { get => Volatile.Read(ref _headphones) != 0; set => Volatile.Write(ref _headphones, value ? 1 : 0); }

    public void Set(int path, in SoundPath p)
    {
        Write(ref _front[path], Math.Clamp(Finite(p.Front), -1f, 1f));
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
        Array.Clear(_farTone);
        for (int i = 0; i < _ears.Length; i++) _ears[i].Clear();
        _snap = 1;
    }

    /// <summary>La source vient d'apparaître : place et niveau sont pris d'un coup, son attaque n'est ni fondue ni glissée.</summary>
    public void Snap() => _snap = 2;

    /// <summary>
    /// Un échantillon : <paramref name="x"/> et sa demi-différence <paramref name="side"/> entrent, le son entendu sort.
    /// <paramref name="direct"/> et <paramref name="echoes"/> dosent les deux familles de trajets (habitacle).
    /// </summary>
    public void Next(double x, double side, double direct, double echoes, out double left, out double right)
    {
        _line[_write] = (float)x;
        if (_sideLine.Length > 0) _sideLine[_write] = (float)side;
        left = right = 0;
        bool snap = _snap > 0, appears = _snap == 2;
        _snap = 0;
        bool headphones = Headphones, ears = headphones || _earDelay > 0, aim = snap || (_tick++ & 31) == 0;
        for (int p = 0; p < _delay.Length; p++)
        {
            double distance = Read(ref _distance[p]), wanted = distance / SoundSpeed * _rate, gain = Read(ref _gain[p]);
            _level[p] = appears ? gain : _level[p] + (gain - _level[p]) * _levelAlpha;
            // Un saut (caméra, mur qui apparaît) recale sans glissando ; sinon deux filtres lissent les pas de l'image.
            if (snap || Math.Abs(wanted - _step[p]) > SnapMeters / SoundSpeed * _rate) _step[p] = _delay[p] = wanted;
            _step[p] += (wanted - _step[p]) * _delayAlpha;
            _delay[p] += (_step[p] - _delay[p]) * _delayAlpha;
            double mix = p == 0 ? direct : echoes;
            if (ears)
            {
                if (aim) _ears[p].Aim(Read(ref _pan[p]), Read(ref _front[p]), headphones, _earDelay, _rate, snap);
                _ears[p].Glide(_levelAlpha);
            }
            if (_level[p] * mix < 1e-5) continue;

            // L'air, puis la caisse ou le mur, éteignent les aigus.
            double air = 21 / (21 + Math.Max(0, distance - 7)), bright = Read(ref _bright[p]);
            double clear = air * (bright * bright * .9 + .1 * bright + .04 * (1 - bright));
            if (ears)
            {
                double lag = _ears[p].Lag, volume = _level[p] * mix;
                _tone[p] += clear * (At(_line, _delay[p] + lag) - _tone[p]);
                _farTone[p] += clear * (At(_line, _delay[p] - lag) - _farTone[p]);
                double nearLeft = _tone[p], nearRight = _farTone[p], apart = p == 0 && _sideLine.Length > 0 ? At(_sideLine, _delay[p]) * _level[p] * volume * bright : 0;
                _ears[p].Hear(ref nearLeft, ref nearRight, _shade);
                left += nearLeft * volume + apart;
                right += nearRight * volume - apart;
                continue;
            }
            double at = _write - _delay[p] + _line.Length;
            int i = (int)at;
            double f = at - i;
            int a = i % _line.Length, b = (i + 1) % _line.Length;
            double heard = _line[a] * (1 - f) + _line[b] * f;
            _tone[p] += clear * (heard - _tone[p]);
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

    /// <summary>Son entré il y a <paramref name="delay"/> échantillons.</summary>
    private double At(float[] line, double delay)
    {
        double at = _write - Math.Max(0, delay) + line.Length;
        int i = (int)at, a = i % line.Length;
        double f = at - i;
        return line[a] * (1 - f) + line[a + 1 == line.Length ? 0 : a + 1] * f;
    }

    private static void Write(ref int slot, float value) => Volatile.Write(ref slot, BitConverter.SingleToInt32Bits(value));
    private static float Read(ref int slot) => BitConverter.Int32BitsToSingle(Volatile.Read(ref slot));
    private static float Finite(float x) => float.IsFinite(x) ? x : 0f;
}
