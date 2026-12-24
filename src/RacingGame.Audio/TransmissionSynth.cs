namespace RacingGame.Audio;

/// <summary>Rapports de la boîte, lus du bloc physique du véhicule.</summary>
public sealed record GearboxRatios(double[] Forward, double Reverse, double Final)
{
    public static GearboxRatios Default { get; } = new([3.1, 2.2, 1.75, 1.45, 1.22, 1.04], 3, 3.8);
    public double Of(int gear) => gear < 0 ? Reverse : gear == 0 || Forward.Length == 0 ? 0 : Forward[Math.Min(gear, Forward.Length) - 1];
}

/// <summary>
/// Boîte de course : chant grave du pont et sifflement des pignons, à leur fréquence d'engrènement (régime de l'arbre fois nombre
/// de dents). Jamais une note pure : le contact des dents tremble, souffle et bat avec les arbres, et suit le couple. Puis
/// cliquetis quand rien ne plaque les dents, claquement des crabots, souffle du vérin et secousse de l'arbre à chaque rapport.
/// Un seul thread, sans allocation.
/// </summary>
internal sealed class TransmissionSynth
{
    private const double FullTorqueNm = 450, EngageSeconds = .018, JoltLevel = .9;
    private readonly int _rate;
    private readonly ModalBank _dogs, _housing;
    private EngineBiquad _case1, _case2, _case3, _rattleTone, _airTone, _body, _finalBreath, _gearBreath, _joltTone;
    private EngineNoise _noise = new(4021);
    private double _mesh, _shaft, _output, _final, _load, _drive, _gearGain, _teeth = 24, _strike, _strikeIn = -1, _air, _airDecay, _torque, _tremble, _wander;
    private int _tick;

    public TransmissionSynth(int rate)
    {
        _rate = rate;
        _case1.Peak(720, 2.5, 5, rate);
        _case2.Peak(1650, 3, 7, rate);
        _case3.Peak(2900, 3, 5, rate);
        _dogs = new ModalBank(rate, (74, .035, .9), (310, .022, .5), (870, .016, .45), (1720, .011, .4), (2950, .008, .3), (4700, .005, .2));
        _housing = new ModalBank(rate, (95, .03, .5), (240, .02, .4));
        _rattleTone.BandPass(2100, .9, rate);
        _airTone.BandPass(3800, .5, rate);
        _airDecay = Math.Exp(-1 / (.045 * rate));
        _body.HighPass(120, .7, rate);
        _joltTone.BandPass(48, .8, rate);
    }

    /// <summary>Chocs et secousse du dernier échantillon, à part du chant des dents.</summary>
    public double Shock { get; private set; }

    /// <summary>Passage de rapport : le vérin part, puis les crabots claquent.</summary>
    public void Shift(double strength, bool down)
    {
        _air = 1;
        _strike = Math.Clamp(strength, .2, 1) * (down ? .8 : 1);
        _strikeIn = EngageSeconds * _rate;
    }

    public void Clear()
    {
        _load = _gearGain = _air = _torque = _tremble = _wander = 0;
        _strikeIn = -1;
        _dogs.Clear(); _housing.Clear();
    }

