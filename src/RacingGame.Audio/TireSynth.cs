namespace RacingGame.Audio;

/// <summary>Ce qu'une roue fait entendre : crissement de 0 à 1, vitesse de glissement (m/s), charge de 0 à 1 et part de contact revêtu.</summary>
public readonly record struct TireSoundState(double Squeal01, double SlideMps, double Load01, double Paved01, double Wet01);

/// <summary>
/// Un pneu : roulement large bande qui monte avec la vitesse, frottement de la gomme qui glisse, puis crissement accroché-glissé
/// quand toute l'empreinte glisse. Un seul thread, sans allocation.
/// </summary>
internal sealed class TireSynth
{
    private readonly int _rate;
    private readonly double _detune;
    private EngineBiquad _roll, _rollTop, _scrub, _body;
    private EngineNoise _noise;
    private double _phase, _wander, _flutter, _grain, _squeal, _slide, _load, _paved, _rollHz;

    public TireSynth(int rate, int wheel)
    {
        _rate = rate;
        _detune = 1 + (wheel - 1.5) * .035;
        _noise = new EngineNoise((uint)(7919 + 104729 * wheel));
        _scrub.BandPass(420, .7, rate);
        _body.HighPass(90, .7, rate);
    }

    public void Clear() => _squeal = _slide = _load = 0;

    public double Step(CarSynthSpec s, in TireSoundState w, double speedMps)
    {
        double k = 60.0 / _rate;
        _squeal += (w.Squeal01 - _squeal) * k;
        _slide += (w.SlideMps - _slide) * k;
        _load += (w.Load01 - _load) * k;
        _paved += (w.Paved01 * (1 - .6 * w.Wet01) - _paved) * k;
        // Le roulement reste un grondement : au-dessus de sa bande il s'efface vite et ne couvre pas les aigus du moteur.
        if (_rollHz != s.RollHz) { _rollHz = s.RollHz; _roll.BandPass(_rollHz, .6, _rate); _rollTop.LowPass(2 * _rollHz, .6, _rate); }

        double white = _noise.Next(), speed = Math.Min(1.4, speedMps / 70);
        double level = _load * _paved;
        double rolling = _rollTop.Process(_roll.Process(white)) * s.Roll * .3 * speed * Math.Sqrt(speed) * (.4 + .6 * _load) * _paved;

        double slide = Math.Clamp((_slide - .4) / 6, 0, 1);
        _grain += (_noise.Next() - _grain) * 180 / _rate;
        double scrub = _scrub.Process(white) * s.Scrub * .65 * slide * level * Math.Max(0, 1 + 12 * _grain);
        if (_squeal < 1e-4) return _body.Process(rolling + scrub);

        // Accroché-glissé : note instable, plus haute quand la gomme glisse vite, plus grave sous la charge.
        _wander += (_noise.Next() - _wander) * 60 / _rate;
        _flutter += (_noise.Next() - _flutter) * 700 / _rate;
        double hz = s.SquealHz * _detune * (.85 + .35 * Math.Min(1, _slide / 12)) * (1.1 - .2 * _load) * (1 + .9 * _wander + .25 * _flutter);
        _phase = (_phase + Math.Clamp(hz, 80, 6000) / _rate) % 1;
        double a = 2 * Math.PI * _phase;
        double voice = Math.Tanh(1.6 * (Math.Sin(a) + .45 * Math.Sin(2 * a + .5) + .25 * Math.Sin(3 * a + 1.1) + .5 * white * _squeal));
        double squeal = voice * s.Squeal * .11 * _squeal * Math.Max(0, 1 + 8 * _grain);
        return _body.Process(rolling + scrub + squeal);
    }
}
