namespace RacingGame.Audio;

/// <summary>Passe-tout de Schroeder.</summary>
internal sealed class PipeAllPass(int length, double gain)
{
    private readonly float[] _buffer = new float[8192];
    private int _write;

    public double Process(double x)
    {
        double late = _buffer[(_write - length + _buffer.Length) % _buffer.Length], fed = x - gain * late;
        _buffer[_write] = (float)fed;
        _write = (_write + 1) % _buffer.Length;
        return late + gain * fed;
    }
}

/// <summary>Ligne à retard dont la longueur ondule lentement.</summary>
internal sealed class PipeDelay(double length, double depth, double hz, double phase, double rate)
{
    private const int Size = 16384, Mask = Size - 1;
    private readonly float[] _buffer = new float[Size];
    private int _write;
    private double _phase = phase;

    public void Write(double x)
    {
        _buffer[_write] = (float)x;
        _write = (_write + 1) & Mask;
    }

    public double Tap(double samples)
    {
        double at = _write - samples, floor = Math.Floor(at), part = at - floor;
        int i = (int)floor;
        double a = _buffer[(i + Size) & Mask], b = _buffer[(i + Size + 1) & Mask];
        return a + (b - a) * part;
    }

    public double Read()
    {
        _phase += hz / rate * 2 * Math.PI;
        if (_phase > Math.PI) _phase -= 2 * Math.PI;
        return Tap(length + depth * Math.Sin(_phase));
    }
}

/// <summary>Réverbération longue d'un tunnel : deux boucles croisées, un battement entre les murs et trois premiers échos.</summary>
internal sealed class PipeTunnel
{
    private const double Decay = .78;
    private readonly int _pre;
    private readonly PipeDelay _preLine, _a1, _b1, _a2, _b2, _flutter;
    private readonly PipeAllPass _in1, _in2, _allA, _allB, _allA2, _allB2;
    private readonly double _coefficient, _flutterCoefficient;
    private readonly int[] _slap, _left, _right;
    private double _lowA, _lowB, _lowFlutter;

    public PipeTunnel(double rate)
    {
        double Ms(double ms) => ms * rate / 1000;
        int[] Taps(params double[] ms) => Array.ConvertAll(ms, m => PipeMath.Round(Ms(m)));
        PipeAllPass All(double ms, double gain) => new(PipeMath.Round(Ms(ms)), gain);
        _pre = PipeMath.Round(Ms(12));
        _preLine = new(_pre, 0, 0, 0, rate);
        (_in1, _in2, _allA, _allB, _allA2, _allB2) = (All(4.77, .5), All(3.6, .5), All(22.6, -.6), All(30.5, -.6), All(60.5, .5), All(89.2, .5));
        _a1 = new(Ms(149.6), Ms(.6), .7, 0, rate);
        _b1 = new(Ms(125), Ms(.6), .9, 2.1, rate);
        _a2 = new(Ms(106.3), Ms(.4), 1.1, 1, rate);
        _b2 = new(Ms(141.7), Ms(.4), .55, 3.3, rate);
        _flutter = new(Ms(26.4), Ms(.15), .3, .5, rate);
        (_coefficient, _flutterCoefficient) = (PipeMath.LowPass(4200, rate), PipeMath.LowPass(1800, rate));
        _slap = Taps(17, 31, 44);
        _left = Taps(8.9, 99.8, 64.2, 67, 6.3, 35.8);
        _right = Taps(11.8, 121.7, 41.3, 89.7, 70.9, 11.2);
    }

