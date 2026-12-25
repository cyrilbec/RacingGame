namespace RacingGame.Audio;

/// <summary>Cylindres : allumages et détonations, bouffée d'échappement, aspiration et bruit du bloc.</summary>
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
            _pressure[c] = _charged[c] > 0 ? _charged[c] * Expansion(s.ExhaustOpen) * _slowBurn[c] : -.02 * (1 - .6 * s.Effort);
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

        s.Intake += IntakeLift(at, IntakeOpenDeg - s.IntakeAdvance * .7, IntakeCloseDeg + s.IntakeAdvance * .7) * (push > 0 ? push : 0) * (.3 + .7 * s.Load) * s.Breath * s.IntakeGain;
        if (at < 180) s.Block += _charged[c] * Expansion(at) / _slowBurn[c];
        // La compression avant le point mort haut s'entend aussi dans le bloc.
        if (at >= 540) s.Block += .3 * s.Effort * Expansion(720 - at);
    }

    /// <summary>Nouveau cycle d'un cylindre : il allume, ou envoie son essence détoner dans l'échappement.</summary>
    private void Fire(int c, in Sample s)
    {
        PipeEngineSpec p = _spec;
        _openJitter[c] = 3 * _noise.Next() + _late[c];
        double given = _drive.Strength[_firingRank[c]];
        bool cut = given < .02;
        double charge = s.Quiet ? _charge : 1;
        if (s.Combustion && !cut && _noise.Unit() < (s.Overrun ? .3 * charge : 1))
        {
            double strength = s.Quiet ? .1 + .35 * _charge : s.Effort * (.35 + .65 * _charge);
            _charged[c] = strength * given;
            // Une combustion lente laisse plus de pression à l'ouverture de la soupape ; une rapide cogne davantage dans le bloc.
            _slowBurn[c] = PipeMath.Clamp(1 + .07 * _drive.BurnLagDeg[_firingRank[c]], .5, 2.5);
            // Injection puis basculement du piston sous la pression.
            Tap(.5 + .9 * _charged[c] / _slowBurn[c]);
            return;
        }
        _charged[c] = 0;
        if (s.Overrun && s.Rpm > p.IdleRpm * 1.5 && p.Pops > 0 && _popWait <= 0)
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
    }
}
