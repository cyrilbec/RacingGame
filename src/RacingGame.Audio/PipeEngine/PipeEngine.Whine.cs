namespace RacingGame.Audio;

/// <summary>Sifflements : pignons, compresseur, turbo avec sa décharge ou son pompage, machine électrique.</summary>
public sealed partial class PipeEngine
{
    private PipeFilter _cabin1 = new(), _cabin2 = new(), _meshNoise = new(), _ventBand = new(), _reverseBand = new();
    private float[] _cabinEcho = [];
    private int _cabinAt, _meshCount, _ventCount;
    private double _mesh, _mesh2, _meshInput, _meshWobble, _shaftOut, _shaftIn, _whineWander, _cabinLow;
    private double _whine, _whine2, _electric, _electricLevel, _whoosh, _surgePhase;

    /// <summary>Engrènements de la pignonnerie et du couple final, d'autant plus forts que l'arbre est chargé.</summary>
    private double GearWhine(double hiss)
    {
        PipeEngineSpec p = _spec;
        double overall = _ratio;
        if (p.GearWhine <= 0 || overall <= 0 || _input <= 1) return 0;
        double ratio = p.Gears[_gear - 1], turnsOut = _input / ratio / (2 * Math.PI), turnsIn = _input / (2 * Math.PI), hz = turnsOut * p.FinalTeeth;
        Advance(ref _shaftOut, turnsOut);
        Advance(ref _shaftIn, turnsIn);
        double wobble = p.GearWhineWobble, rich = p.GearWhineHarmonics;
        double o = _shaftOut * 2 * Math.PI, i = _shaftIn * 2 * Math.PI, runout = wobble * (.3 * Math.Sin(o) + .15 * Math.Sin(2 * o + 1.3) + .12 * Math.Sin(i + .5));
        _meshWobble += (hiss - _meshWobble) * .002;
        Advance(ref _mesh, hz * (1 + wobble * (.003 * _meshWobble + .004 * Math.Sin(o + 2))));
        Advance(ref _mesh2, hz * 1.12 * (1 + .003 * wobble * Math.Sin(i)));
        double a = _mesh * 2 * Math.PI, b = _mesh2 * 2 * Math.PI;
        double load = PipeMath.Clamp(Math.Abs(_shaftTorque) / p.PeakTorqueNm, 0, 1.5), flank = _shaftTorque > 0 ? 1 : p.GearWhineOverrun;
        _whineWander += (hiss * .5 - _whineWander) * 7e-4;
        double sway = PipeMath.Clamp(1 + 9 * wobble * _whineWander, .3, 1.8) * Math.Max(0, 1 + runout);
        double full = p.GearWhineFullRps, fast = Math.Min(p.GearWhineCeiling, Math.Pow(turnsOut / full, turnsOut < full ? p.GearWhineRise : 1.3)), rough = PipeMath.Clamp(1 - hz / 1e3, 0, 1);
        double pull = p.GearWhineFree + (.39 - p.GearWhineFree) * Math.Pow(load, .7) * flank, final = p.GearWhine * p.GearWhineFinal * fast * pull * sway;
        if ((_meshCount++ & 63) == 0) _meshNoise.BandPass(_rate, Math.Min(hz, _rate * .4), 6);
        double grind = _meshNoise.Process(hiss) * p.GearWhine * p.GearWhineBreath * fast * (.08 + .1 * rough + .25 * Math.Pow(1 - Math.Min(1, load), 2)) * PipeMath.Clamp(sway, .5, 1.5);
        double hzIn = turnsIn * (_gear <= p.InputTeeth.Length ? p.InputTeeth[_gear - 1] : p.InputTeethDefault);
        Advance(ref _meshInput, hzIn * (1 + .003 * wobble * Math.Sin(i + 1.7)));
        double c = _meshInput * 2 * Math.PI, fastIn = Math.Min(p.GearWhineCeiling, Math.Pow(hzIn / 1500, 1.3));
        double input = p.GearWhine * p.GearWhineInput * fastIn * Math.Min(1, fast) * pull * (1 + .25 * wobble * Math.Sin(i)) * PipeMath.Clamp(sway, .5, 1.5);
        double overtones = (.08 + .45 * rough) * Math.Sin(2 * a + .4) + (.035 + .35 * rough) * Math.Sin(3 * a + 1.1) + (.05 + .25 * rough) * Math.Sin(4 * a + 2) + .2 * rough * Math.Sin(5 * a + 2.6);
        double tone = final * (Math.Sin(a) + rich * overtones + p.GearWhineSecond * Math.Sin(b)) + input * (Math.Sin(c) + .1 * rich * Math.Sin(2 * c + .9)) + grind;
        // Le carter et la caisse renvoient ce son : deux résonances et un écho très court.
        // L'écho se reboucle : au-delà de sa valeur d'origine il s'emballerait, seules les résonances montent.
        double heard = tone * .6 + p.GearWhineCase * (_cabin1.Process(tone) * 2.2 + _cabin2.Process(tone) * 1.6) + _cabinEcho[_cabinAt] * .45 * Math.Min(1, p.GearWhineCase);
        _cabinEcho[_cabinAt] = (float)(_cabinLow + (heard - _cabinLow) * .35);
        _cabinLow = _cabinEcho[_cabinAt];
        _cabinAt = (_cabinAt + 1) % _cabinEcho.Length;
        return heard * .36;
    }