    public void Process(double x, out double left, out double right)
    {
        _preLine.Write(x);
        double late = _preLine.Tap(_pre);
        _lowFlutter += _flutterCoefficient * (_flutter.Read() - _lowFlutter);
        _flutter.Write(late * .6 + _lowFlutter * .62);
        double slapL = 0, slapR = 0;
        for (int i = 0; i < 3; i++)
        {
            double echo = _preLine.Tap(_slap[i]);
            slapL += echo * (i == 1 ? .3 : .45);
            slapR += echo * (i == 1 ? .45 : .3);
        }
        double into = _in2.Process(_in1.Process(late + _lowFlutter * .5));
        double toA = into + _b2.Read() * Decay, toB = into + _a2.Read() * Decay;
        _a1.Write(_allA.Process(toA));
        _lowA += _coefficient * (_a1.Read() - _lowA);
        _a2.Write(_allA2.Process(_lowA * Decay));
        _b1.Write(_allB.Process(toB));
        _lowB += _coefficient * (_b1.Read() - _lowB);
        _b2.Write(_allB2.Process(_lowB * Decay));
        double l = _a1.Tap(_left[0]) + _a1.Tap(_left[1]) - _a2.Tap(_left[2]) + _b1.Tap(_left[3]) - _b2.Tap(_left[4]) - _b2.Tap(_left[5]);
        double r = _b1.Tap(_right[0]) + _b1.Tap(_right[1]) - _b2.Tap(_right[2]) + _a1.Tap(_right[3]) - _a2.Tap(_right[4]) - _a2.Tap(_right[5]);
        left = slapL * .9 + _lowFlutter * .8 + l * .6;
        right = slapR * .9 + _lowFlutter * .8 + r * .6;
    }
}

/// <summary>Pièce : quatre premiers échos par oreille, puis six boucles amorties qui se croisent.</summary>
internal sealed class PipeRoom
{
    private const int Early = 4096, Loop = 8192, Diffuse = 1024, LeftAll = 241, RightAll = 307;
    private const double Feedback = .42, Tail = .6;
    private static readonly double[] Gains = [.4, .28, .2, .14];
    private readonly float[] _early = new float[Early], _allL = new float[Diffuse], _allR = new float[Diffuse];
    private readonly float[][] _loops = [new float[Loop], new float[Loop], new float[Loop], new float[Loop], new float[Loop], new float[Loop]];
    private readonly double[] _low = new double[6];
    private readonly int[] _left, _right, _length;
    private readonly double _coefficient;
    private int _at, _loopAt, _allAt;

    public PipeRoom(double rate)
    {
        int[] Taps(params double[] ms) => Array.ConvertAll(ms, m => PipeMath.Round(m * rate / 1000));
        _left = Taps(7.1, 17.3, 29.9, 43.7);
        _right = Taps(10.3, 21.1, 34.3, 51.9);
        _length = Taps(41.3, 61.3, 79.9, 47.7, 74.9, 91.1);
        _coefficient = PipeMath.LowPass(2500, rate);
    }

    public void Process(double x, out double left, out double right)
    {
        _early[_at] = (float)x;
        double l = 0, r = 0;
        for (int i = 0; i < 4; i++)
        {
            l += Gains[i] * _early[(_at - _left[i] + Early) & (Early - 1)];
            r += Gains[i] * _early[(_at - _right[i] + Early) & (Early - 1)];
        }
        _at = (_at + 1) & (Early - 1);
        double sumL = 0, sumR = 0;
        for (int i = 0; i < 6; i++)
        {
            double late = _loops[i][(_loopAt - _length[i] + Loop) & (Loop - 1)];
            _low[i] += _coefficient * (late - _low[i]);
            if (i < 3) sumL += _low[i]; else sumR += _low[i];
        }
        for (int i = 0; i < 6; i++)
            _loops[i][_loopAt] = (float)((i < 3 ? l + Feedback * sumR / 3 : r + Feedback * sumL / 3) * (i % 3 == 1 ? -1 : 1));
        _loopAt = (_loopAt + 1) & (Loop - 1);
        double a = _allL[(_allAt - LeftAll + Diffuse) & (Diffuse - 1)], b = _allR[(_allAt - RightAll + Diffuse) & (Diffuse - 1)];
        double fedL = sumL * Tail / 3 - .5 * a, fedR = sumR * Tail / 3 - .5 * b;
        _allL[_allAt] = (float)fedL;
        _allR[_allAt] = (float)fedR;
        _allAt = (_allAt + 1) & (Diffuse - 1);
        left = l + a + .5 * fedL;
        right = r + b + .5 * fedR;
    }
}
