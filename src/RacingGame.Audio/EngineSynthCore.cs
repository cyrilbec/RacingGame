namespace RacingGame.Audio;

/// <summary>
/// Moteur synthétisé échantillon par échantillon, sans boucle ni enregistrement : chaque cylindre ouvre son échappement dans
/// son propre tube, les bancs passent par collecteur, silencieux et sortie (<see cref="EngineExhaust"/>), puis une saturation
/// dissymétrique. L'admission, la mécanique, le bloc, les détonations et l'habitacle s'y ajoutent. Sans allocation après
/// construction ; un seul thread.
/// </summary>
public sealed class EngineSynthCore
{
    private const double ColdSoundSpeed = 343; // m/s
    private const double ExhaustOpenDeg = 135, ExhaustDurationDeg = 250, ExhaustCloseRampDeg = 60, IntakeOpenDeg = 355, IntakeDurationDeg = 240;

    private readonly EngineSynthSpec _spec;
    private readonly int _rate;
    private double _idleRpm, _redlineRpm;
    private int _cylinders;
    private int[] _bank = [];
    private double[] _angle = [], _bias = [], _charge = [], _shift = [], _previous = [], _pressure = [], _crack = [], _flow = [], _lift = [];
    private readonly EngineExhaust[] _exhaust = [new(), new()];
    private readonly EnginePipe _intake = new();
    private readonly double[] _turbine = new double[2], _previousOut = new double[2], _previousDrive = new double[2];
    private readonly EnginePop[] _pops = [new(), new(), new(), new(), new(), new()];
    private readonly EngineBiquad[] _outletDc = new EngineBiquad[2];
    private readonly EngineTone[] _tone = [new(), new()];
    private readonly EngineLine _reflection = new();
    private readonly EngineCabin _cabin = new();
    private EngineBiquad _bodyDc, _intakeTone, _mechanicalTone, _bodyLow;
    private readonly EngineInduction _induction = new();
    private EngineBiquad _valveTone;
    private double _valve = 1, _sinceStart;
    private EngineNoise _noise;
    private double _cycle, _tick, _drift, _driftTarget, _sinceLift = 10, _turbineCoef, _crackDecay, _hissCoef, _hiss, _inductionMean, _speedLevel, _loudness, _loudUp, _loudDown, _grain = 1, _grainTarget = 1, _grainCoef;
    private double _gas, _skip, _relight, _recentLoad, _meanPush, _uneven = 1;
    private bool _wasCut;
    private int _driftCounter;
    private bool _calibrating;

    public EngineSynthCore(EngineSynthSpec spec, int sampleRate, double idleRpm, double redlineRpm, uint seed = 12345)
    {
        _spec = spec;
        _rate = sampleRate;
        SetRange(idleRpm, redlineRpm);
        _noise = new EngineNoise(seed);
        Configure();
    }

    /// <summary>Pression de suralimentation, de 0 à 1, et ouverture du clapet, de 0 à 1.</summary>
    public double Boost01 => _induction.Boost01;
    public double Valve01 => _valve;
    /// <summary>Dernier échantillon entendu côté moteur : admission, mécanique et suralimentation, sans l'échappement.</summary>
    public double Bay { get; private set; }
    /// <summary>Dernier échantillon à la sortie d'échappement, sans la suralimentation.</summary>
    public double Exhaust { get; private set; }
    /// <summary>Demi-différence gauche moins droite dans l'habitacle.</summary>
    public double CabinSide => _cabin.Side;
    /// <summary>Écart de la poussée des explosions à sa moyenne, en part du couple : il fait trembler le vilebrequin (<see cref="DrivelineFeel"/>).</summary>
    public double Push { get; private set; }
    /// <summary>Température du moteur, de 0 (froid) à 1 (en température).</summary>
    public double Warmth { get; set; } = 1;
    /// <summary>Part du couple que garde l'antipatinage, de 0 à 1 ; <c>load</c> l'inclut déjà.</summary>
    public double TractionKeep { get; set; } = 1;
    /// <summary>Demi-différence gauche moins droite de l'échappement : à ajouter à gauche et à retirer à droite.</summary>
    public double Side { get; private set; }

    public void SetRange(double idleRpm, double redlineRpm)
    {
        _idleRpm = Math.Max(300, idleRpm);
        _redlineRpm = Math.Max(_idleRpm + 500, redlineRpm);
    }

