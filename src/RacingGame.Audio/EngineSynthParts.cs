namespace RacingGame.Audio;

/// <summary>Bruit pseudo-aléatoire reproductible (xorshift).</summary>
internal struct EngineNoise(uint seed)
{
    private uint _state = seed == 0 ? 1u : seed;

    /// <summary>Valeur dans [-1, 1].</summary>
    public double Next()
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return _state * (2.0 / uint.MaxValue) - 1;
    }

    /// <summary>Valeur dans [0, 1].</summary>
    public double Unit() => (Next() + 1) * .5;
}

/// <summary>Tuyau : retard aller-retour avec réflexion filtrée à l'extrémité (négative : bout ouvert).</summary>
internal sealed class EnginePipe
{
    private const int Size = 8192, Mask = Size - 1;
    private readonly float[] _buffer = new float[Size];
    private int _write;
    private double _delay = 100, _length = 100, _reflection, _lowPass = .5, _state;

    public void Set(double delaySamples, double reflection, double lowPassHz, int rate)
    {
        _length = _delay = Math.Clamp(delaySamples, 2, Size - 4);
        _reflection = reflection;
        _lowPass = 1 - Math.Exp(-2 * Math.PI * lowPassHz / rate);
    }

    /// <summary>Dérive lente de la longueur (température des gaz) : évite un peigne figé.</summary>
    public void Stretch(double factor) => _delay = Math.Clamp(_length * factor, 2, Size - 4);

    public double Process(double input)
    {
        double at = _write - _delay + Size;
        int i = (int)at;
        double f = at - i;
        double output = _buffer[i & Mask] * (1 - f) + _buffer[(i + 1) & Mask] * f;
        _state += _lowPass * (output - _state);
        _buffer[_write] = (float)(input + _reflection * _state);
        _write = (_write + 1) & Mask;
        return input + output;
    }

    public void Clear()
    {
        Array.Clear(_buffer);
        _state = 0;
    }
}

/// <summary>Filtre biquad (formules RBJ).</summary>
internal struct EngineBiquad
{
    private double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

    public double Process(double x)
    {
        double y = _b0 * x + _z1;
        _z1 = _b1 * x - _a1 * y + _z2;
        _z2 = _b2 * x - _a2 * y;
        return y;
    }

    private void Set(double b0, double b1, double b2, double a0, double a1, double a2)
    {
        _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = a1 / a0; _a2 = a2 / a0;
    }

    private static (double Cos, double Alpha) Angle(double hz, double q, int rate)
    {
        double w = 2 * Math.PI * Math.Clamp(hz, 10, rate * .45) / rate;
        return (Math.Cos(w), Math.Sin(w) / (2 * q));
    }

    public void LowPass(double hz, double q, int rate)
    {
        var (c, a) = Angle(hz, q, rate);
        Set((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a);
    }

    public void HighPass(double hz, double q, int rate)
    {
        var (c, a) = Angle(hz, q, rate);
        Set((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a);
    }

    public void BandPass(double hz, double q, int rate)
    {
        var (c, a) = Angle(hz, q, rate);
        Set(a, 0, -a, 1 + a, -2 * c, 1 - a);
    }

    /// <summary>Plateau : gain en dessous (<paramref name="low"/>) ou au-dessus de la fréquence.</summary>
    public void Shelf(double hz, double db, bool low, int rate)
    {
        var (c, a) = Angle(hz, .7, rate);
        double g = Math.Pow(10, db / 40), r = 2 * Math.Sqrt(g) * a, s = low ? 1 : -1;
        Set(g * (g + 1 - s * (g - 1) * c + r), s * 2 * g * (g - 1 - s * (g + 1) * c), g * (g + 1 - s * (g - 1) * c - r),
            g + 1 + s * (g - 1) * c + r, -s * 2 * (g - 1 + s * (g + 1) * c), g + 1 + s * (g - 1) * c - r);
    }

    public void Peak(double hz, double q, double db, int rate)
    {
        var (c, a) = Angle(hz, q, rate);
        double g = Math.Pow(10, db / 40);
        Set(1 + a * g, -2 * c, 1 - a * g, 1 + a / g, -2 * c, 1 - a / g);
    }
}

/// <summary>Détonation à l'échappement : quelques claquements rapprochés, chacun avec son souffle, son coup sourd et sa note.</summary>
internal sealed class EnginePop
{
    private const int Cracks = 8;
    private readonly int[] _at = new int[Cracks];
    private readonly double[] _amplitude = new double[Cracks], _slow = new double[Cracks], _fast = new double[Cracks], _hiss = new double[Cracks];
    private int _count, _time, _end;
    private double _slowDecay, _fastDecay, _hissDecay, _hissLevel;
    private double _whump, _whumpFast, _whumpDecay, _whumpFastDecay, _tone, _toneDecay, _tonePhase, _toneStep;
    private EngineNoise _noise = new(97);

    public bool Active { get; private set; }
    public int Bank { get; private set; }

    public void Start(double strength, EngineSynthSpec spec, bool bang, ref EngineNoise random, int rate)
    {
        // Un coup de canon : plus fort, plus long, plus grave.
        double size = spec.PopSize * (bang ? 1.8 : 1), length = (bang ? 2 : 1) / spec.PopPitch;
        _count = Math.Min(Cracks, 1 + (int)(random.Unit() * spec.PopCracks * (.35 + .8 * strength)));
        int spread = (int)(rate * spec.PopSpreadMs * .001 * (.4 + 1.5 * strength));
        for (int i = 0; i < Cracks; i++)
        {
            _at[i] = i == 0 ? 0 : _at[i - 1] + (int)(random.Unit() * spread);
            _amplitude[i] = size * strength * (i == 0 ? 1 : .35 + .5 * random.Unit());
            _slow[i] = _fast[i] = _hiss[i] = 0;
        }
        _slowDecay = Math.Exp(-1 / (rate * (.0012 + .005 * strength) * length));
        _fastDecay = Math.Exp(-1 / (rate * .00015 / spec.PopSharpness));
        _hissDecay = Math.Exp(-1 / (rate * .004 * length));
        _hissLevel = .7 * spec.PopCrack;
        _whump = _whumpFast = size * strength * spec.PopWhump * (bang ? 2 : 1);
        _whumpDecay = Math.Exp(-1 / (rate * .035 * length));
        _whumpFastDecay = Math.Exp(-1 / (rate * .006));
        _tone = size * strength * spec.PopTone;
        _toneDecay = Math.Exp(-1 / (rate * .014 * length));
        _toneStep = 2 * Math.PI * 320 * spec.PopPitch * (.85 + .3 * random.Unit()) / rate;
        _tonePhase = 0;
        _time = 0;
        _end = _at[_count - 1] + rate / 12;
        Bank = random.Next() < 0 ? 0 : 1;
        Active = true;
    }

    public double Next()
    {
        double sum = _whump - _whumpFast + _tone * Math.Sin(_tonePhase);
        _whump *= _whumpDecay;
        _whumpFast *= _whumpFastDecay;
        _tone *= _toneDecay;
        _tonePhase += _toneStep;
        for (int i = 0; i < _count; i++)
        {
            if (_time == _at[i]) _slow[i] = _fast[i] = _hiss[i] = _amplitude[i];
            sum += _slow[i] - _fast[i] + _hiss[i] * _noise.Next() * _hissLevel;
            _slow[i] *= _slowDecay;
            _fast[i] *= _fastDecay;
            _hiss[i] *= _hissDecay;
        }
        if (++_time > _end) Active = false;
        return sum;
    }

    public void Stop() => Active = false;
}
