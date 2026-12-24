namespace RacingGame.Audio;

/// <summary>Petites fonctions du modèle.</summary>
internal static class PipeMath
{
    public const double Rad = Math.PI / 180, SoundSpeed = 343;

    public static double Clamp(double x, double low, double high) => x < low ? low : x > high ? high : x;

    /// <summary>Arrondi au plus proche, demi vers le haut.</summary>
    public static int Round(double x) => (int)Math.Floor(x + .5);

    /// <summary>Coefficient d'un passe-bas du premier ordre.</summary>
    public static double LowPass(double hz, double rate) => 1 - Math.Exp(-2 * Math.PI * hz / rate);

    /// <summary>Aller et retour d'une onde dans un tube, en échantillons.</summary>
    public static double RoundTrip(double meters, double rate) => 2 * meters * rate / SoundSpeed;
}

/// <summary>Bruit reproductible (xorshift), dans [-1, 1[.</summary>
internal sealed class PipeNoise
{
    private uint _state = 2654435769;

    public double Next()
    {
        uint s = _state;
        s ^= s << 13;
        s ^= s >> 17;
        s ^= s << 5;
        _state = s;
        return s / 4294967296.0 * 2 - 1;
    }

    /// <summary>Tirage dans [0, 1[.</summary>
    public double Unit() => (Next() + 1) * .5;

    public void Skip(int draws)
    {
        for (int i = 0; i < draws; i++) Next();
    }
}

/// <summary>Tube résonant : l'onde revient du bout, filtrée et retournée ou non selon le signe de la réflexion.</summary>
internal sealed class PipeTube
{
    private const int Size = 8192, Mask = Size - 1, Longest = 8000;
    private readonly float[] _buffer = new float[Size];
    private int _write;
    private double _length = 100, _delay = 100, _reflection = -.5, _low, _coefficient = .5;

    public void Set(double samples, double reflection, double coefficient)
    {
        _length = PipeMath.Clamp(samples, 2, Longest);
        (_delay, _reflection, _coefficient) = (_length, reflection, coefficient);
    }

    /// <summary>Dérive de la longueur avec la température des gaz.</summary>
    public void Stretch(double factor) => _delay = PipeMath.Clamp(_length * factor, 2, Longest);

    public double Process(double x)
    {
        double at = _write - _delay, floor = Math.Floor(at), part = at - floor;
        int i = (int)floor;
        double a = _buffer[(i + Size) & Mask], b = _buffer[(i + Size + 1) & Mask], y = a + (b - a) * part;
        _low += _coefficient * (y - _low);
        _buffer[_write] = (float)(x + _reflection * _low);
        _write = (_write + 1) & Mask;
        return y;
    }
}

/// <summary>Filtre du second ordre, forme transposée ; neutre tant qu'il n'est pas réglé.</summary>
internal struct PipeFilter
{
    private double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

    public PipeFilter() => _b0 = 1;

    public void LowPass(double rate, double hz, double q)
    {
        double w = 2 * Math.PI * hz / rate, c = Math.Cos(w), s = Math.Sin(w) / (2 * q), a = 1 + s;
        _b0 = (1 - c) / 2 / a; _b1 = (1 - c) / a; _b2 = _b0; _a1 = -2 * c / a; _a2 = (1 - s) / a;
    }

    public void Peak(double rate, double hz, double q, double db)
    {
        double g = Math.Pow(10, db / 40), w = 2 * Math.PI * hz / rate, c = Math.Cos(w), s = Math.Sin(w) / (2 * q), a = 1 + s / g;
        _b0 = (1 + s * g) / a; _b1 = -2 * c / a; _b2 = (1 - s * g) / a; _a1 = -2 * c / a; _a2 = (1 - s / g) / a;
    }

    public void BandPass(double rate, double hz, double q)
    {
        double w = 2 * Math.PI * hz / rate, c = Math.Cos(w), s = Math.Sin(w) / (2 * q), a = 1 + s;
        _b0 = s / a; _b1 = 0; _b2 = -s / a; _a1 = -2 * c / a; _a2 = (1 - s) / a;
    }

    public double Process(double x)
    {
        double y = _b0 * x + _z1;
        _z1 = _b1 * x - _a1 * y + _z2;
        _z2 = _b2 * x - _a2 * y;
        return y;
    }
}

/// <summary>Échappement d'un banc : collecteur, chambre du silencieux, sortie, puis saturation dissymétrique et rayonnement.</summary>
internal sealed class PipeOutlet
{
    private const double Knee = 2.2;
    private readonly PipeTube _collector = new(), _chamber = new(), _tail = new();
    private readonly PipeShock _shock = new();
    private double _low, _lowCoefficient = .1, _previous, _muffler = .5, _air, _airCoefficient = .5, _slow, _slowCoefficient = .02;
    private double _tailLength = 100, _chamberGain = .5;

    public void Set(double rate, PipeEngineSpec s, double muffler, double scale)
    {
        _collector.Set(PipeMath.RoundTrip(s.CollectorMeters * scale, rate), -.45, PipeMath.LowPass(4500, rate));
        _chamber.Set(PipeMath.RoundTrip(s.ChamberMeters * scale, rate), .6, PipeMath.LowPass(2500, rate));
        _airCoefficient = PipeMath.LowPass(5000, rate);
        _slowCoefficient = PipeMath.LowPass(150, rate);
        _tailLength = PipeMath.RoundTrip(s.TailMeters * scale, rate);
        _chamberGain = s.ChamberGain;
        SetMuffler(rate, muffler);
    }