    /// <summary>Recalcule tuyaux et filtres après un changement de réglage.</summary>
    public void Configure()
    {
        int n = _spec.BankOfCylinder.Length;
        if (n != _cylinders)
        {
            _cylinders = n;
            _bank = new int[n];
            _bias = new double[n];
            _charge = new double[n];
            _shift = new double[n];
            _previous = new double[n];
            _pressure = new double[n];
            _crack = new double[n];
            _flow = new double[n];
            _lift = new double[n];
        }
        _angle = _spec.FiringAngles();
        for (int i = 0; i < n; i++)
        {
            _bank[i] = _spec.BankOfCylinder[i];
            // Écarts fixes et reproductibles d'un cylindre à l'autre (suite à nombre d'or).
            _bias[i] = (i < _spec.CylinderPattern.Length ? _spec.CylinderPattern[i] : (i + 1) * .6180339887 % 1.0 * 2 - 1) * _spec.CylinderSpread;
        }
        for (int b = 0; b < 2; b++) _exhaust[b].Configure(_spec, b, b == 0 ? 1 : 1 + _spec.BankSkew, _rate);
        _intake.Set(2 * _spec.IntakeMeters / ColdSoundSpeed * _rate, -.55, 2800, _rate);
        _hissCoef = 1 - Math.Exp(-2 * Math.PI * 3500 / _rate);
        _turbineCoef = 1 - Math.Exp(-2 * Math.PI * 2000 / _rate);
        _crackDecay = Math.Exp(-1 / (.00045 * _rate));
        _induction.Configure(_spec, _rate);
        _valveTone.LowPass(650, .7, _rate);
        _loudUp = 1 - Math.Exp(-1 / (.03 * _rate));
        _loudDown = 1 - Math.Exp(-1 / (.4 * _rate));
        foreach (EngineTone tone in _tone) tone.Configure(_spec, _rate);
        _grainCoef = 1 - Math.Exp(-1 / (.003 * _rate));
        _bodyDc.HighPass(35, .7, _rate);
        for (int b = 0; b < 2; b++) _outletDc[b].HighPass(28, .7, _rate);
        _intakeTone.LowPass(1800, .8, _rate);
        _mechanicalTone.BandPass(3600, 2.0, _rate);
        _bodyLow.LowPass(160, .8, _rate);
        _cabin.Configure(_spec, _rate);
    }

    /// <summary>Détonation à l'échappement, de force 0 à 1 ; ignorée si toutes les voix sont prises.</summary>
    public void Pop(double strength)
    {
        bool bang = _noise.Unit() < _spec.Bangs;
        foreach (EnginePop pop in _pops)
        {
            if (pop.Active) continue;
            pop.Start(bang ? 1 : Math.Clamp(strength, .15, 1), _spec, bang, ref _noise, _rate);
            return;
        }
    }

    public void Reset()
    {
        foreach (EngineExhaust e in _exhaust) e.Clear();
        _intake.Clear();
        _reflection.Clear();
        _induction.Clear();
        _cabin.Clear();
        foreach (EnginePop pop in _pops) pop.Stop();
        Array.Clear(_pressure);
        Array.Clear(_crack);
        Array.Clear(_turbine);
        Array.Clear(_previousOut);
        Array.Clear(_previousDrive);
        _sinceLift = 10;
        _tick = _hiss = _inductionMean = _loudness = _gas = _skip = _relight = _recentLoad = 0;
    }

