namespace RacingGame.Audio;

/// <summary>Trajet d'une onde dans un tube : retard fractionnaire.</summary>
internal sealed class EngineLine
{
    private const int Size = 2048, Mask = Size - 1;
    private readonly float[] _buffer = new float[Size];
    private int _write;

    public void Write(double x)
    {
        _buffer[_write] = (float)x;
        _write = (_write + 1) & Mask;
    }

    public double Read(double delay)
    {
        double at = _write - Math.Clamp(delay, 1, Size - 2) + Size;
        int i = (int)at;
        double f = at - i;
        return _buffer[i & Mask] * (1 - f) + _buffer[(i + 1) & Mask] * f;
    }

    public void Clear() => Array.Clear(_buffer);
}

/// <summary>Timbre d'une sortie : continu retiré, graves, présence et air réglables.</summary>
internal sealed class EngineTone
{
    private EngineBiquad _dc, _low, _presence, _air, _top;
    private double _liftCoef, _dull;

    public void Configure(EngineSynthSpec spec, int rate)
    {
        _dc.HighPass(18, .7, rate);
        _low.Shelf(80, spec.LowDb, true, rate);
        _presence.Peak(2200, .45, spec.PresenceDb, rate);
        _air.Shelf(7500, spec.AirDb, false, rate);
        _top.LowPass(15000, .65, rate);
        _liftCoef = 1 - Math.Exp(-2 * Math.PI * spec.LiftHz / rate);
    }

    /// <summary>Couleur appliquée avant la saturation finale, qui tient ensuite les crêtes.</summary>
    public double Shape(double x) => _air.Process(_presence.Process(_low.Process(x)));

    public double Process(double x, double load)
    {
        double y = _dc.Process(_top.Process(x));
        _dull += _liftCoef * (y - _dull);
        return _dull + (y - _dull) * load;
    }
}

/// <summary>
/// Échappement d'un banc : un tube par cylindre fermé par sa soupape, jonction vers le collecteur, chambre du silencieux,
/// tube de sortie à bout ouvert. Les ondes vont et viennent et se réfléchissent à chaque changement de section ; les fortes
/// surpressions vont plus vite, ce qui raidit le front et donne le mordant.
/// </summary>
internal sealed class EngineExhaust
{
    private const double HotSpeed = 520, WarmSpeed = 440, CoolSpeed = 400; // m/s, gaz de plus en plus froids
    private const double CollectorArea = 1.7;

    private int[] _cylinders = [];
    private EngineLine[] _forward = [], _back = [];
    private double[] _length = [], _arrival = [], _lossState = [];
    private readonly EngineLine _collectorF = new(), _collectorB = new(), _chamberF = new(), _chamberB = new(), _tailF = new(), _tailB = new();
    private double _collector, _chamber, _tail, _mean, _skew, _chamberArea = 3, _chamberCoef = .5, _headerCoef, _collectorCoef, _openCoef;
    private double _collectorState, _chamberState, _openState, _steepening, _previousTail, _previousCollector;

    public IReadOnlyList<int> Cylinders => _cylinders;

    public void Configure(EngineSynthSpec spec, int bank, double skew, int rate)
    {
        int[] cylinders = Enumerable.Range(0, spec.BankOfCylinder.Length).Where(i => spec.BankOfCylinder[i] == bank).ToArray();
        if (cylinders.Length != _cylinders.Length)
        {
            _forward = cylinders.Select(_ => new EngineLine()).ToArray();
            _back = cylinders.Select(_ => new EngineLine()).ToArray();
            _arrival = new double[cylinders.Length];
            _lossState = new double[cylinders.Length];
            _length = new double[cylinders.Length];
        }
        _cylinders = cylinders;
        for (int k = 0; k < cylinders.Length; k++)
        {
            int c = cylinders[k];
            double v = c < spec.HeaderPattern.Length ? spec.HeaderPattern[c] : (c + 1) * .7548776662 % 1.0 * 2 - 1;
            _length[k] = Math.Max(.1, spec.HeaderMeters + v * spec.HeaderSpreadMeters) / HotSpeed * rate;
        }
        _mean = spec.HeaderMeters / HotSpeed * rate;
        _skew = skew - 1;
        _collector = spec.CollectorMeters / WarmSpeed * rate;
        _chamber = spec.ChamberMeters / WarmSpeed * rate;
        _tail = spec.TailpipeMeters / CoolSpeed * rate;
        _chamberArea = CollectorArea * (1 + 4 * spec.ChamberGain);
        _headerCoef = Coefficient(11000, rate);
        _collectorCoef = Coefficient(9000, rate);
        _chamberCoef = Coefficient(12000 - 9000 * spec.Muffler, rate);
        _openCoef = Coefficient(4200 - 2000 * spec.Muffler, rate);
        _steepening = .012 * spec.Drive;
    }

