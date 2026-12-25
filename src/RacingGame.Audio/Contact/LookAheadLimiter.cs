namespace RacingGame.Audio;

/// <summary>
/// Limiteur stéréo qui voit venir les crêtes : le son sort <see cref="LookSeconds"/> plus tard, et le niveau a fini de baisser quand
/// la crête arrive. Une attaque garde donc sa forme au lieu d'être écrêtée. Sous <see cref="Knee"/>, rien ne change ; au-dessus, le
/// niveau rendu continue de monter, lentement, jusqu'à <see cref="Ceiling"/>. Un seul thread, sans allocation.
/// </summary>
internal sealed class LookAheadLimiter
{
    public const double LookSeconds = .004, Knee = .5, Ceiling = .95;
    /// <summary>Crête d'entrée rendue au plafond : 58 dB au-dessus du seuil, un choc de face à 60 km/h.</summary>
    private const double Loudest = 750, ReleaseSeconds = .07;
    private static readonly double Slope = Math.Log(Ceiling / Knee) / Math.Log(Loudest);

    private readonly double[] _left, _right, _gains;
    // Maximum glissant : crêtes candidates, de la plus forte à la plus récente, et l'instant de chacune.
    private readonly double[] _peaks;
    private readonly long[] _when;
    private readonly double _release;
    private int _head, _count, _at;
    private long _now;
    private double _reduction, _sum;

    public LookAheadLimiter(int rate)
    {
        int look = Math.Max(1, (int)(LookSeconds * rate));
        (_left, _right, _gains, _peaks, _when) = (new double[look], new double[look], new double[look], new double[look + 1], new long[look + 1]);
        _release = 1 - Math.Exp(-1 / (ReleaseSeconds * rate));
        Clear();
    }

    /// <summary>Retard ajouté au son, en échantillons.</summary>
    public int Delay => _left.Length;

    public void Clear()
    {
        Array.Clear(_left);
        Array.Clear(_right);
        Array.Fill(_gains, 1);
        (_head, _count, _at, _now, _reduction, _sum) = (0, 0, 0, 0, 0, _gains.Length);
    }

    public void Next(ref double left, ref double right)
    {
        double peak = Math.Max(Math.Abs(left), Math.Abs(right));
        // Réduction voulue, en népers : la chute, elle aussi, se fait en décibels par seconde.
        double wanted = Highest(peak) is var most && most > Knee ? Math.Log(most / Level(most)) : 0;
        _reduction = wanted >= _reduction ? wanted : _reduction + (wanted - _reduction) * _release;

        // La moyenne sur la durée du retard adoucit la descente, qui s'achève juste avant la crête.
        double gain = _reduction > 0 ? Math.Exp(-_reduction) : 1;
        _sum += gain - _gains[_at];
        _gains[_at] = gain;
        double applied = _sum / _gains.Length, l = _left[_at], r = _right[_at];
        (_left[_at], _right[_at]) = (left, right);
        if (++_at == _gains.Length)
        {
            // Somme refaite à chaque tour : les arrondis ne s'accumulent pas.
            (_at, _sum) = (0, 0);
            foreach (double g in _gains) _sum += g;
        }
        (left, right) = (Math.Clamp(l * applied, -1, 1), Math.Clamp(r * applied, -1, 1));
    }

    /// <summary>Niveau rendu pour une crête d'entrée au-dessus du seuil.</summary>
    private static double Level(double peak) => Math.Min(Ceiling, Knee * Math.Pow(peak / Knee, Slope));

    /// <summary>Plus forte crête encore dans la ligne à retard, celle-ci comprise.</summary>
    private double Highest(double peak)
    {
        int size = _peaks.Length;
        if (_count > 0 && _now - _when[_head] >= size) (_head, _count) = ((_head + 1) % size, _count - 1);
        while (_count > 0 && _peaks[(_head + _count - 1) % size] <= peak) _count--;
        int slot = (_head + _count++) % size;
        (_peaks[slot], _when[slot]) = (peak, _now++);
        return _peaks[_head];
    }
}
