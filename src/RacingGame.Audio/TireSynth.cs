namespace RacingGame.Audio;

/// <summary>
/// Ce qu'une roue fait entendre : part de l'empreinte qui glisse (0 à 1), vitesse de glissement (m/s), charge de 0 à 1,5, part de
/// contact revêtu et mouillé ; puis le vibreur, le sol meuble, le frein et le méplat, nuls par défaut.
/// </summary>
public readonly record struct TireSoundState(double Squeal01, double SlideMps, double Load01, double Paved01, double Wet01)
{
    public double Kerb01 { get; init; }
    /// <summary>Pas et hauteur des dents du vibreur, en mètres.</summary>
    public double KerbPitchMeters { get; init; } = .3;
    public double KerbHeightMeters { get; init; } = .006;
    public double Grass01 { get; init; }
    public double Gravel01 { get; init; }
    /// <summary>Sable et terre.</summary>
    public double Sand01 { get; init; }
    /// <summary>Pression de freinage de la roue, de 0 à 1.</summary>
    public double Brake01 { get; init; }
    public double FlatSpotMm { get; init; }
}

/// <summary>
/// Un pneu sur la route : roulement, gomme qui racle, et crissement né du frottement. Trois pavés de la bande de roulement collent
/// et glissent (<see cref="StickSlip"/>) sur une route rugueuse et se répondent par la carcasse : le crissement s'installe, change de
/// hauteur et s'éteint avec la charge et la vitesse, sans note jouée d'avance. S'y ajoutent vibreur, sol meuble et frein.
/// </summary>
internal sealed class TireSynth
{
    private const int Blocks = 3, Retune = 64;
    private const double TreadDamping = .002, TextureMeters = .012;
    private static readonly double[] Pitch = [1, 1.045, 1.52], Share = [1, .75, .35];
    private readonly int _rate;
    private readonly double _detune;
    private readonly StickSlip[] _tread = new StickSlip[Blocks];
    private readonly KerbSynth _kerb;
    private readonly LooseGroundSynth _ground;
    private readonly BrakeSynth _brake;
    private readonly ModalBank _sidewall;
    private EngineBiquad _roll, _rollTop, _scrub, _body;
    private EngineNoise _noise;
    private double _wander, _grain, _texture, _squeal, _slide, _load, _paved, _rollHz, _carcass, _speed;
    private int _retune;

    public TireSynth(int rate, int wheel)
    {
        _rate = rate;
        _detune = 1 + (wheel - 1.5) * .035;
        _noise = new EngineNoise((uint)(7919 + 104729 * wheel));
        for (int i = 0; i < Blocks; i++) _tread[i] = new StickSlip(rate);
        _kerb = new KerbSynth(rate, (uint)(15485863 + 32452843 * wheel));
        _ground = new LooseGroundSynth(rate, (uint)(49979687 + 6700417 * wheel));
        _brake = new BrakeSynth(rate, wheel);
        _sidewall = new ModalBank(rate, (186, .02, .5), (430, .008, .3));
        _body.HighPass(90, .7, rate);
    }

    /// <summary>Ce que la suspension transmet à la caisse, sans passer par l'air.</summary>
    public double Structure { get; private set; }

    public void Clear()
    {
        (_squeal, _slide, _load, _carcass, Structure) = (0, 0, 0, 0, 0);
        for (int i = 0; i < Blocks; i++) _tread[i].Clear();
        _sidewall.Clear();
        _kerb.Clear();
        _ground.Clear();
        _brake.Clear();
    }

    public double Step(CarSynthSpec s, in TireSoundState w, double speedMps)
    {
        double k = 60.0 / _rate;
        _squeal += (w.Squeal01 - _squeal) * k;
        _slide += (w.SlideMps - _slide) * k;
        _load += (w.Load01 - _load) * k;
        _paved += (w.Paved01 * (1 - .6 * w.Wet01) - _paved) * k;
        _speed += (speedMps - _speed) * k;
        // Le roulement reste un grondement : au-dessus de sa bande il s'efface vite et ne couvre pas les aigus du moteur.
        if (_rollHz != s.RollHz) { _rollHz = s.RollHz; _roll.BandPass(_rollHz, .6, _rate); _rollTop.LowPass(2 * _rollHz, .6, _rate); }
        // Plus la gomme racle vite, plus le grain de la route défile et plus le son s'éclaircit.
        if (--_retune < 0) { _retune = Retune; _scrub.BandPass(Math.Min(300 + 45 * _slide, 2200), .6, _rate); }

        double white = _noise.Next(), speed = Math.Min(1.4, _speed / 70);
        double rolling = _rollTop.Process(_roll.Process(white)) * s.Roll * .3 * speed * Math.Sqrt(speed) * (.4 + .6 * _load) * _paved;

        double slide = Math.Clamp((_slide - .4) / 6, 0, 1);
        _grain += (_noise.Next() - _grain) * 180 / _rate;
        double scrub = _scrub.Process(white) * s.Scrub * .42 * slide * _load * _paved * Math.Max(0, 1 + 12 * _grain);
        double air = _body.Process(rolling + scrub + Squeal(s, white));

        double kerb = _kerb.Step(in w, s.Kerb, _speed), ground = _ground.Step(in w, s.Loose, _speed);
        Structure = _kerb.Structure + _ground.Structure;
        return air + kerb * .8 + ground + _brake.Step(s.Brakes, w.Brake01, Math.Max(0, _speed - _slide));
    }

    /// <summary>Crissement : il ne part que si la part qui glisse porte assez de charge pour vaincre l'amortissement de la gomme.</summary>
    private double Squeal(CarSynthSpec s, double white)
    {
        double press = _squeal * _load * _paved;
        if (press < .004 && Math.Abs(_carcass) < 1e-5) { _carcass = 0; return 0; }
        _wander += (_noise.Next() - _wander) * 9 / _rate;
        // Le grain de la route, vu à la vitesse du glissement, secoue la pression.
        double bright = Math.Min(.35, _slide / TextureMeters / _rate);
        _texture += (white - _texture) * bright;
        double rough = Math.Clamp(1 + .5 * _texture / Math.Sqrt(bright / 2 + 1e-4), .1, 2);
        double hz = Math.Clamp(s.SquealHz * _detune * (1.12 - .2 * Math.Min(1.4, _load)) * (1 + 3.5 * _wander), 100, .12 * _rate), sum = 0;
        for (int i = 0; i < Blocks; i++) sum += Share[i] * _tread[i].Step(hz * Pitch[i], Math.Max(0, _slide - _carcass), press * rough, TreadDamping);
        // La carcasse renvoie une part du mouvement aux pavés, qui s'accordent ou se brouillent.
        _carcass = .6 * _sidewall.Process(sum * .02);
        return (sum + 1.5 * _carcass) * s.Squeal * .26 * Math.Min(1, .25 + _slide / 8) * Math.Min(1, 3 * press);
    }
}
