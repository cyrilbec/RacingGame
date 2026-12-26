namespace RacingGame.Audio;

/// <summary>Du gaz au micro : détonations, échappement, admission, bloc, saturation de la prise de son et habitacle.</summary>
public sealed partial class PipeEngine
{
    // Résonances d'un habitacle fermé : fréquence, facteur de qualité, niveau à pleine fermeture en dB.
    private static readonly (double Hz, double Q, double Db)[] Formants = [(42, 1.8, 6), (205, 2.6, 8), (400, 3.5, 7), (550, 4.5, 6), (750, 4.5, 6)];
    private static readonly double BalanceDepth = (Math.Pow(10, 8 / 20.0) - 1) / (Math.Pow(10, 8 / 20.0) + 1);

    private readonly PipeOutlet[] _outlet = [new(), new()];
    private readonly PipeTube _intake = new();
    private readonly PipePop[] _pops = [new(), new(), new(), new(), new(), new(), new(), new(), new(), new(), new(), new()];
    private readonly PipeRoom _room;
    private readonly PipeFilter[][] _formants = [new PipeFilter[5], new PipeFilter[5]];
    private readonly double[] _formantLow = new double[2], _dcIn = new double[2], _dcOut = new double[2], _openIn = new double[3], _openOut = new double[3], _clip = new double[2], _popLow = new double[2], _turboLow = new double[2];
    private PipeFilter _body = new(), _body2 = new();
    private double _cabinNow = -1, _intakeLow, _intakeCoefficient, _blockLow, _blockCoefficient, _turboCoefficient, _tick;
    private double _thump, _thumpDue, _thumpPhase, _thumpHz = 80, _thumpWanted = 80;
    private int _driftCount;
    private double _driftA, _driftB, _driftPhase;

    private void ConfigureSound()
    {
        _cabin1.BandPass(_rate, 820, 2.5);
        _cabin2.BandPass(_rate, 1650, 3);
        _cabinEcho = new float[PipeMath.Round(_rate * .0043)];
        _body.LowPass(_rate, 110, .75);
        _body2.LowPass(_rate, 240, .7);
        _turboCoefficient = PipeMath.LowPass(2200, _rate);
        _intakeCoefficient = PipeMath.LowPass(900, _rate);
        _blockCoefficient = PipeMath.LowPass(140, _rate);
    }

    /// <summary>La température des gaz bouge sans cesse : l'accord des tubes aussi.</summary>
    private void DriftPipes()
    {
        if ((++_driftCount & 3) != 0) return;
        double dt = 4 * BlockSize / _rate;
        _driftA += (_noise.Next() - _driftA) * dt / .6;
        _driftB += (_noise.Next() - _driftB) * dt / 2.5;
        _driftPhase += dt * .23;
        double stretch = 1 + .006 * _driftA + .01 * _driftB + .004 * Math.Sin(_driftPhase * 2 * Math.PI), warm = Warm(dt);
        for (int i = 0; i < _count; i++) _header[i].Stretch(stretch * warm);
        _outlet[0].Stretch(stretch * warm);
        _outlet[1].Stretch(1 / stretch * warm);
        _intake.Stretch(1 + .008 * _driftB);
    }

    private void Listen(in Sample s, out float left, out float right)
    {
        PipeEngineSpec p = _spec;
        double thump = Pops(out double popA, out double popB), gasA = _headerOut[0], gasB = p.Banks > 1 ? _headerOut[1] : gasA, gas = gasA + gasB;
        if (p.Induction == PipeInduction.Turbo)
        {
            // La turbine lisse les bouffées.
            if (p.Banks > 1)
            {
                _turboLow[0] += _turboCoefficient * (gasA - _turboLow[0]);
                _turboLow[1] += _turboCoefficient * (gasB - _turboLow[1]);
                (gasA, gasB) = (_turboLow[0] * .55, _turboLow[1] * .55);
            }
            else
            {
                _turboLow[0] += _turboCoefficient * (gas - _turboLow[0]);
                gasA = gasB = _turboLow[0] * .45;
            }
        }
        gasA += popA;
        gasB += p.Banks > 1 ? popB : popA;
        if (p.Banks > 1 && p.BankBalance != 0)
        {
            double side = PipeMath.Clamp(p.BankBalance, -1, 1) * BalanceDepth, even = 1 / Math.Sqrt(1 + side * side);
            gasA *= (1 + side) * even;
            gasB *= (1 - side) * even;
        }
        double bend = ShockSeconds * _rate * p.Realism.Shock;
        double outA = Buzz(Jet(_outlet[0].Process(gasA, s.Load, bend), 0), 0, s.Load), outB = Buzz(Jet(_outlet[1].Process(gasB, s.Load, bend), 1), 1, s.Load), boom = _body2.Process(_body.Process(gas)) * .55 * p.Body;

        double hiss = _noise.Next();
        _intakeLow += _intakeCoefficient * (hiss * s.Intake - _intakeLow);
        double intake = (_intake.Process(_intakeLow) + _intakeLow) * .08;
        _blockLow += _blockCoefficient * (s.Block - _blockLow);
        double valves = _tick * hiss * .012 * (1 - s.Breath) * (1 - s.Breath);
        _tick *= _tickDecay;
        double whine = GearWhine(hiss), extra = Induction(in s, hiss);
        double bay = _blockLow * 1.2 + intake + valves + Mechanics(s.Rpm) + (gasA + gasB) * .02 + extra;

        (_exhaustOut, _sideOut, _bayOut) = (Open((outA + outB) * .55 + boom * .3, 0), Open((outA - outB) * .5, 1), Open(bay * .9 + whine * p.GearWhineOutside, 2));

        double mic = p.Mic, windL = 0, windR = 0;
        if (p.Wind > 0 && _speed > .5) Wind(out windL, out windR);
        double outside = 1 - .75 * mic, engine = .35 + .65 * mic, near = p.Banks > 1 ? .7 : .6;
        whine *= .45 + .55 * mic;
        var (farA, farB) = Far(outA, outB);
        double l = (outA * near + farB * (1 - near)) * outside + bay * engine + boom + whine + windL;
        double r = (outB * near + farA * (1 - near)) * outside + bay * engine + boom + whine + windR;
        if (p.Cabin > 0)
        {
            if (p.Cabin != _cabinNow) SetCabin(p.Cabin);
            l = ThroughCabin(l, 0, p.Cabin);
            r = ThroughCabin(r, 1, p.Cabin);
            double trim = Trim((l + r) * .5);
            l += trim;
            r += trim;
        }
        _room.Process((l + r) * .5, out double roomL, out double roomR);
        l += (float)roomL * p.Room;
        r += (float)roomR * p.Room;
        Microphone(ref l, ref r);
        double felt = thump * (.5 + .5 * (1 - mic)) * p.Master * OutputGain;
        left = (float)Math.Tanh(Saturate(Centre(l, 0), 0) + felt);
        right = (float)Math.Tanh(Saturate(Centre(r, 1), 1) + felt);
    }

