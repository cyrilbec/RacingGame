using System.Text.Json.Serialization;

namespace RacingGame.Audio;

/// <summary>Sur quoi on écoute ; <see cref="Auto"/> : d'après le nom du périphérique, haut-parleurs s'il ne dit rien.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SoundOutput>))]
public enum SoundOutput : byte { Auto, Speakers, Headphones }

/// <summary>
/// Ce que chaque oreille reçoit d'un son placé. Au casque : tête sphérique de 8,75 cm de rayon. Le son contourne la tête, donc arrive
/// plus tard à l'oreille opposée (formule de Woodworth) et y perd ses aigus (filtre de Brown et Duda) ; derrière, le pavillon en
/// retire encore. Sur haut-parleurs : un écart de niveau et le léger retard de deux micros voisins, la tête de l'auditeur fait le reste.
/// </summary>
internal struct EarPair
{
    private const double HeadMeters = .0875, SoundSpeed = SpatialSource.SoundSpeed;
    /// <summary>Part des aigus que le pavillon retire à un son venu de derrière (estimation).</summary>
    private const double RearShade = .4;
    /// <summary>Plus grand retard entre le milieu de la tête et une oreille (s).</summary>
    public const double MostLagSeconds = HeadMeters / SoundSpeed * (.5 * Math.PI + 1) / 2;

    private double _toLag, _toLeft, _toRight, _toShadeLeft, _toShadeRight;
    private double _left, _right, _shadeLeft, _shadeRight, _lowLeft, _lowRight;

    /// <summary>Retard de l'oreille gauche, avance de la droite, en échantillons.</summary>
    public double Lag { get; private set; }

    public static double ShadeAlpha(int rate) => 1 - Math.Exp(-2 * SoundSpeed / HeadMeters / rate);

    public void Clear() => (_lowLeft, _lowRight) = (0, 0);

    /// <summary><paramref name="pan"/> : sinus de l'angle vers la droite ; <paramref name="front"/> : 1 devant, -1 derrière.</summary>
    public void Aim(double pan, double front, bool headphones, double halfSpacing, int rate, bool snap)
    {
        pan = Math.Clamp(pan, -1, 1);
        if (headphones)
        {
            double pinna = 1 - RearShade * Math.Clamp(-front, 0, 1);
            _toLag = .5 * HeadMeters / SoundSpeed * (Math.Asin(pan) + pan) * rate;
            (_toLeft, _toRight, _toShadeLeft, _toShadeRight) = (1, 1, pinna * Shade(-pan), pinna * Shade(pan));
        }
        else (_toLag, _toLeft, _toRight, _toShadeLeft, _toShadeRight) = (pan * halfSpacing, 1 - Math.Max(0, .6 * pan), 1 + Math.Min(0, .6 * pan), 1, 1);
        if (snap) Glide(1);
    }

    /// <summary>Un échantillon de lissage vers la dernière visée.</summary>
    public void Glide(double k)
    {
        Lag += (_toLag - Lag) * k;
        _left += (_toLeft - _left) * k;
        _right += (_toRight - _right) * k;
        _shadeLeft += (_toShadeLeft - _shadeLeft) * k;
        _shadeRight += (_toShadeRight - _shadeRight) * k;
    }

    /// <summary>Niveau et ombre de chaque oreille ; les deux entrées sont déjà lues à leur retard.</summary>
    public void Hear(ref double left, ref double right, double shadeAlpha)
    {
        _lowLeft += (left - _lowLeft) * shadeAlpha;
        _lowRight += (right - _lowRight) * shadeAlpha;
        left = _left * (_lowLeft + _shadeLeft * (left - _lowLeft));
        right = _right * (_lowRight + _shadeRight * (right - _lowRight));
    }

    /// <summary>Aigus gardés par une oreille ; <paramref name="toward"/> : cosinus de l'angle entre la source et l'axe de l'oreille.</summary>
    private static double Shade(double toward) => 1.05 + .95 * Math.Cos(1.2 * Math.Acos(toward));
}

/// <summary>
/// Écoute au casque d'un son déjà réparti sur deux voies : chacune devient un haut-parleur à trente degrés de côté, que les deux
/// oreilles entendent. Le son sort de la tête au lieu de coller à une oreille. Un seul thread, sans allocation.
/// </summary>
public sealed class Crossfeed
{
    private const double Side = .5, Front = .87, Level = .55;
    private readonly double[] _left, _right;
    private readonly double _shade;
    private readonly int _mask, _center;
    private EarPair _fromLeft, _fromRight;
    private int _at;

    public Crossfeed(int rate)
    {
        _center = (int)Math.Ceiling(EarPair.MostLagSeconds * rate) + 1;
        int size = 1;
        while (size < 2 * _center + 2) size *= 2;
        (_left, _right, _mask, _shade) = (new double[size], new double[size], size - 1, EarPair.ShadeAlpha(rate));
        _fromLeft.Aim(-Side, Front, true, 0, rate, true);
        _fromRight.Aim(Side, Front, true, 0, rate, true);
    }

    public void Clear()
    {
        Array.Clear(_left);
        Array.Clear(_right);
        _fromLeft.Clear();
        _fromRight.Clear();
    }

    public void Process(ref double left, ref double right)
    {
        (_left[_at], _right[_at]) = (left, right);
        double ll = Read(_left, _center + _fromLeft.Lag), lr = Read(_left, _center - _fromLeft.Lag);
        double rl = Read(_right, _center + _fromRight.Lag), rr = Read(_right, _center - _fromRight.Lag);
        _fromLeft.Hear(ref ll, ref lr, _shade);
        _fromRight.Hear(ref rl, ref rr, _shade);
        (left, right) = (Level * (ll + rl), Level * (lr + rr));
        _at = (_at + 1) & _mask;
    }

    private double Read(double[] line, double delay)
    {
        int whole = (int)delay;
        double f = delay - whole;
        return line[(_at - whole) & _mask] * (1 - f) + line[(_at - whole - 1) & _mask] * f;
    }
}
