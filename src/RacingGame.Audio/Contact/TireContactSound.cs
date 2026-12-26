using RacingGame.Physics.Contracts;

namespace RacingGame.Audio;

/// <summary>
/// Un pneu entendu à partir des efforts de la physique, en pascals à un mètre.
/// <para>Crissement : la gomme de l'empreinte est une couche élastique, d'épaisseur et de raideur connues, qui accroche et glisse sur
/// la route. Son frottement baisse quand elle glisse plus vite ; tant que cette baisse l'emporte sur les pertes de la gomme, elle
/// entre en vibration. Le début, la hauteur et la fin du crissement en découlent.</para>
/// <para>S'y ajoutent le raclement (une part fixe de la puissance dissipée), le roulement, et les secousses de la charge verticale :
/// dents de vibreur, méplats, bosses et réceptions.</para>
/// </summary>
internal sealed class TireContactSound
{
    private const int Blocks = 4;
    private const double RubberDensity = 1150, AirDensity = 1.2, SoundSpeed = 343, StickMps = .06, TextureM = .008;
    /// <summary>La gomme est plus raide à la cadence du crissement qu'aux mouvements lents que règle la physique (estimation).</summary>
    private const double FastStiffening = 1.6, ReferenceC = 80, HalvingC = 60;
    /// <summary>
    /// Sous une aspérité, l'échauffement fait chuter le frottement bien plus que sur l'empreinte entière, seule chute que règle la
    /// physique (estimation).
    /// </summary>
    private const double LocalFade = 2.5;
    /// <summary>Le coin d'air entre pneu et route renforce le son, comme un pavillon.</summary>
    private const double Horn = 3;
    /// <summary>Niveau d'un sol meuble à un mètre de la roue, puis sous le plancher (Pa, estimations).</summary>
    private const double LoosePa = 14, FloorPa = 5;
    /// <summary>Plus courte longueur d'un coin de dent ou de joint (m), arrondi par la gomme (estimation).</summary>
    private const double CornerM = .012;
    /// <summary>Part de la puissance de frottement rendue en bruit (estimation).</summary>
    private const double ScrubEfficiency = 2.5e-6;
    private static readonly double[] Detune = [.95, 1.0, 1.035, 1.08], Pressure = [.75, 1.2, 1.2, .85];

    private readonly int _rate;
    private readonly double _dt, _kept;
    private readonly TireAcoustics _tire;
    private readonly ContactSoundSpec _spec;
    private readonly double[] _x = new double[Blocks], _v = new double[Blocks], _rough = new double[Blocks];
    private readonly double[] _beltX = new double[Belt.Length], _beltV = new double[Belt.Length];
    private readonly ModalPanel _carcass;
    private readonly LooseGroundSynth _ground;
    private BandNoise _scrub, _belt, _hiss, _rumble, _cavityLow, _cavityHigh;
    private EngineBiquad _soft, _loadA, _loadB, _slapA, _slapB, _slapHigh;
    private EngineNoise _noise;
    private SoilContact _soil;

    // Valeurs interpolées entre deux pas de la physique.
    private double _load, _slide, _tread, _loadStep, _slideStep, _treadStep, _lastLoad;
    private int _left;
    private bool _known;
    // Valeurs refaites à chaque pas.
    private double _omega = 3000, _push, _grip, _sliding, _scrubPa, _rollPa, _roughAlpha = .1, _roughGain = 1, _slowLoad, _paved;
    // Montée de charge en cours, puis claquement du coin qu'elle annonce.
    private double _rise, _steepest, _slap, _slapLeft, _slapLength = 1;

    /// <summary>Modes de la ceinture dans le plan de la route : fréquence (Hz), amortissement, masse (kg).</summary>
    private static readonly (double Hz, double Damping, double Mass)[] Belt = [(72, .1, 4.4), (165, .08, 3.2), (310, .07, 2.4)];

