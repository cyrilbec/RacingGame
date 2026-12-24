namespace RacingGame.Audio;

/// <summary>État de la voiture pour les sons hors moteur. <see cref="ShakeMps"/> : plus grande vitesse de suspension.</summary>
public struct CarSoundState
{
    public double InputRpm, ShaftTorqueNm, SpeedMps, AirMps, AirYawRad, ShakeMps, Knock;
    public int Gear;
    public TireSoundState FrontLeft, FrontRight, RearLeft, RearRight;
}

/// <summary>
/// Sons de la voiture hors moteur, échantillon par échantillon : boîte, pneus, air et caisse, que <see cref="CarSynth"/>
/// joue dans le jeu. Un seul thread, sans allocation après construction.
/// </summary>
public sealed class CarSoundCore
{
    private readonly CarSynthSpec _spec;
    private readonly GearboxRatios _ratios;
    private readonly TransmissionSynth _gearbox;
    private readonly TireSynth[] _tires;
    private readonly AirBodySynth _air;
    private EngineBiquad _muffleLeft, _muffleRight, _windLeft, _windRight, _whineTone;

    public CarSoundCore(CarSynthSpec spec, GearboxRatios ratios, int rate)
    {
        (_spec, _ratios) = (spec, ratios);
        _gearbox = new TransmissionSynth(rate);
        _tires = [new(rate, 0), new(rate, 1), new(rate, 2), new(rate, 3)];
        _air = new AirBodySynth(rate);
        _muffleLeft.LowPass(900, .6, rate);
        _muffleRight.LowPass(900, .6, rate);
        _whineTone.LowPass(1700, .6, rate);
        _windLeft.LowPass(1100, .6, rate);
        _windRight.LowPass(1100, .6, rate);
    }

    /// <summary>Son vu du dehors, sur une voie.</summary>
    public double Outside { get; private set; }
    public double CabinLeft { get; private set; }
    public double CabinRight { get; private set; }
    /// <summary>Part des chocs de roue transmise par la suspension ; réduite quand une autre voix joue déjà la vibration de la caisse.</summary>
    public double StructureShare { get; set; } = 1;

    /// <summary>Part des pignons (chant et cliquetis à vide), de 0 à 1 ; les chocs de la boîte restent.</summary>
    public double GearShare { get; set; } = 1;

    public void Shift(double strength, bool down) => _gearbox.Shift(strength, down);

    public void Clear()
    {
        _gearbox.Clear();
        _air.Clear();
        foreach (TireSynth tire in _tires) tire.Clear();
    }

    public void Step(in CarSoundState c)
    {
        double gears = _gearbox.Step(_spec, _ratios, c.InputRpm, c.Gear, c.ShaftTorqueNm, c.Knock) * GearShare;
        double fl = _tires[0].Step(_spec, in c.FrontLeft, c.SpeedMps), fr = _tires[1].Step(_spec, in c.FrontRight, c.SpeedMps);
        double rl = _tires[2].Step(_spec, in c.RearLeft, c.SpeedMps), rr = _tires[3].Step(_spec, in c.RearRight, c.SpeedMps);
        _air.Step(_spec, c.AirMps, c.AirYawRad, c.ShakeMps, out double windLeft, out double windRight, out double body);

        // Le plancher et la cloison arrêtent l'aigu des dents : dedans, la boîte grogne plus qu'elle ne siffle.
        double box = _whineTone.Process(gears) * .45 + _gearbox.Shock;
        double open = _spec.OpenCockpit, gain = _spec.Gain;
        // Dehors : les pneus d'abord ; la boîte et la caisse restent en retrait.
        Outside = gain * ((fl + fr + rl + rr) * .8 + gears * .6 + _gearbox.Shock * .6 + body * .3 + (windLeft + windRight) * .08);
        // Dedans : pneus et vent étouffés par la coque, boîte et caisse par les fixations rigides.
        double left = fl * .8 + rl * .7 + (fr + rr) * .2, right = fr * .8 + rr * .7 + (fl + rl) * .2;
        left = _muffleLeft.Process(left) * (1 - .5 * open) * 1.3 + left * (.12 + .5 * open);
        right = _muffleRight.Process(right) * (1 - .5 * open) * 1.3 + right * (.12 + .5 * open);
        double shell = .3 * StructureShare * (_tires[0].Structure + _tires[1].Structure + _tires[2].Structure + _tires[3].Structure);
        double shellLeft = shell + .5 * StructureShare * (_tires[0].Structure + _tires[2].Structure), shellRight = shell + .5 * StructureShare * (_tires[1].Structure + _tires[3].Structure);
        double airLeft = _windLeft.Process(windLeft) * (1 - open) + windLeft * (.15 + 1.1 * open);
        double airRight = _windRight.Process(windRight) * (1 - open) + windRight * (.15 + 1.1 * open);
        CabinLeft = gain * (left + airLeft * .9 + box * 1.05 + body + shellLeft);
        CabinRight = gain * (right + airRight * .9 + box * .95 + body + shellRight);
    }
}
