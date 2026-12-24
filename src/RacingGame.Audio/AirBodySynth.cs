namespace RacingGame.Audio;

/// <summary>
/// Air et caisse : souffle du vent sur la carrosserie (deux côtés indépendants), sifflement en dérive, cliquetis des panneaux et
/// coups de suspension. Un seul thread, sans allocation.
/// </summary>
internal sealed class AirBodySynth
{
    private const double ReferenceMps = 70, ShakeOnsetMps = .12, ThumpOnsetMps = .35;
    private readonly int _rate;
    private readonly ModalBank _panels, _shell;
    private readonly EngineBiquad[] _low = new EngineBiquad[2], _high = new EngineBiquad[2];
    private EngineBiquad _whistle;
    private EngineNoise _noise = new(60013);
    private double _air, _yaw, _shake, _gust, _windHz, _whistleHz, _peak;
    private int _retune;
    private bool _armed = true;

    public AirBodySynth(int rate)
    {
        _rate = rate;
        _panels = new ModalBank(rate, (236, .02, .5), (512, .014, .5), (930, .01, .45), (1630, .007, .35), (2740, .005, .3));
        _shell = new ModalBank(rate, (58, .05, 1), (92, .035, .6), (168, .02, .3));
    }

    public void Clear()
    {
        _air = _shake = _peak = 0;
        _panels.Clear(); _shell.Clear();
    }

    /// <summary>Un échantillon : vent à gauche et à droite, puis caisse.</summary>
    public void Step(CarSynthSpec s, double airMps, double yawRad, double shakeMps, out double windLeft, out double windRight, out double body)
    {
        _air += (airMps - _air) * 8 / _rate;
        _yaw += (Math.Clamp(yawRad, -.5, .5) - _yaw) * 8 / _rate;
        _shake += (shakeMps - _shake) * 200 / _rate;
        double v = Math.Min(1.4, _air / ReferenceMps);
        if (--_retune < 0 || _windHz != s.WindHz)
        {
            // La hauteur suit la vitesse ; recalculée tous les 512 échantillons.
            (_retune, _windHz) = (512, s.WindHz);
            for (int i = 0; i < 2; i++)
            {
                _low[i].LowPass(s.WindHz * (.35 + .65 * v), .5, _rate);
                _high[i].BandPass(s.WindHz * 3.2 * (.4 + .6 * v), .6, _rate);
            }
            _whistleHz = 900 + 1500 * v;
            _whistle.BandPass(_whistleHz, 14, _rate);
        }
        _gust += (_noise.Next() - _gust) * 12 / _rate;
        double level = s.Wind * v * v * Math.Sqrt(v) * Math.Clamp(1 + 60 * _gust * (.4 + 2 * Math.Abs(_yaw)), .3, 2);
        double l = _noise.Next(), r = _noise.Next();
        double whistle = _whistle.Process(l + r) * s.Whistle * level * (.4 + 6 * Math.Abs(_yaw));
        // Le côté sous le vent est plus turbulent.
        windLeft = (_low[0].Process(l) * .8 + _high[0].Process(l) * .35) * level * (1 - .6 * _yaw) + whistle;
        windRight = (_low[1].Process(r) * .8 + _high[1].Process(r) * .35) * level * (1 + .6 * _yaw) + whistle;

        // Panneaux : chocs au hasard, d'autant plus fréquents que la suspension travaille.
        double agitation = Math.Clamp((_shake - ShakeOnsetMps) / .8, 0, 1), hit = 0;
        if (agitation > 0 && _noise.Unit() < agitation * 90 / _rate) hit = agitation * (.3 + .7 * _noise.Unit());
        // Coup franc : la vitesse de suspension passe un maximum.
        double thump = 0;
        _peak = Math.Max(_peak, _shake);
        if (_armed && _peak > ThumpOnsetMps && _shake < .85 * _peak) (thump, _armed) = (Math.Min(1, _peak / 1.2), false);
        if (_shake < .6 * ThumpOnsetMps) (_peak, _armed) = (_shake, true);
        body = _panels.Process(hit * s.Rattle) * .25 + _shell.Process(thump * s.Thump) * .5;
    }
}