    private void Advance(ref double turns, double hz)
    {
        turns += hz * _dt;
        if (turns >= 1) turns -= 1;
    }

    private double Induction(in Sample s, double hiss)
    {
        PipeEngineSpec p = _spec;
        double sum = 0, load = s.Load;
        if (p.Induction == PipeInduction.Supercharger && p.Whine > 0)
        {
            double hz = s.Rpm / 60 * 2.8 * 4 * p.WhinePitch;
            Advance(ref _whine, hz);
            Advance(ref _whine2, hz * 1.004);
            double a = _whine * 2 * Math.PI, b = _whine2 * 2 * Math.PI, tone = Math.Sin(a) + load * (.6 * Math.Sin(2 * b) + .35 * Math.Sin(3 * a) + .25 * Math.Sin(4 * b));
            sum += tone * p.Whine * (PipeMath.Clamp((load - .08) / .25, 0, 1) * _driven) * Math.Pow(load, 1.2) * Math.Pow(Math.Min(1, s.Share * 1.1), 2.2) * .16;
        }
        else if (p.Induction == PipeInduction.Turbo) sum += Turbo(load, hiss);
        if (p.ElectricWhine > 0)
        {
            Advance(ref _electric, s.Rpm * .16);
            double a = _electric * 2 * Math.PI;
            // Les efforts magnétiques suivent le couple de la machine : sans déploiement ni récupération, elle se tait.
            _electricLevel += (PipeMath.Clamp(_drive.Hybrid01, 0, 1) - _electricLevel) * _dt / .02;
            sum += (Math.Sin(a) + .12 * Math.Sin(2 * a)) * p.ElectricWhine * _electricLevel * Math.Min(1, s.Share * 1.5) * .022;
        }
        return sum;
    }

    private double Turbo(double load, double hiss)
    {
        PipeEngineSpec p = _spec;
        double spin = _turbo, sum = 0;
        if (p.Whine > 0 && spin > .02)
        {
            Advance(ref _whine, (200 + 3200 * spin) * p.WhinePitch);
            double a = _whine * 2 * Math.PI;
            sum += (Math.Sin(a) + .3 * Math.Sin(2 * a)) * p.Whine * spin * spin * .03;
        }
        _whoosh += .25 * (hiss - _whoosh);
        double air = .3 + .7 * Math.Min(1, load * 1.5), flutter = 0;
        if (_release > .002 && p.BlowOff == PipeBlowOff.Flutter) flutter = Flutter(load, hiss, spin, ref air);
        else if (_release > .002) sum += Vent(load, hiss, spin);
        else _surgeBack = 0;
        return sum + (_whoosh * air * spin * spin * .06 + flutter);
    }