    public TireContactSound(int rate, int wheel, in TireAcoustics tire, ContactSoundSpec spec)
    {
        (_rate, _dt, _tire, _spec, _kept) = (rate, 1.0 / rate, tire, spec, Math.Max(.35, 1 - LocalFade * (1 - tire.KineticShare)));
        _noise = new EngineNoise((uint)(7919 + 104729 * wheel));
        _ground = new LooseGroundSynth(rate, (uint)(49979687 + 6700417 * wheel));
        // Modes radiaux du pneu et de la jante sous un choc.
        _carcass = ModalPanel.Of(rate, new(85, .15, 4.4, .1), new(134, .1, 3.5, .1), new(217, .08, 3, .09), new(352, .07, 2.6, .07),
            new(585, .06, 2.2, .05), new(990, .05, 2, .035), new(1720, .04, 2, .02));
        _belt.Tune(820, .6, rate);
        _hiss.Tune(1900, .7, rate);
        _rumble.Tune(130, .7, rate);
        _soft.LowPass(5200, .6, rate);
        _loadA.LowPass(430, .54, rate);
        _loadB.LowPass(430, 1.31, rate);
        _slapA.LowPass(430, .54, rate);
        _slapB.LowPass(430, 1.31, rate);
        // Une coque ne rayonne rien d'audible en dessous.
        _slapHigh.HighPass(45, .7, rate);
    }

    /// <summary>Force que le choc envoie dans la suspension (N), sans la charge établie.</summary>
    public double Structure { get; private set; }
    /// <summary>Force du coup de chaque dent (N), que la physique lisse et ne transmet donc pas à la suspension.</summary>
    public double Thump { get; private set; }
    /// <summary>Cailloux et bosses d'un sol meuble sous le plancher, tels que l'habitacle les entend (Pa).</summary>
    public double Floor => _spec.Loose * FloorPa * _ground.Structure;
    /// <summary>Niveau des secousses choisi par l'utilisateur.</summary>
    public double BumpGain { get; set; } = 1;
    /// <summary>Niveau du roulement choisi pour la voiture.</summary>
    public double RollGain { get; set; } = 1;

