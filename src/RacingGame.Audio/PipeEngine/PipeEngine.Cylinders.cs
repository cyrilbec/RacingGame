namespace RacingGame.Audio;

/// <summary>Cylindres : allumages, ratés et détonations, bouffée d'échappement, aspiration et couple.</summary>
public sealed partial class PipeEngine
{
    private void Cylinder(int c, ref Sample s)
    {
        PipeEngineSpec p = _spec;
        double at = _theta - _angle[c];
        if (at < 0) at += p.CycleDeg;
        at *= s.StrokeScale;
        double before = _previous[c], push = Math.Sin(at * PipeMath.Rad);
        _previous[c] = at;
        if (at < before - 360) Fire(c, in s);

        double opens = s.ExhaustOpen + _openJitter[c];
        if (before < opens && at >= opens)
        {
            _pressure[c] = _charged[c] > 0 ? _charged[c] * Expansion(s.ExhaustOpen) : -.02 * (1 - .6 * s.Effort);
            _crack[c] = s.CrackGain * _pressure[c];
            _tick += .5;
            Tap(.45);
        }
        if (before < IntakeOpenDeg && at >= IntakeOpenDeg)
        {
            _tick += .3;
            Tap(.35);
        }

        // Le cylindre se vide d'un coup à l'ouverture, puis le piston chasse le reste.
        double lift = ExhaustLift(at - _openJitter[c], s.OpenRamp, s.ExhaustOpen), blow = _pressure[c] * lift;
        _pressure[c] -= blow * _blowdown;
        double piston = at > 180 && at < 360 ? lift * -push * (.004 + .01 * s.Effort) * s.Breath : 0;
        double flow = blow + piston + _crack[c] * lift;
        _crack[c] *= _crackDecay;
        double gas = flow + _noise.Next() * lift * (blow * .22 + 3e-4 * s.Effort * s.Breath);
        _headerOut[_bank[c]] += _header[c].Process(gas * 9);

        if (_huff > .002 && at > IntakeOpenDeg - 20 && at < IntakeOpenDeg + 40) s.Intake += _huff * (.6 + .5 * _noise.Next()) * .012;
        s.Intake += IntakeLift(at, IntakeOpenDeg - s.IntakeAdvance * .7, IntakeCloseDeg + s.IntakeAdvance * .7) * (push > 0 ? push : 0) * (.3 + .7 * s.Load) * s.Breath * s.IntakeGain;
        if (at < 180)
        {
            double burnt = _charged[c] * Expansion(at);
            s.Block += burnt;
            s.Push += burnt * push;
        }
        if (at >= 540 || at < 180)
        {
            double squeezed = .3 * s.Effort * Expansion(at >= 540 ? 720 - at : at);
            s.Squeeze += squeezed * push;
            if (at >= 540) s.Block += squeezed;
        }
    }

