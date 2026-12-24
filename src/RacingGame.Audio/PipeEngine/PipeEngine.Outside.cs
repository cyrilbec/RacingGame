namespace RacingGame.Audio;

/// <summary>Autour de la voiture : vent et pneus à bord, passage devant un micro au bord de la piste.</summary>
public sealed partial class PipeEngine
{
    /// <summary>Anneau : longueur des lignes droites et rayon des virages, en mètres.</summary>
    public const double OvalStraight = 200, OvalRadius = 60;
    /// <summary>Un tour de l'anneau, en mètres.</summary>
    public const double OvalLap = 2 * OvalStraight + 2 * Math.PI * OvalRadius;
    /// <summary>Distance du micro à la piste, en mètres.</summary>
    public const double MicDistance = 20;
    private const int FlyMask = 65535;

    private readonly double[] _pink = new double[7];
    private PipeFilter _windLow = new(), _windMid = new(), _windHigh = new(), _windGlass = new(), _tyre = new();
    private int _windCount;
    private double _windWander, _windWanderMid, _windWanderLow, _windLevel, _windLeft, _windRight, _gust, _rumble, _glass, _tyrePhase;

    private readonly float[] _fly = new float[FlyMask + 1];
    private PipeScene _sceneNow = PipeScene.Onboard;
    private int _flyAt, _flyFilled;
    private double _flyLow, _flyShadow, _travelled, _carX, _carY, _heading;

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

    private void ChangeScene(PipeScene scene)
    {
        if (scene == _sceneNow) return;
        Array.Clear(_fly);
        (_travelled, _flyAt, _flyLow, _flyFilled, _sceneNow) = (0, 0, 0, 0, scene);
        PlaceCar();
    }

    private void PlaceCar()
    {
        if (_sceneNow == PipeScene.Flyby) (_carX, _carY, _heading) = (-150 + _travelled, 0, 0);
        else if (_sceneNow == PipeScene.Oval) (_carX, _carY, _heading) = OnOval(_travelled - OvalStraight / 2);
    }

    /// <summary>Position et cap sur l'anneau, à <paramref name="meters"/> du bout de la première ligne droite.</summary>
    public static (double X, double Y, double Heading) OnOval(double meters)
    {
        const double half = OvalStraight / 2, bend = Math.PI * OvalRadius;
        double s = meters % OvalLap;
        if (s < 0) s += OvalLap;
        if (s < OvalStraight) return (-half + s, 0, 0);
        s -= OvalStraight;
        if (s < bend)
        {
            double a = s / OvalRadius;
            return (half + OvalRadius * Math.Sin(a), -OvalRadius + OvalRadius * Math.Cos(a), -a);
        }
        s -= bend;
        if (s < OvalStraight) return (half - s, -2 * OvalRadius, Math.PI);
        double b = (s - OvalStraight) / OvalRadius;
        return (-half - OvalRadius * Math.Sin(b), -OvalRadius - OvalRadius * Math.Cos(b), Math.PI - b);
    }

    /// <summary>Le son part de la voiture et met son temps à venir : l'effet Doppler naît de la distance qui change.</summary>
    private void Trackside(double outA, double outB, double bay, double boom, out float left, out float right)
    {
        _travelled += _speed * _dt;
        PlaceCar();
        double dx = -_carX, dy = MicDistance - _carY, distance = Math.Min(450, Math.Sqrt(dx * dx + dy * dy));
        double behind = .5 - .5 * ((Math.Cos(_heading) * dx + Math.Sin(_heading) * dy) / distance), exhaust = (outA + outB) * .5;
        _flyShadow += (exhaust - _flyShadow) * PipeMath.LowPass(1200, _rate);
        double emitted = (bay * .9 + _flyShadow * .4) * (1 - behind) + (exhaust * 1.1 + bay * .25) * behind + boom * .3;
        _fly[_flyAt] = (float)emitted;
        double delay = distance / PipeMath.SoundSpeed * _rate, at = _flyAt - delay, floor = Math.Floor(at), part = at - floor;
        int i = (int)floor + FlyMask + 1;
        double a = _fly[i & FlyMask], b = _fly[(i + 1) & FlyMask], x = a + (b - a) * part;
        _flyAt = (_flyAt + 1) & FlyMask;
        if (_flyFilled < delay)
        {
            double ready = _flyFilled / delay;
            x = x * ready + emitted * (1 - ready);
        }
        if (_flyFilled < 1e7) _flyFilled++;
        _flyLow += (x - _flyLow) * PipeMath.LowPass(14e3 / (1 + distance / 20), _rate);
        x = _flyLow * Math.Pow(Math.Min(1, 20 / distance), .8) * 2.8;
        double pan = (Math.Atan2(_carX, Math.Max(1, dy)) + Math.PI / 2) / 2, l = x * Math.Cos(pan), r = x * Math.Sin(pan);
        _room.Process(x * .5, out double roomL, out double roomR);
        left = (float)Saturate(Centre(l + (float)roomL * .12, 0), 0);
        right = (float)Saturate(Centre(r + (float)roomR * .12, 1), 1);
    }
}
