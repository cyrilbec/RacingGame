namespace RacingGame.Audio;

/// <summary>
/// Un frein : les plaquettes raclent le disque, au rythme du léger voile de celui-ci, puis le disque chante à basse vitesse quand
/// le frottement l'entretient (<see cref="StickSlip"/>), et l'ensemble grogne juste avant l'arrêt.
/// </summary>
internal sealed class BrakeSynth
{
    private const double DiscShare = .5, TireRadius = .34;
    private readonly int _rate;
    private readonly double _detune;
    private StickSlip _disc, _groan;
    private EngineBiquad _pad;
    private EngineNoise _noise;
    private double _turn, _press;

    public BrakeSynth(int rate, int wheel)
    {
        _rate = rate;
        _detune = 1 + (wheel - 1.5) * .06;
        _noise = new EngineNoise((uint)(52711 + 7177 * wheel));
        _disc = new StickSlip(rate, .1);
        _groan = new StickSlip(rate, .05);
        _pad.BandPass(1900, .5, rate);
    }

    public void Clear()
    {
        _press = 0;
        _disc.Clear();
        _groan.Clear();
    }

    public double Step(double level, double brake01, double wheelMps)
    {
        _press += (brake01 - _press) * 80.0 / _rate;
        if (level <= 0 || _press < .01 || wheelMps < .02) return 0;
        double disc = DiscShare * wheelMps;
        _turn = (_turn + wheelMps / (2 * Math.PI * TireRadius) / _rate) % 1;
        double runout = 1 + .35 * Math.Sin(2 * Math.PI * _turn);
        double rub = _pad.Process(_noise.Next()) * _press * runout * Math.Min(1, disc / 18) * .22;
        double sing = disc < 9 ? _disc.Step(2650 * _detune, disc, .5 * _press * runout, .0015) * Math.Min(1, disc) * (1 - disc / 9) * .09 : 0;
        double groan = wheelMps < 2.5 ? _groan.Step(118 * _detune, disc * .4, _press, .006) * (1 - wheelMps / 2.5) * .14 : 0;
        return level * (rub + sing + groan);
    }
}
