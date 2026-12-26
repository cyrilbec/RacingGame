namespace RacingGame.Audio;

/// <summary>Cylindres : allumages et détonations, bouffée d'échappement, aspiration et bruit du bloc.</summary>
public sealed partial class PipeEngine
{
    // Essence imbrûlée, en charges d'un cylindre : ce qu'il en faut pour détoner, et pour la plus grosse détonation.
    private const double LeastFuel = 3, FullFuel = 22;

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
            // Papillon refermé, le film en trop brûle mal.
            Smoulder(_bank[c], .5 * Math.Max(0, _film - s.Load), true, in s);
            return;
        }
        _charged[c] = 0;
        // Allumage coupé, toute la charge part à l'échappement ; injection coupée, seulement ce que les conduits évaporent.
        Smoulder(_bank[c], cut && _drive.IgnitionCut ? s.Load : s.Overrun ? _film : .25 * _film, false, in s);
    }

    /// <summary>
    /// Essence imbrûlée d'un banc : chaque allumage manqué en ajoute, les gaz en chassent une part, et le reste détone d'un coup quand
    /// il y en a assez, surtout si un cylindre rallumé (<paramref name="relit"/>) lui envoie ses gaz brûlants.
    /// </summary>
    private void Smoulder(int bank, double fuel, bool relit, in Sample s)
    {
        PipeEngineSpec p = _spec;
        double pool = _unburnt[bank] = _unburnt[bank] * .97 + 2 * p.Pops * fuel, least = LeastFuel * (1 + 3 * p.PopBang);
        if (pool <= least || !s.Alive || s.Rpm < p.IdleRpm * 1.5) return;
        if (_noise.Unit() >= p.PopRate * (pool / least - 1) * (relit ? .5 : .08)) return;
        double size = PipeMath.Clamp(pool / FullFuel * (.6 + .6 * _noise.Unit()) + .3 * p.PopBang * _noise.Unit(), .08, 1);
        Detonate(size, Loudness(size), s.Rpm, s.ExhaustOpen, bank);
        _unburnt[bank] = 0;
    }

    private double Loudness(double size) => (.7 + 4.5 * size) * _spec.PopThump;

    /// <summary>Détonation demandée de l'extérieur, de force 0 à 1.</summary>
    public void Pop(double size) => Detonate(Math.Clamp(size, .05, 1), Loudness(Math.Clamp(size, .05, 1)), Rpm, ExhaustOpenDeg, _noise.Unit() < .5 ? 0 : 1);

    /// <summary>L'essence imbrûlée détone quand la soupape l'aura lâchée dans l'échappement.</summary>
    private void Detonate(double size, double level, double rpm, double opens, int bank)
    {
        PipePop pop = _pops[0];
        foreach (PipePop free in _pops)
        {
            if (free.Active) continue;
            pop = free;
            break;
        }
        pop.Start(_rate, size, level, bank, _spec, _noise, PipeMath.Round(opens / 360 * 60 * _rate / Math.Max(300, rpm)));
    }
}