    public void SetMuffler(double rate, double muffler)
    {
        _tail.Set(_tailLength, -.38, PipeMath.LowPass(5000 - 2500 * muffler, rate));
        _lowCoefficient = PipeMath.LowPass(10000 - 7500 * muffler, rate);
        _muffler = muffler;
    }

    public void Stretch(double factor)
    {
        _collector.Stretch(factor);
        _chamber.Stretch(factor);
        _tail.Stretch(factor);
    }

    /// <param name="bend">Raidissement des ondes fortes (<see cref="PipeShock"/>) ; 0 : tube idéal.</param>
    public double Process(double x, double load, double bend = 0)
    {
        double gas = _collector.Process(x);
        _low += _lowCoefficient * (gas - _low);
        double chamber = _chamber.Process(_low), mixed = gas + _chamberGain * chamber + _muffler * (.5 * _low - gas);
        double end = _tail.Process(mixed);
        if (bend > 0) end = _shock.Process(end, bend);
        double bright = end + (1.4 + 2 * load) * (end - _previous);
        _previous = end;
        double driven = bright * (1.6 + 1.4 * (1 - _muffler));
        double shaped = driven > 0 ? Knee * Math.Tanh(driven / Knee) : Knee * Math.Tanh(driven * .7 / Knee) / .7;
        _air += _airCoefficient * (shaped - _air);
        _slow += _slowCoefficient * (_air - _slow);
        return (_air - _slow) * (.55 - .22 * _muffler) * (1 - .55 * _muffler);
    }
}

/// <summary>Détonation à l'échappement : quelques claquements rapprochés, chacun avec son souffle.</summary>
internal sealed class PipePop
{
    private const int Most = 6;
    private readonly int[] _at = new int[Most];
    private readonly double[] _amp = new double[Most], _riseK = new double[Most], _fallK = new double[Most], _rise = new double[Most], _fall = new double[Most];
    private readonly double[] _hiss = new double[Most], _hissNow = new double[Most], _hissK = new double[Most];
    private readonly PipeNoise _noise = new();
    private int _time, _count, _end;

    public bool Active { get; private set; }
    public int Bank { get; private set; }
    public double Size { get; private set; }
    /// <summary>Force du claquement parti à cet échantillon, sinon 0.</summary>
    public double JustLit { get; private set; }

    public void Start(double rate, double size, double level, PipeEngineSpec s, PipeNoise draw, int delay)
    {
        (Active, _time, Size) = (true, 0, size);
        _count = Math.Max(1, Math.Min(Most, PipeMath.Round(s.PopSub * (.4 + size + .4 * draw.Unit()))));
        double spread = s.PopSpreadMs * .001 * rate * (.5 + size);
        _at[0] = delay;
        for (int i = 1; i < _count; i++) _at[i] = delay + PipeMath.Round(spread * draw.Unit());
        Array.Sort(_at, 0, _count);
        double dry = Math.Pow(.5 + .5 * draw.Unit(), 2);
        for (int i = 0; i < _count; i++)
        {
            double amp = level * (i == 0 ? 1 : .45 + .55 * draw.Unit()) * (.8 + .4 * draw.Unit()), body = size * (.6 + .8 * draw.Unit()), pitch = Math.Max(.2, s.PopPitch);
            double rise = (12e-5 + 5e-4 * body) * (2.2 - 1.2 * dry) / pitch, fall = (.0012 + .006 * body) * (1.5 - .5 * dry) / pitch;
            rise /= 1 + 2.5 * amp * s.PopCrack * (.5 + dry);
            _amp[i] = amp;
            _hiss[i] = amp * (.1 + 2.6 * dry) * s.PopBright * Math.Min(1, .4 + amp * s.PopCrack);
            _hissK[i] = Math.Exp(-1 / ((.0012 + .0025 * dry) * rate));
            _riseK[i] = 1 - Math.Exp(-1 / (rise * rate));
            _fallK[i] = 1 - Math.Exp(-1 / (fall * rate));
            _hissNow[i] = _rise[i] = _fall[i] = 0;
        }
        Bank = draw.Unit() < .5 ? 0 : 1;
        _end = _at[_count - 1] + PipeMath.Round(.08 * rate);
    }

    public double Process()
    {
        int now = _time++;
        double sum = 0;
        JustLit = 0;
        for (int i = 0; i < _count; i++)
        {
            if (now < _at[i]) continue;
            bool lit = now == _at[i];
            double kick = lit ? _amp[i] : 0;
            _fall[i] += kick + _fallK[i] * (0 - _fall[i]);
            _rise[i] += kick + _riseK[i] * (0 - _rise[i]);
            if (lit) (_hissNow[i], JustLit) = (_hiss[i], Math.Max(JustLit, _amp[i]));
            else _hissNow[i] *= _hissK[i];
            sum += _fall[i] - _rise[i] + _hissNow[i] * _noise.Next() * .35;
        }
        if (now > _end) Active = false;
        return sum;
    }
}
