namespace RacingGame.Audio;

/// <summary>Une roue sur un sol meuble : glissement (m/s), charge de 0 à 1,5, et part du contact sur l'herbe, le gravier, le sable ou la terre.</summary>
internal readonly record struct SoilContact(double SlideMps, double Load01, double Grass01, double Gravel01, double Sand01);

/// <summary>
/// Une roue sur un sol meuble. Dans le gravier, le pneu laboure (grondement), les cailloux crissent sous lui, une grêle de petits
/// frappe le passage de roue et quelques gros cognent sous le plancher ; l'herbe souffle et cogne sur ses bosses, le sable étouffe tout.
/// Rien n'est joué en boucle : chaque choc est tiré au hasard, au rythme de la vitesse, et fait sonner une tôle amortie, jamais une note.
/// </summary>
internal sealed class LooseGroundSynth
{
    /// <summary>Cailloux par seconde et par roue à 25 m/s : sur le passage de roue, puis sous le plancher.</summary>
    private const double Hail = 1500, Knocks = 38;
    private readonly int _rate;
    private readonly ModalBank _arch, _floor;
    private readonly double _hitK, _knockK, _grindKept;
    private EngineBiquad _grass, _sand, _crunch, _plow, _plowHigh, _archHigh, _floorHigh;
    private EngineNoise _noise;
    private double _hit, _knock, _knockSoft, _grind, _sway, _surge, _live;

    public LooseGroundSynth(int rate, uint seed)
    {
        _rate = rate;
        _noise = new EngineNoise(seed);
        // Passage de roue : plastique ou carbone minces, si amortis qu'ils ne chantent pas.
        _arch = new ModalBank(rate, (230, .0046, .8), (395, .003, 1), (640, .0021, 1), (1050, .0013, 1.5), (1700, .0009, 1.6), (2900, .0006, 1.3));
        _floor = new ModalBank(rate, (61, .03, .8), (104, .022, 1), (183, .013, .9), (310, .008, .6), (520, .005, .35));
        _hitK = 1 - Math.Exp(-2 * Math.PI * 4200 / rate);
        _knockK = 1 - Math.Exp(-2 * Math.PI * 420 / rate);
        _grindKept = Math.Exp(-1 / (.0006 * rate));
        _grass.BandPass(2100, .45, rate);
        _sand.LowPass(850, .6, rate);
        _crunch.BandPass(1900, .5, rate);
        _plow.LowPass(150, .7, rate);
        _plowHigh.HighPass(38, .7, rate);
        // Une tôle poussée toujours du même côté ne rayonne que ses mouvements.
        _archHigh.HighPass(180, .7, rate);
        _floorHigh.HighPass(45, .7, rate);
    }

    /// <summary>Part qui passe par le plancher, à entendre dans l'habitacle.</summary>
    public double Structure { get; private set; }

    public void Clear()
    {
        _arch.Clear();
        _floor.Clear();
        (_hit, _knock, _knockSoft, _grind, _sway, _surge, _live, Structure) = (0, 0, 0, 0, 0, 0, 0, 0);
    }

    public double Step(in SoilContact w, double level, double speedMps)
    {
        double moving = speedMps + .6 * w.SlideMps, pace = Math.Min(2, moving / 25), load = level * w.Load01, loose = w.Gravel01 + w.Grass01 + w.Sand01;
        if (loose * load * pace > 1e-4) _live = .3 * _rate;
        else if (--_live < 0) { Structure = 0; return 0; }

        double white = _noise.Next();
        _sway += (_noise.Next() - _sway) * Math.Min(.5, 6 * moving / _rate);
        // Le pneu s'enfonce et ressort : la gerbe va et vient, plusieurs fois par seconde.
        _surge += (_noise.Next() - _surge) * Math.Min(.5, .9 * moving / _rate);
        double uneven = Math.Clamp(1 + 9 * _sway, .2, 2.5), spray = Math.Clamp(1 + 14 * _surge, .35, 2.2), stones = w.Gravel01 * load;

        double hail = 0, knock = 0;
        if (_noise.Unit() < (Hail * w.Gravel01 + .06 * Hail * w.Sand01) * pace * spray / _rate) hail = Hit(.2, 1.55) * load * Math.Pow(pace, .7);
        if (_noise.Unit() < Knocks * w.Gravel01 * pace * spray / _rate) knock = Hit(.5, 1.1) * load * Math.Pow(pace, .7);
        if (_noise.Unit() < 2600 * w.Gravel01 * pace / _rate) _grind = Math.Min(3, _grind + Hit(.35, 1.2));
        _hit += (hail - _hit) * _hitK;
        double arch = _archHigh.Process(_arch.Process(_hit));
        double crunch = _crunch.Process(white * _grind) * stones * Math.Sqrt(pace) * uneven;
        _grind *= _grindKept;
        double plow = _plowHigh.Process(_plow.Process(_noise.Next())) * stones * pace * spray;
        double blades = _grass.Process(white) * w.Grass01 * load * pace * uneven * .4;
        double sand = _sand.Process(white) * w.Sand01 * load * pace * uneven * .22;

        // Bosses du terrain : la caisse talonne, environ tous les mètres.
        double bump = _noise.Unit() < loose * moving / 1.1 / _rate ? load * Math.Min(1.3, pace) * _noise.Unit() : 0;
        _knock += (knock + bump - _knock) * _knockK;
        _knockSoft += (_knock - _knockSoft) * _knockK;
        double floor = _floorHigh.Process(_floor.Process(_knockSoft));
        Structure = floor + PlowGain * plow + .3 * arch;
        return ArchGain * arch + CrunchGain * crunch + .5 * PlowGain * plow + .3 * floor + blades + sand;
    }

    private const double PlowGain = 1.6, ArchGain = 1.1, CrunchGain = .7;

    /// <summary>Force d'un caillou : la plupart sont petits, quelques-uns bien plus gros.</summary>
    private double Hit(double mean, double spread) => mean * Math.Pow(-Math.Log(Math.Max(1e-4, _noise.Unit())), spread);
}
