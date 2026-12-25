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

    public void Peak(double hz, double q, double db, int rate)
    {
        var (c, a) = Angle(hz, q, rate);
        double g = Math.Pow(10, db / 40);
        Set(1 + a * g, -2 * c, 1 - a * g, 1 + a / g, -2 * c, 1 - a / g);
    }
}