    /// <summary>
    /// Un échantillon. <paramref name="load"/> dans [0, 1] est l'accélérateur vu par la combustion, <paramref name="cut"/> coupe
    /// l'allumage, <paramref name="boostBar"/> est la pression publiée (NaN : calculée ici). Rend la vue extérieure et, dans <paramref name="interior"/>, la vue habitacle ; niveau brut.
    /// </summary>
    public double Step(double rpm, double load, bool cut, out double interior, double boostBar = double.NaN)
    {
        rpm = Math.Clamp(rpm, 100, 25000);
        load = Math.Clamp(load, 0, 1);
        _cycle += rpm * 6.0 / _rate;
        if (_cycle >= 720) _cycle -= 720;
        double share = Math.Clamp(rpm / _redlineRpm, 0, 1.2);
        double idleness = Math.Clamp(2 - rpm / _idleRpm, 0, 1);
        // Coupure : l'essence imbrûlée attend dans les tubes et rend le premier allumage plus sec.
        _recentLoad = Math.Max(load, _recentLoad * (1 - 5.0 / _rate));
        if (_wasCut && !cut) _relight = Math.Clamp(_recentLoad * 1.5 - .2, 0, 1);
        _wasCut = cut;
        // Antipatinage par l'allumage : la charge revient à celle du papillon, des cylindres sautent leur tour.
        double skipped = _calibrating ? 0 : _spec.TractionSkip * (1 - Math.Clamp(TractionKeep, 0, 1));
        if (skipped > .02) load = Math.Min(1, load / Math.Max(.1, 1 - skipped));
        else skipped = 0;
        bool overrun = load < .08 && rpm > _idleRpm * 1.6;
        _sinceLift = load > .2 ? 0 : _sinceLift + 1.0 / _rate;

        // Ouverture d'au moins 0,5 ms : au ralenti les bouffées restent nettes, en haut elles se rejoignent.
        double rise = Math.Max(rpm * 6 * .0005, 40 - 32 * _spec.Sharpness) * (1 + .8 * (1 - load));
        // La détente ne dépasse jamais 55 degrés : à haut régime les bouffées restent distinctes au lieu de former un plateau.
        double release = 1.0 / Math.Min(_spec.BlowdownMs * .001 * _rate, 55.0 / (rpm * 6) * _rate);
        // Au ralenti les allumages sonnent presque pareil (`idleSpread`) ; les écarts entre tubes et entre bancs naissent avec le régime, sans à-coup.
        _uneven += (_spec.IdleSpread + (1 - _spec.IdleSpread) * Smooth((rpm / _idleRpm - 1.15) / 1.35) - _uneven) * 5 / _rate;
        DriftPipes(load * Math.Min(1, share));
        if ((_driftCounter & 31) == 1) _speedLevel = Math.Pow(share, _spec.Dynamics);

        _hiss += _hissCoef * (_noise.Next() - _hiss);
        double induction = 0, block = 0;
        for (int i = 0; i < _cylinders; i++)
        {
            double a = _cycle - _angle[i] - _shift[i];
            while (a < 0) a += 720;
            while (a >= 720) a -= 720;
            double previous = _previous[i];
            if (a < previous - 360) NewCycle(i, load, share, idleness, overrun, cut, skipped);
            _previous[i] = a;
            if (previous < ExhaustOpenDeg && a >= ExhaustOpenDeg && a - previous < 90)
            {
                _pressure[i] = _charge[i];
                _crack[i] = _charge[i] * _spec.Crack * load * load;
                _tick += .5;
            }

            double pulse = 0, open = 0, d = a - ExhaustOpenDeg;
            if (d >= 0 && d < ExhaustDurationDeg)
            {
                double envelope = d < rise ? Smooth(d / rise)
                    : d > ExhaustDurationDeg - ExhaustCloseRampDeg ? Smooth((ExhaustDurationDeg - d) / ExhaustCloseRampDeg) : 1;
                double blow = _pressure[i] * envelope;
                _pressure[i] -= blow * release;
                double piston = Math.Sin(Math.PI * d / ExhaustDurationDeg) * share * (.02 + .28 * load);
                double snap = _crack[i] * envelope;
                _crack[i] *= _crackDecay;
                // Le souffle des soupapes suit le débit : il vit et meurt avec la bouffée.
                pulse = blow + piston + snap + _hiss * envelope * _spec.Turbulence * (blow * .7 + .04 * share * load);
                open = envelope;
            }
            _flow[i] = pulse;
            _lift[i] = open;

            double s = a - IntakeOpenDeg;
            if (s >= 0 && s < IntakeDurationDeg) induction += Math.Sin(Math.PI * s / IntakeDurationDeg);
            if (a < 180) block += _charge[i] * Math.Sin(Math.PI * a / 180);
        }

        double thump = 0;
        double pop0 = 0, pop1 = 0;
        foreach (EnginePop pop in _pops)
        {
            if (!pop.Active) continue;
            double x = pop.Next();
            if (pop.Bank == 0) pop0 += x; else pop1 += x;
            thump += x;
        }

        // Niveau d'entrée ramené à l'unité par un suiveur lent : la saturation garde la même couleur d'un moteur à l'autre.
        bool twoBanks = _exhaust[1].Cylinders.Count > 0;
        double energy = 0, scale = 1 / Math.Sqrt(_loudness + 1e-7), exhaust = 0, spread = 0;
        for (int b = 0; b < (twoBanks ? 2 : 1); b++)
        {
            double bang = ((b == 0 ? pop0 : pop1) + (twoBanks ? 0 : pop1)) * 1.4;
            double outlet = _exhaust[b].Step(_flow, _lift, bang, _spec.Turbine, ref _turbine[b], _turbineCoef, 1 + _drift, _uneven);
            // Rayonnement de la sortie : la dérivée donne le mordant, plus fort en charge.
            double wave = _outletDc[b].Process(outlet + _spec.Radiation * (.5 + load) * (outlet - _previousOut[b]) * 2.5);
            _previousOut[b] = outlet;
            energy += wave * wave;
            // Chaque sortie sature seule, de façon dissymétrique et au double de la cadence pour limiter le repliement.
            double driven = wave * scale * _spec.Drive;
            double shaped = .5 * (Saturate(.5 * (driven + _previousDrive[b])) + Saturate(driven));
            _previousDrive[b] = driven;
            // Les bancs ne sonnent pas pareil dès que le régime monte : ils ne s'annulent pas.
            if (b == 1) shaped *= 1 - _spec.BankBalance * Math.Min(1, share * 1.4);
            exhaust += shaped;
            spread += b == 0 ? shaped : -shaped;
        }
        _loudness += (energy - _loudness) * (energy > _loudness ? _loudUp : _loudDown);

        // Admission : surtout l'ondulation des aspirations, qui chante avec le régime ; le souffle reste en retrait.
        _inductionMean += .002 * (induction - _inductionMean);
        double breath = _intakeTone.Process(_noise.Next() * induction) * (.2 + .8 * load * load);
        double intake = _intake.Process(breath * .12 + (induction - _inductionMean) * (.08 + .5 * load * load)) *
            _spec.IntakeLevel * (.25 + share) * .55;
        _tick *= .993;
        double valves = _mechanicalTone.Process(_noise.Next() * (_tick * .16 + .012 * share)) * (1 + 1.2 * _spec.HeatEffect * (1 - Warmth));
        double mechanical = valves * _spec.Mechanical * (1 - .5 * share);
        double push = block / Math.Max(2, _cylinders) * (.4 + .6 * load);
        _meanPush += (block - _meanPush) * 40 / _rate;
        // Demi-sinus sur un quart du cycle : 0,159 par cylindre en moyenne.
        Push = cut ? 0 : Math.Clamp((block - _meanPush) / (.159 * Math.Max(2, _cylinders)), -1.5, 1.5) * (.2 + .8 * load) * _spec.CrankShake;
        double rumble = _bodyDc.Process(_bodyLow.Process(push)) * _spec.Body;
        double boom = thump * .15;

        // Tout passe dans la même saturation finale, qui tient l'ensemble ; la charge et le régime rétablissent ensuite le niveau.
        double bus = exhaust + intake * .45 + mechanical * .35 + rumble * .5 + boom;
        double level = (_spec.LiftLevel + (1 - _spec.LiftLevel) * load) * _speedLevel;
        // Chaque sortie sonne de son côté ; une réflexion proche élargit le reste et porte seule la largeur d'une sortie unique.
        _reflection.Write(exhaust);
        spread = _spec.Width * ((twoBanks ? spread : 0) + (twoBanks ? .35 : .7) * _reflection.Read(.0087 * _rate));
        _grain += (_grainTarget - _grain) * _grainCoef;
        level *= _grain / Math.Sqrt(1 + _spec.Density);
        double gain = _spec.Density;
        double one = _tone[0].Process(Math.Tanh(_tone[0].Shape(bus + spread) * gain) * level, load);
        double other = _tone[1].Process(Math.Tanh(_tone[1].Shape(bus - spread) * gain) * level, load);
        // Les détonations sortent aussi sans saturation : sinon elle les ramènerait au niveau du moteur.
        double report = thump * .4;
        double radiated = Muffle(.5 * (one + other) + report, rpm);
        Side = (.5 * (one - other) + (pop0 - pop1) * .4 * _spec.Width) * (.3 + .7 * _valve);
        double charger = _induction.Step(rpm, share, load, boostBar);
        double ext = radiated + charger * .5;
        Exhaust = radiated;
        Bay = intake * 1.2 + mechanical + rumble * .4 + charger;
        interior = _cabin.Process(radiated, Side, intake, mechanical, valves, push, thump, charger, share);
        return ext;
    }

