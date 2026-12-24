namespace RacingGame.Audio;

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