    public double Step(CarSynthSpec s, GearboxRatios box, double inputRpm, int gear, double torqueNm, double knock = 0)
    {
        double ratio = box.Of(gear), rps = Math.Clamp(inputRpm, 0, 25000) / 60;
        _torque += (torqueNm - _torque) * 400 / _rate;
        double load = Math.Min(1.2, Math.Abs(_torque) / FullTorqueNm);
        _load += (Math.Pow(load, .8) - _load) * 200 / _rate;
        _drive += ((_torque >= 0 ? 1 : 0) - _drive) * 100 / _rate;
        _gearGain += ((ratio > 0 ? 1 : 0) - _gearGain) * 120 / _rate;
        if (ratio > 0) _teeth = Math.Max(8, Math.Round(s.GearTeeth / (1 + ratio)));

        // Le contact des dents n'est jamais régulier : niveau et hauteur tremblent, et battent à la vitesse des arbres.
        double noise = _noise.Next(), output = ratio > 0 ? rps / ratio : 0;
        _tremble += (noise - _tremble) * 45 / _rate;
        _wander += (_noise.Next() - _wander) * 90 / _rate;
        double inputTurn = 2 * Math.PI * _shaft, outputTurn = 2 * Math.PI * _output;
        double finalHz = output * s.FinalTeeth, gearHz = rps * _teeth;
        _shaft = (_shaft + rps / _rate) % 1;
        _output = (_output + output / _rate) % 1;
        _final = (_final + finalHz * (1 + .03 * _wander + .004 * Math.Sin(outputTurn)) / _rate) % 1;
        _mesh = (_mesh + gearHz * (1 + .03 * _tremble + .003 * Math.Sin(inputTurn + 1)) / _rate) % 1;
        if ((_tick++ & 63) == 0)
        {
            _finalBreath.BandPass(Math.Max(60, finalHz), 5, _rate);
            _gearBreath.BandPass(Math.Max(60, gearHz), 7, _rate);
        }
        double rough = Math.Clamp(1 + 14 * _tremble, .3, 1.8) * (1 + .28 * Math.Sin(outputTurn) + .14 * Math.Sin(inputTurn + .5));
        double side = .55 + .45 * _drive, pull = (.08 + .92 * _load) * side * _gearGain;
        // Plus les dents défilent vite, plus elles chantent ; en bas le son est riche, en haut il s'épure.
        double finalLevel = Math.Min(1.3, Math.Pow(finalHz / 1000, 1.4)), gearLevel = Math.Min(1.2, Math.Pow(gearHz / 2200, 1.4));
        double rich = Math.Clamp(1.1 - finalHz / 1300, .08, 1) * (.4 + .6 * s.GearStraight);
        double a = 2 * Math.PI * _final, m = 2 * Math.PI * _mesh;
        double final = (Math.Sin(a) + rich * (.5 * Math.Sin(2 * a + .9) + .35 * Math.Sin(3 * a + 1.7) + .2 * Math.Sin(4 * a + .3))) * pull;
        double gears = (Math.Sin(m) + .25 * s.GearStraight * Math.Sin(2 * m + .6)) * pull;
        double whine = s.FinalWhine * finalLevel * rough * (final + _finalBreath.Process(noise) * (.15 * _gearGain + .9 * pull)) +
            s.GearWhine * .5 * gearLevel * rough * (gears * .7 + _gearBreath.Process(noise) * (.15 * _gearGain + 1.4 * pull));

        // À vide, les dents se renvoient d'un flanc à l'autre à chaque à-coup du moteur.
        double loose = 1 - Math.Min(1, _load * 4), beat = Math.Max(0, Math.Sin(2 * Math.PI * _shaft));
        double rattle = _rattleTone.Process(_noise.Next()) * beat * beat * loose * s.GearRattle * Math.Min(1, rps / 25) * .35;

        // Jeu rattrapé : les dents se cognent, plus sourdement que les crabots.
        double hit = knock * .6 * s.ShiftJolt;
        if (_strikeIn >= 0 && --_strikeIn < 0) hit += _strike * s.ShiftLevel;
        _air *= _airDecay;
        double burst = _airTone.Process(_noise.Next()) * _air * s.ShiftAir * .5;
        // Le carter colore le chant ; les crabots le font sonner en bloc.
        double tone = _case3.Process(_case2.Process(_case1.Process(whine)));
        // La torsion de l'arbre secoue les fixations : coup sourd quand le couple tombe ou revient, puis vibration du rebond.
        double jolt = _joltTone.Process(_torque / FullTorqueNm) * s.ShiftJolt;
        Shock = (_dogs.Process(hit) + _housing.Process(hit)) * .35 + burst * .3 + jolt * JoltLevel;
        return _body.Process(tone * .08 + rattle * .25);
    }
}