    /// <summary>Clapet d'échappement : fermé, les gaz passent par le silencieux de ville, sourd et discret.</summary>
    private double Muffle(double radiated, double rpm)
    {
        _sinceStart = rpm < .5 * _idleRpm ? 0 : _sinceStart + 1.0 / _rate;
        bool open = _spec.ExhaustValve switch
        {
            _ when _calibrating => true,
            ExhaustValveMode.Open => true,
            _ when _spec.ValveOpenOnStart > .5 && _sinceStart < 2.5 => true,
            ExhaustValveMode.Rpm => rpm > _spec.ValveOpensRpm - (_valve > .5 ? 150 : 0),
            _ => false
        };
        _valve += ((open ? 1 : 0) - _valve) * 16 / _rate;
        double muted = _valveTone.Process(radiated);
        return _valve > .9999 ? radiated : radiated * _valve + muted * .55 * (1 - _valve);
    }

    private void NewCycle(int i, double load, double share, double idleness, bool overrun, bool cut, double skipped)
    {
        double jitter = _spec.CycleJitter * (1 + (1 - load) * share - .4 * idleness + (1 - Warmth) * _spec.HeatEffect);
        double strength = _spec.OffLoadLevel + (1 - _spec.OffLoadLevel) * load;
        // Au ralenti les cylindres se remplissent pareil ; leurs écarts naissent des ondes d'admission et d'échappement, en haut.
        double charge = strength * (1 + _bias[i] * Math.Min(1, share * 1.4)) * (1 + jitter * _noise.Next());
        _shift[i] = _noise.Next() * jitter * 3;
        if (cut) charge *= .08;
        else if (skipped > 0 && (_skip += skipped + .15 * _noise.Next() * skipped) >= 1)
        {
            _skip -= 1;
            charge *= .08;
        }
        else if (_relight > .05)
        {
            charge *= 1 + _spec.Relight * _relight;
            _relight *= .6;
        }
        else if (overrun)
        {
            // En décélération des cycles ratent ; l'essence imbrûlée détone parfois, surtout juste après le lever de pied.
            if (_noise.Unit() < _spec.Misfire) charge *= .3;
            if (_noise.Unit() < _spec.Pops * _spec.PopRate * .03 * (Math.Exp(-_sinceLift * _sinceLift / .8) + .06)) Pop(.2 + .6 * _noise.Unit() * _noise.Unit());
        }
        _charge[i] = Math.Max(0, charge);
        // La saturation égalise les bouffées : l'irrégularité du niveau s'applique après elle.
        _grainTarget = Math.Clamp(1 + _spec.Roughness * (overrun ? 3 : 1) * _noise.Next(), .1, 2);
    }