    private static double Coefficient(double hz, int rate) => 1 - Math.Exp(-2 * Math.PI * hz / rate);

    public void Clear()
    {
        foreach (EngineLine line in _forward) line.Clear();
        foreach (EngineLine line in _back) line.Clear();
        _collectorF.Clear(); _collectorB.Clear(); _chamberF.Clear(); _chamberB.Clear(); _tailF.Clear(); _tailB.Clear();
        Array.Clear(_arrival);
        Array.Clear(_lossState);
        _collectorState = _chamberState = _openState = _previousTail = _previousCollector = 0;
    }

    private double Steep(double delay, double pressure) => delay * (1 - Math.Clamp(_steepening * pressure, -.07, .07));

    /// <summary>
    /// Un échantillon : débit de chaque soupape, levée de 0 à 1, détonation injectée au collecteur, amortissement de turbine.
    /// <paramref name="uneven"/> dose les écarts de longueur entre tubes et entre bancs, de 0 (aucun) à 1. Rend la pression au bout de la sortie.
    /// </summary>
    public double Step(double[] flow, double[] lift, double bang, double turbine, ref double turbineState, double turbineCoef, double drift, double uneven)
    {
        int n = _cylinders.Length;
        if (n == 0) return 0;
        double bank = 1 + _skew * uneven, collector = _collector * bank, chamber = _chamber * bank, tail = _tail * bank;
        double sum = 0, spread = .15 + .85 * uneven;
        for (int k = 0; k < n; k++)
        {
            double delay = (_mean + (_length[k] - _mean) * spread) * drift;
            int cylinder = _cylinders[k];
            // Soupape : fermée, l'onde revient presque entière ; ouverte, le cylindre l'absorbe.
            _forward[k].Write(flow[cylinder] + (.92 - .75 * lift[cylinder]) * _back[k].Read(delay));
            _arrival[k] = _forward[k].Read(Steep(delay, _arrival[k]));
            _lossState[k] += _headerCoef * (_arrival[k] - _lossState[k]);
            sum += _lossState[k];
        }
        double returning = _collectorB.Read(collector * drift);
        double junction = 2 * (sum + CollectorArea * returning) / (n + CollectorArea);
        for (int k = 0; k < n; k++) _back[k].Write(.97 * (junction - _lossState[k]));

        double entering = junction - returning + bang;
        if (turbine > 0)
        {
            turbineState += turbineCoef * (entering - turbineState);
            entering = (entering + (turbineState - entering) * turbine) * (1 - .4 * turbine);
        }
        _collectorF.Write(entering);
        double atChamber = _collectorF.Read(Steep(collector * drift, _previousCollector));
        _previousCollector = atChamber;
        _collectorState += _collectorCoef * (atChamber - _collectorState);
        atChamber = _collectorState;

        // Collecteur -> chambre (section plus large).
        double chamberBack = _chamberB.Read(chamber);
        double pressure = 2 * (CollectorArea * atChamber + _chamberArea * chamberBack) / (CollectorArea + _chamberArea);
        _collectorB.Write(.97 * (pressure - atChamber));
        _chamberF.Write(.98 * (pressure - chamberBack));

        // Chambre -> sortie (section plus étroite).
        double atTail = _chamberF.Read(chamber);
        _chamberState += _chamberCoef * (atTail - _chamberState);
        atTail = _chamberState;
        double tailBack = _tailB.Read(tail / drift);
        pressure = 2 * (_chamberArea * atTail + CollectorArea * tailBack) / (_chamberArea + CollectorArea);
        _chamberB.Write(.97 * (pressure - atTail));
        _tailF.Write(pressure - tailBack);

        // Bout ouvert : les graves repartent en arrière, les aigus sortent.
        double exit = _tailF.Read(Steep(tail / drift, _previousTail));
        _previousTail = exit;
        _openState += _openCoef * (exit - _openState);
        double reflected = -.9 * _openState;
        _tailB.Write(reflected);
        return exit + reflected;
    }
}