    /// <summary>Détonations de chaque banc, et le coup sourd ressenti dans la caisse.</summary>
    private double Pops(out double a, out double b)
    {
        PipeEngineSpec p = _spec;
        a = b = 0;
        foreach (PipePop pop in _pops)
        {
            if (!pop.Active) continue;
            double x = pop.Process();
            if (pop.Bank == 0 || p.Banks == 1) a += x;
            else b += x;
            if (pop.JustLit <= 0) continue;
            // La caisse repart de son repos : un coup pris en pleine oscillation claquerait.
            if (_thump + _thumpDue < .01) (_thumpPhase, _thumpHz) = (0, _thumpWanted);
            _thumpDue = Math.Min(_thumpDue + pop.JustLit * (.3 + .7 * pop.Size) * p.PopThump * p.PopWhump * .07, .6);
            _thumpWanted = (55 + 50 * (1 - pop.Size) + 20 * _meshWobble) * Math.Sqrt(p.PopPitch);
        }
        double arrived = _thumpDue * Math.Min(1, _dt / .003);
        _thumpDue -= arrived;
        _thump += arrived;
        _thumpHz += (_thumpWanted - _thumpHz) * (_dt / .02);
        _thumpPhase += _thumpHz * _dt;
        if (_thumpPhase >= 1) _thumpPhase -= 1;
        _thump *= 1 - _dt / .045;
        if (p.PopTone != 0)
        {
            _popLow[0] += (a - _popLow[0]) * .1;
            _popLow[1] += (b - _popLow[1]) * .1;
            double tilt = 1 + 1.5 * p.PopTone;
            a = _popLow[0] * (2 - tilt) + (a - _popLow[0]) * tilt;
            b = _popLow[1] * (2 - tilt) + (b - _popLow[1]) * tilt;
        }
        return _thump * Math.Sin(_thumpPhase * 2 * Math.PI);
    }

    private void SetCabin(double cabin)
    {
        foreach (PipeFilter[] ear in _formants)
            for (int i = 0; i < ear.Length; i++)
            {
                ear[i] = new PipeFilter();
                ear[i].Peak(_rate, Formants[i].Hz, Formants[i].Q, Formants[i].Db * cabin);
            }
        _cabinNow = cabin;
    }

    private double ThroughCabin(double x, int ear, double cabin)
    {
        PipeFilter[] filters = _formants[ear];
        for (int i = 0; i < filters.Length; i++) x = filters[i].Process(x);
        double low = _formantLow[ear] += (x - _formantLow[ear]) * .3;
        return (low + (x - low) * (1 - .45 * cabin)) / (1 + .2 * cabin);
    }

    /// <summary>À l'air libre, le débit moyen des gaz ne s'entend pas : seules ses variations sortent.</summary>
    private double Open(double x, int source)
    {
        double y = x - _openIn[source] + .995 * _openOut[source];
        (_openIn[source], _openOut[source]) = (x, y);
        return y;
    }

    private double Centre(double x, int ear)
    {
        double y = x - _dcIn[ear] + .995 * _dcOut[ear];
        (_dcIn[ear], _dcOut[ear]) = (x, y);
        return y;
    }

    /// <summary>Prise de son poussée : les crêtes sont écrêtées par rapport au niveau du moment, puis arrondies.</summary>
    private double Saturate(double x, int ear)
    {
        PipeEngineSpec p = _spec;
        if (p.Clip <= 0) return Math.Tanh(x * p.Master * OutputGain);
        double size = Math.Abs(x), held = _clip[ear];
        _clip[ear] = size > held ? held + (size - held) * .02 : held + (size - held) * 3e-4;
        double peak = Math.Max(.001, _clip[ear]), edge = peak * (1 - .8 * p.Clip);
        return Math.Tanh(PipeMath.Clamp(x, -edge, edge) * Math.Pow(peak / edge, .8) * p.Master * OutputGain);
    }
}