    /// <summary>
    /// Longueur apparente des tubes. Les gaz chauds portent le son plus vite : après un coup de gaz, l'échappement encore froid
    /// sonne plus grave puis monte. En régime établi l'écart est nul (réglages mesurés à chaud). Une lente dérive évite des résonances figées.
    /// </summary>
    private void DriftPipes(double power)
    {
        if ((++_driftCounter & 511) != 0) return;
        double seconds = power > _gas ? 2.5 : 7;
        _gas += (power - _gas) * Math.Min(1, 512 / (seconds * _rate));
        if ((_driftCounter & 8191) == 0) _driftTarget = _noise.Next() * .012;
        double cold = _calibrating ? 0 : _spec.HeatEffect * (.07 * Math.Clamp(power - _gas, -.6, 1) + .05 * (1 - Warmth));
        _drift += (_driftTarget + cold - _drift) * .08;
    }

    private static double Saturate(double x) => x >= 0 ? Math.Tanh(x) : Math.Tanh(x * .65) / .65;

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Gain qui amène le pic à pleine charge près du régime maximal à <paramref name="peak"/>, mesuré hors temps réel.</summary>
    public static double CalibrationGain(EngineSynthSpec spec, int sampleRate, double idleRpm, double redlineRpm, double peak = .5) =>
        Calibrate(spec, sampleRate, idleRpm, redlineRpm, peak).Exterior;

    /// <summary>Même mesure pour les deux vues : chacune a son gain, l'habitacle ne dicte pas le niveau extérieur.</summary>
    public static (double Exterior, double Cabin) Calibrate(EngineSynthSpec spec, int sampleRate, double idleRpm, double redlineRpm, double peak = .5)
    {
        EngineSynthCore core = new(spec, sampleRate, idleRpm, redlineRpm, 1) { _calibrating = true };
        double max = 1e-3, cabin = 1e-3;
        for (int i = 0; i < sampleRate / 2; i++)
        {
            double ext = core.Step(redlineRpm * .85, 1, false, out double interior);
            if (i <= sampleRate / 8) continue;
            max = Math.Max(max, Math.Abs(ext) + Math.Abs(core.Side));
            cabin = Math.Max(cabin, Math.Abs(interior) + Math.Abs(core.CabinSide));
        }
        return (peak / max, peak / cabin);
    }
}