    /// <summary>Pompage : l'air comprimé repasse par la roue du compresseur en va-et-vient (cycle de Greitzer).</summary>
    private double Flutter(double load, double hiss, double spin, ref double air)
    {
        PipeEngineSpec p = _spec;
        double m = PipeMath.Clamp(spin, 0, 1.2), half = .5 * m + .02, rise = .6 * m * m, zero = .15 * m * m, t = _surgeFlow / half - 1;
        double curve = _surgeFlow >= 0 ? zero + rise * (1 + 1.5 * t - .5 * t * t * t) : zero + .5 * rise * (_surgeFlow / half) * (_surgeFlow / half);
        double stiff = 1.5 * (.5 + .5 * m), step = 2 * Math.PI * p.FlutterHz * 1.25 * (.35 + .65 * m) * _dt;
        double drawn = (.06 + 3 * load) * Math.Sqrt(Math.Max(0, _surgePressure)), flow = stiff * (curve - _surgePressure) * step, pressure = (_surgeFlow - drawn) / stiff * step;
        _surgeFlow = PipeMath.Clamp(_surgeFlow + flow, -3, 3);
        _surgePressure = PipeMath.Clamp(_surgePressure + pressure, -.5, 3);
        double back = Math.Max(0, -_surgeFlow), forward = Math.Max(0, _surgeFlow);
        _surgeBack += (back - _surgeBack) * Math.Min(1, _dt / (back > _surgeBack ? .009 : .014));
        bool over = load > .2 || spin < .06;
        _surgeFade += ((over ? 0 : 1) - _surgeFade) * Math.Min(1, _dt / (over ? .06 : .01));
        double fade = _surgeFade;
        air += (.35 + _surgeBack * 1 + forward * .3 - air) * fade;
        double hz = p.FlutterPitchHz * (.3 + .7 * spin);
        if ((_ventCount++ & 63) == 0)
        {
            _ventBand.BandPass(_rate, hz, 5);
            _reverseBand.BandPass(_rate, p.FlutterPitchEndHz, 4);
        }
        Advance(ref _surgePhase, hz);
        double a = _surgePhase * 2 * Math.PI, chirp = Math.Sin(a) + .45 * Math.Sin(2 * a) + .2 * Math.Sin(3 * a) + .1 * Math.Sin(4 * a);
        double tone = _ventBand.Process((_whoosh * .6 + chirp * .25 * _surgeBack) * air * spin * spin) * 4;
        double breath = (hiss - _whoosh) * air * spin * spin * .6 * p.FlutterHiss, thud = _reverseBand.Process(Math.Max(0, -pressure) * 25 * spin);
        double sum = (tone + breath + thud) * Math.Min(1, _releaseStart / .6) * 1.8 * fade * p.BlowOffLevel;
        _turbo *= 1 - _dt / (1 + .6 * (1 - Math.Min(1, back)));
        if (over && fade < .02) _release = 0;
        return sum;
    }

    /// <summary>Soupape de décharge : le conduit se vide à l'air libre, le souffle descend avec la pression.</summary>
    private double Vent(double load, double hiss, double spin)
    {
        PipeEngineSpec p = _spec;
        double full = p.Boost * spin * spin * 1.1, fed = 2.5 * spin * Math.Max(0, 1 - _ventPressure / Math.Max(.05, full)), root = Math.Sqrt(Math.Max(0, _ventPressure));
        _ventPressure = PipeMath.Clamp(_ventPressure + (fed - 6 * _ventOpen * root - 8 * load * root) * _dt, 0, 3);
        double open = load < .12 && _ventPressure > .04 ? 1 : 0;
        _ventOpen += (open - _ventOpen) * Math.Min(1, _dt / (open > _ventOpen ? .025 : .05));
        _jet += (_ventOpen * Math.Pow(_ventPressure, .75) - _jet) * Math.Min(1, _dt / .004);
        if ((_ventCount++ & 63) == 0) _ventBand.BandPass(_rate, 1200 + 3500 * Math.Sqrt(Math.Min(1, _ventPressure / Math.Max(.1, p.Boost))), .6);
        double sum = (_ventBand.Process(hiss) * 2.2 + (hiss - _whoosh) * .35) * _jet * .62 * p.BlowOffLevel;
        if (_ventOpen < .01 && _ventPressure < .02) _release = 0;
        return sum;
    }
}
