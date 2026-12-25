namespace RacingGame.Audio;

/// <summary>Autour de la voiture : vent et pneus entendus à bord.</summary>
public sealed partial class PipeEngine
{
    private readonly double[] _pink = new double[7];
    private PipeFilter _windLow = new(), _windMid = new(), _windHigh = new(), _windGlass = new(), _tyre = new();
    private int _windCount;
    private double _windWander, _windWanderMid, _windWanderLow, _windLevel, _windLeft, _windRight, _gust, _rumble, _glass, _tyrePhase;

    private void Wind(out double left, out double right)
    {
        PipeEngineSpec p = _spec;
        double kmh = _speed * 3.6, white = _noise.Next();
        double[] k = _pink;
        k[0] = .99886 * k[0] + white * .0555179;
        k[1] = .99332 * k[1] + white * .0750759;
        k[2] = .969 * k[2] + white * .153852;
        k[3] = .8665 * k[3] + white * .3104856;
        k[4] = .55 * k[4] + white * .5329522;
        k[5] = -.7616 * k[5] - white * .016898;
        double pink = (k[0] + k[1] + k[2] + k[3] + k[4] + k[5] + k[6] + white * .5362) * .11;
        k[6] = white * .115926;
        if ((_windCount++ & 63) == 0)
        {
            double dt = 64 / _rate;
            void Wander(ref double x, double seconds) => x += (_noise.Next() - x) * dt / seconds;
            Wander(ref _windWander, .35);
            Wander(ref _windWanderMid, .8);
            Wander(ref _windWanderLow, 1.6);
            Wander(ref _windLevel, .5);
            Wander(ref _windLeft, .9);
            Wander(ref _windRight, .9);
            _gust *= 1 - dt / .6;
            if (_noise.Next() > .985 - .01 * Math.Min(1, kmh / 200)) _gust = Math.Min(1, _gust + .5 + .5 * Math.Abs(_noise.Next()));
            double fast = Math.Sqrt(Math.Max(.2, kmh / 120));
            _windLow.BandPass(_rate, PipeMath.Clamp(170 * fast * (1 + .18 * _windWanderLow), 100, 600), 2.2);
            _windMid.BandPass(_rate, PipeMath.Clamp(520 * fast * (1 + .22 * _windWanderMid), 250, 1600), 3.5);
            _windHigh.BandPass(_rate, PipeMath.Clamp(1250 * fast * (1 + .3 * _windWander + .15 * _gust), 500, 4200), 6);
            _windGlass.BandPass(_rate, 240 + 60 * _windWanderLow, 1.8);
            _tyre.BandPass(_rate, PipeMath.Clamp(110 + 1.2 * kmh, 110, 420), 1.2);
        }
        double level = p.Wind * Math.Pow(Math.Min(1, kmh / 320), 3) * (.75 + .25 * _windLevel + .6 * _gust);
        double low = _windLow.Process(pink), mid = _windMid.Process(pink), high = _windHigh.Process(pink), wind;
        if (p.OpenAir)
        {
            _rumble += (pink - _rumble) * .012;
            wind = (low * 2.6 + mid * 2.2 + high * 1.3 * (.6 + .4 * _gust) + Math.Tanh(_rumble * 6) * .5) * level * 1.1;
        }
        else
        {
            _glass += (low * 2.2 + mid * 1.2 + _windGlass.Process(pink) * 2.5 - _glass) * .09;
            wind = (_glass * 1.4 + mid * .25) * level * .9;
        }
        _tyrePhase += PipeMath.Clamp(30 + .6 * kmh, 30, 150) / _rate * 2 * Math.PI;
        if (_tyrePhase > Math.PI) _tyrePhase -= 2 * Math.PI;
        double road = p.Wind * Math.Min(1, kmh / 220) * (p.OpenAir ? .45 : .4) * (.85 + .15 * _windLevel);
        double tyres = (_tyre.Process(pink) * 2 + .12 * Math.Sin(_tyrePhase)) * road * .4;
        left = wind * (1 + .25 * _windLeft) + tyres;
        right = wind * (1 + .25 * _windRight) + tyres;
    }
}