    public void Clear()
    {
        Array.Clear(_x);
        Array.Clear(_v);
        Array.Clear(_beltX);
        Array.Clear(_beltV);
        _carcass.Clear();
        _ground.Clear();
        (_load, _slide, _tread, _loadStep, _slideStep, _treadStep, _lastLoad, _slowLoad, _left, Structure, Thump) = (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        (_rise, _steepest, _slap, _slapLeft) = (0, 0, 0, 0);
        (_scrubPa, _rollPa, _push, _sliding, _soil, _known) = (0, 0, 0, 0, default, false);
    }

    /// <summary>Un pas de la physique, qui vaut jusqu'au suivant, <paramref name="samples"/> échantillons plus loin.</summary>
    public void Follow(in WheelContactSample s, int samples, double speedMps)
    {
        _left = Math.Max(1, samples);
        double load = Math.Clamp(Finite(s.LoadNewtons), 0, 60000), slide = Math.Clamp(Finite(s.SlideMps), 0, 90), tread = Math.Clamp(Finite(s.TreadMps), 0, 130);
        // Première nouvelle du pneu : il roulait déjà, sa charge n'est pas un choc.
        if (!_known) (_load, _slowLoad, _lastLoad, _slide, _tread, _known) = (load, load, load, slide, tread, true);
        (_loadStep, _slideStep, _treadStep) = ((load - _load) / _left, (slide - _slide) / _left, (tread - _tread) / _left);
        // La physique lisse la route sur l'empreinte. Le coin qui fait monter la charge, lui, donne un coup par montée, au plus fort de
        // la pente. Une roue de rayon R touche un coin de hauteur h dès √(2Rh) avant lui : le coup dure ce trajet, donc quelques
        // millisecondes. Il est sourd, et d'autant plus sec que la voiture va vite. La hauteur vient de la charge prise et de la raideur.
        double climb = load - _lastLoad;
        if (climb > 60)
        {
            _rise += climb;
            if (_steepest >= 0 && climb < _steepest)
            {
                double edge = Math.Max(CornerM, Math.Sqrt(2 * _tire.RadiusM * _rise / _tire.RadialStiffness));
                _slap = _rise * (.8 + .2 * _noise.Next());
                _slapLeft = _slapLength = Math.Max(3, Math.Clamp(edge / Math.Max(tread, .1), .0002, .012) * _rate);
                _steepest = -1;
            }
            else if (_steepest >= 0) _steepest = climb;
        }
        else (_rise, _steepest) = (0, 0);
        _lastLoad = load;

        double wet = Math.Clamp(s.WaterDepthMeters / AudioWheelState.FullyWetDepthMeters, 0, 1);
        _paved = Math.Clamp(Finite(s.Paved01), 0, 1);
        _sliding = Math.Clamp(Finite(s.Sliding01), 0, 1);
        double force = Math.Sqrt(Square(s.LongitudinalForceNewtons) + Square(s.LateralForceNewtons));
        if (!double.IsFinite(force)) force = 0;

        double half = Math.Sqrt(2 * _tire.RadiusM * Math.Max(load, 1) / _tire.RadialStiffness), area = 2 * half * _tire.WidthM;
        double skin = RubberDensity * _spec.TreadMm / 1000;
        double along = force > 1 ? Square(s.LongitudinalForceNewtons) / (force * force) : 0;
        double stiffness = (_tire.StiffnessLateral + (_tire.StiffnessLongitudinal - _tire.StiffnessLateral) * along) / _tire.WidthM;
        double heat = Math.Clamp(Math.Pow(2, (ReferenceC - Finite(s.TreadTemperatureC)) / HalvingC), .5, 2);
        // Quart d'onde de cisaillement dans l'épaisseur de la gomme.
        _omega = Math.Min(.5 * Math.PI * Math.Sqrt(stiffness * FastStiffening * heat / skin), .35 * Math.PI * _rate / 2);
        double fall = Fall(slide), mu = load > 50 ? Math.Clamp(force / load, 0, 3) : 0;
        _grip = fall > 0 ? Math.Min(3, mu / fall) : 0;
        // Pression rapportée à la masse modale (la moitié de la couche), que le film d'eau supprime.
        _push = load / area / (.5 * skin) * _paved * (1 - wet);

        double dissipated = force * slide * _sliding * _paved * (1 - .7 * wet);
        _scrubPa = _spec.Scrub * Math.Sqrt(ScrubEfficiency * dissipated * AirDensity * SoundSpeed / (4 * Math.PI));
        _scrub.Tune(Math.Clamp(slide / TextureM, 260, 2600), .55, _rate);
        _rollPa = _spec.Roll * RollGain * .45 * Math.Pow(tread / 28, 1.6) * Math.Pow(load / 3000, .3) * _paved * (1 - .4 * wet);
        double corner = Math.Min((slide + .1 * tread) / TextureM, _rate / 6.0);
        _roughAlpha = 1 - Math.Exp(-2 * Math.PI * corner / _rate);
        _roughGain = .1 * Math.Sqrt(3 * (2 - _roughAlpha) / Math.Max(_roughAlpha, 1e-6));
        // Colonne d'air du pneu : elle sonne vers 200 Hz, dédoublée par la rotation.
        double cavity = SoundSpeed / (2 * Math.PI * _tire.RadiusM * .8), turn = tread / (2 * Math.PI * _tire.RadiusM);
        _cavityLow.Tune(Math.Max(60, cavity - turn), 14, _rate);
        _cavityHigh.Tune(cavity + turn, 14, _rate);
        _soil = new SoilContact(slide, Math.Min(1.5, load / _tire.NominalLoadN), s.Grass01, s.Gravel01, s.Sand01);
        _speed = speedMps;
    }

    private double _speed;

    /// <summary>Un échantillon, en pascals à un mètre.</summary>
    public double Step()
    {
        if (_left > 0)
        {
            _load += _loadStep;
            _slide += _slideStep;
            _tread += _treadStep;
            _left--;
        }
        double white = _noise.Next(), sound = Squeal();
        if (_scrubPa > 1e-5) sound += _scrub.Next(white) * _scrubPa;
        if (_rollPa > 1e-5)
            sound += _rollPa * (.75 * _belt.Next(white) + .3 * _hiss.Next(white) + .45 * _rumble.Next(white) + .25 * (_cavityLow.Next(white) + _cavityHigh.Next(white)));
        return sound + Shocks() + _spec.Loose * LoosePa * _ground.Step(in _soil, 1, _speed);
    }

    /// <summary>Quatre bandes de gomme, de l'avant à l'arrière de l'empreinte, couplées par la ceinture qui les porte.</summary>
    private double Squeal()
    {
        if (_push * _sliding < 1 || _slide < .02)
        {
            double rest = 0;
            for (int i = 0; i < Blocks; i++) rest += Math.Abs(_v[i]);
            if (rest < 1e-6) return 0;
        }
        double belt = 0;
        for (int m = 0; m < _beltV.Length; m++) belt += _beltV[m];
        double half = Math.Sqrt(2 * _tire.RadiusM * Math.Max(_load, 1) / _tire.RadialStiffness);
        double mass = .5 * RubberDensity * _spec.TreadMm / 1000 * _tire.WidthM * 2 * half / Blocks, reaction = 0, shaken = 0;
        for (int i = 0; i < Blocks; i++)
        {
            // La glisse gagne l'empreinte par l'arrière.
            double share = Math.Clamp(_sliding * Blocks - (Blocks - 1 - i), 0, 1);
            double w = _omega * Detune[i], damping = _spec.TreadLoss * w, over = _slide * share - _v[i] - belt, size = Math.Abs(over);
            _rough[i] += (_noise.Next() - _rough[i]) * _roughAlpha;
            double drive = _push * Pressure[i] * _grip * Fall(size) * Math.Clamp(1 + _roughGain * _rough[i], .05, 2.2);
            double grip = over / (size + StickMps), stiff = drive * StickMps / ((size + StickMps) * (size + StickMps)), before = _v[i];
            // La partie raide (la route qui retient la gomme) est prise en implicite : stable même quand elle colle.
            _v[i] = (before + _dt * (drive * grip - w * w * _x[i] + stiff * before)) / (1 + _dt * (damping + stiff));
            _x[i] += _dt * _v[i];
            reaction += mass * (w * w * _x[i] + damping * _v[i]);
            shaken += (_v[i] - before) * _rate * (.3 + .7 * share);
        }
        for (int m = 0; m < Belt.Length; m++)
        {
            var (hz, damping, weight) = Belt[m];
            double w = 2 * Math.PI * hz;
            _beltV[m] += _dt * (reaction / weight - w * w * _beltX[m] - 2 * damping * w * _beltV[m]);
            _beltX[m] += _dt * _beltV[m];
        }
        // Seule la tranche de la gomme déplace de l'air : une source ponctuelle, proportionnelle à l'accélération.
        double edge = _spec.TreadMm / 1000 * _tire.WidthM * Horn;
        return _spec.Squeal * _soft.Process(shaken) * AirDensity * edge / (4 * Math.PI);
    }

    /// <summary>Variations de la charge verticale : elles frappent la carcasse, qui sonne, et passent dans la suspension.</summary>
    private double Shocks()
    {
        _slowLoad += (_load - _slowLoad) * 2 * Math.PI * 30 * _dt;
        double shock = _loadB.Process(_loadA.Process(_load - _slowLoad));
        Structure = _spec.Bumps * BumpGain * shock;
        double slap = 0;
        if (_slapLeft > 0)
        {
            double at = Math.Sin(Math.PI * _slapLeft / _slapLength);
            // Les pavés de gomme n'arrivent pas tous ensemble.
            slap = _slap * at * at * (1 + .15 * _noise.Next());
            _slapLeft--;
        }
        Thump = _spec.Bumps * BumpGain * _slapHigh.Process(_slapB.Process(_slapA.Process(slap)));
        return _spec.Bumps * BumpGain * .25 * _carcass.Step(shock + slap);
    }

    /// <summary>Part de l'adhérence gardée à une vitesse de glissement : la loi de la physique, sans exponentielle.</summary>
    private double Fall(double slideMps)
    {
        double q = slideMps / _tire.FadeMps;
        return _kept + (1 - _kept) / (1 + q + .5 * q * q);
    }

    private static double Square(double x) => x * x;
    private static double Finite(double x) => double.IsFinite(x) ? x : 0;
}