    /// <summary>Nouveau cycle d'un cylindre : il allume, rate, ou envoie son essence détoner dans l'échappement.</summary>
    private void Fire(int c, in Sample s)
    {
        PipeEngineSpec p = _spec;
        double load = s.Load, overlap = s.Overlap;
        _fired |= 1 << c;
        _openJitter[c] = 3 * _noise.Next() + _late[c];
        bool cut = s.Bang ? _cut : s.Rpm > s.Top;
        double charge = s.Quiet ? _charge : 1;
        int rotor = p.CycleDeg > 720 ? c / 3 : -1;
        double fresh = overlap > 0 ? PipeMath.Clamp(1 - _plenum * (1.1 + .4 * _noise.Unit()), 0, 1) : 1;
        bool misses;
        if (rotor >= 0)
        {
            double clean = 1 - _plenum * 1.25;
            if (overlap > 0 && !_missing && clean < .3 + .08 * _hunt) _missing = true;
            if (_missing && (overlap <= 0 || clean > .62 + .08 * _hunt)) _missing = false;
            misses = _missing;
            if (overlap > 0) _plenum *= .9;
        }
        else misses = overlap > 0 && _wet[c] < .5 && fresh < .3 + .2 * _noise.Unit();
        if (overlap > 0) _hunt += (1.5 * _noise.Next() - _hunt) * .025;

        if (s.Combustion && !cut && !misses && _noise.Unit() < (s.Overrun ? .3 * charge : 1))
        {
            double spread = .08 + .22 * p.IdleRough * (1 - load) * (1 - load) + .5 * (1 - charge);
            double strength = s.Quiet ? .1 + .35 * _charge : s.Effort * (.35 + .65 * _charge);
            double mixture = (.3 + .7 * fresh) * (1 + .6 * _wet[c]) * (rotor >= 0 && _wet[c] > .5 ? 1.4 : 1);
            _wet[c] = 0;
            _charged[c] = strength * mixture * (1 + spread * _noise.Next()) * _filling[c];
            // Injection puis basculement du piston sous la pression.
            Tap(.5 + .9 * _charged[c]);
            if (overlap > 0)
            {
                double back = overlap * Math.Min(1.6, _charged[c] / s.Effort);
                _plenum = Math.Min(1.2, _plenum + (rotor >= 0 ? .25 : 1) * back);
                _huff = Math.Max(_huff, back);
            }
            return;
        }
        _charged[c] = 0;
        if (misses && s.Combustion && !cut)
        {
            _wet[c] = 1;
            _missed |= 1 << c;
            if (rotor < 0) _plenum *= .5;
            else for (int k = rotor * 3; k < rotor * 3 + 3; k++) _wet[k] = 1;
            if (rotor >= 0 && p.Pops > 0 && _popWait <= 0 && _noise.Unit() < .12 * p.Pops)
            {
                double size = .15 + .2 * _noise.Unit();
                Detonate(size, (.7 + 4.5 * size) * p.PopThump * .7, s.Rpm, s.ExhaustOpen);
                _popWait = PipeMath.Round(.03 * _rate);
            }
        }
        else if (cut && _controls.LaunchRpm > 0 && p.TwoStep && _popWait <= 0 && _noise.Unit() < .6)
        {
            double size = .75 + .25 * _noise.Unit();
            Detonate(size, (.7 + 4.5 * size) * 1.3, s.Rpm, s.ExhaustOpen);
            _popMax = 1;
            _popWait = PipeMath.Round((.035 + .03 * _noise.Unit()) * _rate);
        }
        else if (s.Overrun && s.Rpm > p.IdleRpm * 1.5 && p.Pops > 0 && _popWait <= 0)
        {
            double fade = Math.Exp(-_liftTime / .7) + .012 * s.Share;
            double chance = p.Pops * p.PopRate * (1 + 1.5 * p.PopBang) * ((.03 + .09 * s.Share) * fade * (1 + 4 * _popCluster) + .35 * _cutBurst);
            if (_noise.Unit() >= chance) return;
            double size = Math.Min(1, Math.Pow(_noise.Unit(), 1.6) + .35 * _cutBurst + p.PopBang * (.5 + .5 * _noise.Unit()));
            Detonate(size, (.7 + 4.5 * size) * p.PopThump * (.6 + .4 * p.Pops) * (1 + .6 * p.PopBang), s.Rpm, s.ExhaustOpen);
            _popCluster = Math.Min(1, _popCluster + .35);
            _popWait = PipeMath.Round((.004 + .01 * _noise.Unit()) * (1 + 3 * p.PopBang) * _rate);
        }
    }

    /// <summary>Détonation demandée de l'extérieur, de force 0 à 1.</summary>
    public void Pop(double size) => Detonate(Math.Clamp(size, .05, 1), (.7 + 4.5 * Math.Clamp(size, .05, 1)) * _spec.PopThump, Rpm, ExhaustOpenDeg);

    /// <summary>L'essence imbrûlée détone quand la soupape l'aura lâchée dans l'échappement.</summary>
    private void Detonate(double size, double level, double rpm, double opens)
    {
        PipePop pop = _pops[0];
        foreach (PipePop free in _pops)
        {
            if (free.Active) continue;
            pop = free;
            break;
        }
        pop.Start(_rate, size, level, _spec, _noise, PipeMath.Round(opens / 360 * 60 * _rate / Math.Max(300, rpm)));
        _popCount++;
        _popMax = Math.Max(_popMax, size);
    }
}
