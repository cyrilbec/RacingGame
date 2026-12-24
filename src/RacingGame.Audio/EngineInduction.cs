namespace RacingGame.Audio;

public enum InductionKind { None, Turbo, Supercharger }

public enum BlowOffKind { None, Vent, Flutter }

public enum ExhaustValveMode { Open, Closed, Rpm }

/// <summary>
/// Suralimentation : turbo lancé par le débit des gaz (ou par la pression que publie la simulation), compresseur mécanique lié
/// au vilebrequin, soupape de décharge au lever de pied, et sifflement de la récupération électrique. Un seul thread.
/// </summary>
internal sealed class EngineInduction
{
    private const double BladePassHz = 1500, BladePassRangeHz = 8500, SuperchargerOrder = 9.2, RecoveryOrder = 15.5;
    private EngineSynthSpec _spec = new();
    private EngineBiquad _whoosh, _vent, _flutterHiss;
    private EngineNoise _noise = new(771);
    private int _rate = 48000;
    private double _speed, _boost, _phase, _wobble, _recoveryPhase, _load;
    private double _release, _releaseTime, _chop, _tone;
    private bool _armed;

    /// <summary>Pression de suralimentation, en part de <see cref="EngineSynthSpec.BoostBar"/>.</summary>
    public double Boost01 => _boost;

    public void Configure(EngineSynthSpec spec, int rate)
    {
        (_spec, _rate) = (spec, rate);
        _whoosh.BandPass(3200, .7, rate);
        _vent.BandPass(3600, .5, rate);
        _flutterHiss.BandPass(2200, .8, rate);
    }

    public void Clear() => _speed = _boost = _release = _load = 0;

    /// <summary>Un échantillon ; <paramref name="boostBar"/> est la pression publiée, ou NaN pour la calculer ici.</summary>
    public double Step(double rpm, double share, double load, double boostBar)
    {
        double sound = 0;
        _load += (load - _load) * 40.0 / _rate;
        if (_spec.Induction == InductionKind.Turbo) sound = Turbo(share, load, boostBar);
        else if (_spec.Induction == InductionKind.Supercharger) sound = Supercharger(rpm, share);
        else _boost = 0;

        if (_spec.RecoveryWhine > 0)
        {
            // Machine électrique engrenée sur le vilebrequin : pleine en traction comme en récupération.
            _recoveryPhase = (_recoveryPhase + rpm / 60 * RecoveryOrder / _rate) % 1;
            double a = 2 * Math.PI * _recoveryPhase;
            sound += _spec.RecoveryWhine * .09 * Math.Min(1, share * 1.5) * (.35 + .65 * Math.Abs(2 * _load - 1)) * (Math.Sin(a) + .3 * Math.Sin(2 * a + .4));
        }
        return sound;
    }

    private double Turbo(double share, double load, double boostBar)
    {
        // Le débit lance la turbine ; elle prend ses tours plus vite qu'elle ne les perd.
        double wanted = double.IsNaN(boostBar) ? Math.Clamp(share * (.12 + 1.6 * load), 0, 1)
            : Math.Sqrt(Math.Clamp(boostBar / Math.Max(.05, _spec.BoostBar), 0, 1));
        double seconds = double.IsNaN(boostBar) ? Math.Max(.02, _spec.TurboLagSeconds * (wanted > _speed ? 1 : 2)) : .05;
        _speed += (wanted - _speed) / (seconds * _rate);
        double before = _boost;
        _boost = double.IsNaN(boostBar) ? _speed * _speed * Math.Clamp(_load * 1.5, 0, 1) : _speed * _speed;

        // Papillon refermé sous pression : la soupape de décharge s'ouvre, ou le compresseur pompe.
        if (_load > .6 && before > .25) _armed = true;
        if (_armed && _load < .3)
        {
            _armed = false;
            _release = Math.Max(.3, _speed);
            _releaseTime = _chop = 0;
        }

        _wobble += .0004 * (_noise.Next() - _wobble);
        _phase = (_phase + _spec.WhinePitch * (BladePassHz + BladePassRangeHz * _speed) * (1 + _wobble * .4) / _rate) % 1;
        double a = 2 * Math.PI * _phase, spool = _speed * _speed;
        double sound = _spec.Whine * .07 * spool * (Math.Sin(a) + .15 * Math.Sin(2 * a)) + _whoosh.Process(_noise.Next()) * _spec.Whine * .10 * spool * (.3 + .7 * _load);
        if (_release <= 0 || _spec.BlowOff == BlowOffKind.None) return sound;

        _releaseTime += 1.0 / _rate;
        double level = _spec.BlowOffLevel * _release * _spec.BoostBar / (.5 + _spec.BoostBar);
        if (_spec.BlowOff == BlowOffKind.Vent)
        {
            double envelope = Math.Min(1, _releaseTime / .012) * Math.Exp(-_releaseTime / (.08 + .16 * _release));
            if (_releaseTime > 1.2) _release = 0;
            return sound + _vent.Process(_noise.Next()) * envelope * level * 1.5;
        }

        // Pompage : le flux s'inverse par à-coups, de plus en plus graves et espacés.
        double progress = _releaseTime / Math.Max(.1, _spec.FlutterSeconds);
        if (progress >= 1) { _release = 0; return sound; }
        _chop += _spec.FlutterHz * (1 - .35 * progress) / _rate;
        double beat = _chop % 1, gate = Math.Min(1, beat / .06) * Math.Exp(-beat * 4.5);
        double hz = _spec.FlutterPitchHz * Math.Pow(_spec.FlutterPitchEndHz / _spec.FlutterPitchHz, progress) * (1 - .25 * beat);
        _tone = (_tone + hz / _rate) % 1;
        double body = Math.Sin(2 * Math.PI * _tone) * .6 + _flutterHiss.Process(_noise.Next()) * _spec.FlutterHiss * 1.6;
        return sound + body * gate * level * (1 - progress) * (1 - .5 * progress);
    }

    private double Supercharger(double rpm, double share)
    {
        double wanted = Math.Min(1, .15 + share) * (.25 + .75 * _load);
        _boost += (wanted - _boost) * 20.0 / _rate;
        _phase = (_phase + _spec.WhinePitch * rpm / 60 * SuperchargerOrder / _rate) % 1;
        double a = 2 * Math.PI * _phase;
        return _spec.Whine * .13 * _boost * Math.Min(1, share * 2) * (Math.Sin(a) + .45 * Math.Sin(2 * a + .7) + .2 * Math.Sin(3 * a + 1.9))
            + _whoosh.Process(_noise.Next()) * _spec.Whine * .03 * _boost;
    }
}
