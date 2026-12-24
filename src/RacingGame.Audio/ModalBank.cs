namespace RacingGame.Audio;

/// <summary>Résonances amorties d'une pièce (carter, tôle, coque) : un choc ou un effort à l'entrée, la pièce qui sonne à la sortie.</summary>
internal sealed class ModalBank
{
    private readonly double[] _a1, _a2, _gain, _y1, _y2;

    /// <param name="modes">Fréquence (Hz), durée de décroissance (s) et niveau de chaque résonance.</param>
    public ModalBank(int rate, params (double Hz, double Seconds, double Level)[] modes)
    {
        int n = modes.Length;
        (_a1, _a2, _gain, _y1, _y2) = (new double[n], new double[n], new double[n], new double[n], new double[n]);
        for (int i = 0; i < n; i++)
        {
            double r = Math.Exp(-1 / (Math.Max(1e-4, modes[i].Seconds) * rate)), w = 2 * Math.PI * Math.Min(modes[i].Hz, .45 * rate) / rate;
            _a1[i] = 2 * r * Math.Cos(w);
            _a2[i] = -r * r;
            // Un choc unitaire donne une crête proche du niveau demandé, quelle que soit la fréquence.
            _gain[i] = modes[i].Level * Math.Sin(w);
        }
    }

    public double Process(double x)
    {
        double sum = 0;
        for (int i = 0; i < _a1.Length; i++)
        {
            double y = _gain[i] * x + _a1[i] * _y1[i] + _a2[i] * _y2[i];
            _y2[i] = _y1[i];
            _y1[i] = Math.Abs(y) < 1e-15 ? 0 : y;
            sum += y;
        }
        return sum;
    }

    public void Clear()
    {
        Array.Clear(_y1);
        Array.Clear(_y2);
    }
}
