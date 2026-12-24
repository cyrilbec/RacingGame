namespace RacingGame.Audio;

/// <summary>État publié entre deux tranches ; les compteurs (<see cref="Fired"/>, <see cref="Missed"/>, <see cref="Pops"/>) repartent de zéro à chaque lecture.</summary>
public readonly record struct PipeEngineState(double Rpm, double Speed, int Gear, double Load, bool Running, bool Cut, double SlipRpm, double ShaftTorqueNm,
    double Clutch, bool ClutchStuck, double CrankDeg, int Fired, int Missed, double Boost, double Turbo, double BlowOff, int Pops, double PopSize, bool Traction, bool Wheelspin,
    bool ValveOpen, bool HighCam, double CarX, double CarY);

/// <summary>
/// Moteur, transmission et micro calculés échantillon par échantillon : chaque cylindre se vide dans son tube, le couple des
/// explosions fait tourner un vilebrequin relié aux roues par un embrayage qui glisse et un arbre élastique avec du jeu, et le son
/// découle de ce régime-là. Transposition fidèle du simulateur keir.is/revving de @probabletrain, avec l'accord de l'auteur ;
/// comparée à l'original échantillon par échantillon (tests <c>PipeEngineTests</c>). Un seul thread, sans allocation en marche.
/// </summary>
public sealed partial class PipeEngine
{
    public const int MaxCylinders = 16;
    /// <summary>Le modèle avance par tranches de cette longueur : la dérive des tubes en dépend.</summary>
    public const int BlockSize = 128;

    private const double ExhaustOpenDeg = 135, RotaryExhaustOpenDeg = 112, ExhaustCloseDeg = 375, IntakeOpenDeg = 345, IntakeCloseDeg = 600;
    private const double FireRpm = 250, ClutchFactor = 1.7, OutputGain = 3.5, Gravity = 9.81;
    private static readonly double IndicatedMean = MeanPush();

    private readonly double _rate, _dt;
    private readonly PipeNoise _noise = new();
    private PipeEngineSpec _spec;
    private PipeControls _controls = new() { Clutch = 1 };

    // Cylindres.
    private int _count;
    private readonly double[] _angle = new double[MaxCylinders], _previous = new double[MaxCylinders], _charged = new double[MaxCylinders], _pressure = new double[MaxCylinders];
    private readonly double[] _crack = new double[MaxCylinders], _openJitter = new double[MaxCylinders], _wet = new double[MaxCylinders];
    private readonly int[] _bank = new int[MaxCylinders];
    private readonly PipeTube[] _header = new PipeTube[MaxCylinders];
    private readonly double[] _headerOut = new double[2];
    private double _plenum, _hunt, _huff, _idleTrim, _theta;
    private int _missed, _fired;
    private bool _missing;

    // Vilebrequin, embrayage, arbre, roues.
    private double _omega, _input, _speed, _twist, _lastRatio, _shaftTorque, _tractionKeep = 1, _stillFor;
    private bool _locked, _tyreSlid;

    // Allumage, charge, détonations.
    private double _throttle, _clutch = 1, _load, _driven, _cutTime, _crankTime, _afterglow, _aliveFor, _charge = 1, _throttleBefore, _liftTime, _cutBurst, _popCluster, _popMax;
    private int _popWait, _popCount;
    private bool _cut, _running, _wasAlive, _highCam, _valveOpen = true;
    private double _valveCold, _mufflerNow = -1;

    private readonly double _blowdown, _crackDecay, _tickDecay;
    private readonly double _throttleUp, _throttleDown, _clutchUp, _clutchDown;

    public PipeEngine(PipeEngineSpec spec, double rate)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (rate is < 8000 or > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
        (_rate, _dt, _spec) = (rate, 1 / rate, spec);
        for (int i = 0; i < MaxCylinders; i++) _header[i] = new PipeTube();
        _blowdown = 1 / (.0015 * rate);
        _crackDecay = Math.Exp(-1 / (5e-4 * rate));
        _tickDecay = Math.Exp(-1 / (7e-4 * rate));
        _throttleUp = 1 - Math.Exp(-1 / (.05 * rate));
        _throttleDown = 1 - Math.Exp(-1 / (.012 * rate));
        _clutchUp = 1 - Math.Exp(-1 / (.03 * rate));
        _clutchDown = 1 - Math.Exp(-1 / (.004 * rate));
        (_room, _tunnelRoom) = (new PipeRoom(rate), new PipeTunnel(rate));
        ConfigureSound();
        ConfigureRealism();
        SetSpec(spec);
    }

    private double Rpm => _omega * 60 / (2 * Math.PI);

    /// <summary>
    /// Applique des réglages. <paramref name="swap"/> : autre voiture, dont le régime reprend la même place entre ralenti et régime
    /// maximal. Les tubes gardent leur contenu.
    /// </summary>
    public void SetSpec(PipeEngineSpec spec, bool swap = false)
    {
        spec.Validate();
        PipeEngineSpec before = _spec;
        _spec = spec;
        if (swap)
        {
            double rpm = Rpm, place = rpm <= 0 ? 0 : rpm < before.IdleRpm ? rpm * spec.IdleRpm / before.IdleRpm
                : spec.IdleRpm + (rpm - before.IdleRpm) / Math.Max(1, before.RedlineRpm - before.IdleRpm) * (spec.RedlineRpm - spec.IdleRpm);
            _omega = place * 2 * Math.PI / 60;
            _speed = Math.Min(_speed, spec.RedlineRpm * 2 * Math.PI / 60 / (spec.Gears[^1] * spec.FinalDrive) * spec.WheelRadius);
            _locked = false;
        }
        _count = spec.Firing.Length;
        for (int i = 0; i < _count; i++)
        {
            (_angle[i], _bank[i]) = (spec.Firing[i].Angle, spec.Firing[i].Bank);
            // Aucun collecteur n'a ses tubes égaux : jusqu'à 10 % d'écart, fixe pour chaque cylindre.
            double uneven = i * 7919 % 97 / 97.0 - .5;
            _header[i].Set(PipeMath.RoundTrip(spec.HeaderMeters * (1 + .2 * uneven), _rate), -.55, PipeMath.LowPass(5500, _rate));
        }
        _outlet[0].Set(_rate, spec, spec.Muffler, 1);
        _outlet[1].Set(_rate, spec, spec.Muffler, 1.035);
        _intake.Set(PipeMath.RoundTrip(spec.IntakeMeters, _rate), -.5, PipeMath.LowPass(2500, _rate));
        SetRealism(spec.Realism);
        ChangeScene(spec.Scene);
        _controls.Gear = Math.Min(_controls.Gear, spec.Gears.Length);
    }

    public void SetControls(in PipeControls controls)
    {
        if (controls.Gear != _controls.Gear) _locked = false;
        _controls = controls;
        _controls.Gear = Math.Clamp(controls.Gear, 0, _spec.Gears.Length);
    }

    /// <summary>Avance le tirage aléatoire, pour obtenir une autre exécution de la même conduite.</summary>
    public void SkipNoise(int draws) => _noise.Skip(draws);

    /// <summary>État depuis la dernière lecture.</summary>
    public PipeEngineState TakeState()
    {
        PipeEngineState state = new(Rpm, _speed, _controls.Gear, _load, _running, _cut, (_omega - _input) * 30 / Math.PI, _shaftTorque, _clutch, _locked, _theta,
            _fired, _missed, _boost, _turbo, _release, _popCount, _popMax, _spec.TractionControl && _throttle > _tractionKeep + .02, _tyreSlid, _valveOpen, _highCam, _carX, _carY);
        (_fired, _missed, _popCount, _popMax) = (0, 0, 0, 0);
        return state;
    }

    /// <summary>Une tranche de <see cref="BlockSize"/> échantillons, gauche et droite.</summary>
    public void Process(Span<float> left, Span<float> right)
    {
        if (left.Length != BlockSize || right.Length != BlockSize) throw new ArgumentException($"The model runs in blocks of {BlockSize} samples.");
        DriftPipes();
        for (int i = 0; i < BlockSize; i++)
        {
            Sample s = default;
            Ignite(ref s);
            Breathe(ref s);
            for (int c = 0; c < _count; c++) Cylinder(c, ref s);
            Turn(ref s);
            Listen(in s, out left[i], out right[i]);
        }
    }

    /// <summary>Grandeurs d'un échantillon, passées d'une étape à la suivante.</summary>
    private struct Sample
    {
        public double Rpm, Top, Share, Throttle, Load, Effort, Breath, Overlap, StrokeScale, OpenRamp, CrackGain, ExhaustOpen, IntakeAdvance, IntakeGain, Torque;
        public double Intake, Block, Push, Squeeze;
        public bool Bang, Alive, Overrun, Quiet, Waking, Combustion;
    }

    /// <summary>Pédale, limiteur, coupures et régime de ralenti : ce que l'allumage laisse brûler.</summary>
    private void Ignite(ref Sample s)
    {
        PipeEngineSpec p = _spec;
        PipeControls n = _controls;
        _throttle += (n.Throttle < _throttle ? _throttleDown : _throttleUp) * (n.Throttle - _throttle);
        _clutch += (n.Clutch < _clutch ? _clutchDown : _clutchUp) * (n.Clutch - _clutch);
        _driven += ((n.Gear > 0 && _clutch > .5 ? 1 : 0) - _driven) * (_dt / .15);
        s.Throttle = p.TractionControl ? Math.Min(_throttle, _tractionKeep) : _throttle;
        double rpm = s.Rpm = Rpm;
        s.Share = Math.Max(0, rpm) / p.RedlineRpm;

        bool launch = n.LaunchRpm > 0;
        double top = s.Top = launch ? Math.Min(n.LaunchRpm, p.RedlineRpm) : p.RedlineRpm;
        s.Bang = launch ? _clutch < .1 : p.Limiter == PipeLimiter.Bang;
        double band = launch && !s.Bang ? top * .12 : Math.Max(150, top * .025), held = 0;
        if (s.Bang)
        {
            if (rpm > top)
            {
                if (!_cut) _cutTime = 0;
                _cut = true;
            }
            else if (_cut)
            {
                _cutTime += _dt;
                if (_cutTime >= p.LimiterCutSeconds && rpm < top - Math.Max(30, top * .005)) _cut = false;
            }
        }
        else
        {
            held = PipeMath.Clamp((rpm - (top - band)) / band, 0, 1);
            _cut = held > .3;
        }

        if (rpm < 50) _crankTime = 0;
        else if (!_running) _crankTime += _dt;
        bool alive = s.Alive = n.Ignition && rpm > FireRpm && _crankTime > .3;
        if (alive) _afterglow = .35;
        else if (_afterglow > 0) _afterglow -= _dt;
        // Contact coupé, l'essence des conduits brûle encore un instant.
        bool glowing = !alive && _afterglow > 0 && rpm > FireRpm, burns = (alive || glowing) && rpm < top + band;

        if (p.CycleDeg > 720)
        {
            double wanted = PipeMath.Clamp(1.5 * (p.IdleRpm - rpm) / p.IdleRpm, -.08, .3);
            _idleTrim += (wanted - _idleTrim) * Math.Min(1, _dt / .22);
        }
        else _idleTrim = 0;
        double idle = PipeMath.Clamp((p.CycleDeg > 720 ? .4 * (p.IdleRpm - rpm) / p.IdleRpm + _idleTrim : 1.3 * (p.IdleRpm - rpm) / p.IdleRpm) + .06, 0, .4);
        double load = s.Load = _load = burns ? Math.Min(Math.Max(s.Throttle, idle), 1 - held) : s.Throttle;

        s.Overrun = s.Throttle < .03 && rpm > p.IdleRpm * 1.4;
        if (s.Throttle > .1) _liftTime = 0;
        else _liftTime += _dt;
        if (_throttleBefore > .3 && n.Throttle < .05 && rpm > p.IdleRpm * 1.6) _cutBurst = 1;
        _throttleBefore += (n.Throttle - _throttleBefore) * Math.Min(1, _dt / .08);
        _cutBurst *= 1 - _dt / .22;
        _popCluster *= 1 - _dt / .18;
        if (_popWait > 0) _popWait--;

        s.Quiet = s.Overrun || glowing;
        _aliveFor = alive ? _aliveFor + _dt : 0;
        s.Waking = alive && _aliveFor < .5;
        _charge += ((s.Quiet ? 0 : 1) - _charge) * (_dt / (s.Quiet ? glowing ? .3 : .1 : s.Waking ? .35 : .05));
        if (alive && !_wasAlive) _charge = Math.Min(_charge, .15);
        _wasAlive = alive;
        s.Combustion = burns && (!s.Quiet || _charge > .03);
        s.Effort = .3 + .7 * load;
        s.Breath = Math.Min(1, rpm / 2500);
    }

    /// <summary>Croisement des cames, came haute, clapet : ce que les soupapes laissent passer.</summary>
    private void Breathe(ref Sample s)
    {
        PipeEngineSpec p = _spec;
        double rpm = s.Rpm, load = s.Load;
        s.StrokeScale = 720 / p.CycleDeg;
        bool rotary = p.CycleDeg > 720;
        double closed = rotary ? Math.Pow(PipeMath.Clamp(1 - load / .2, 0, 1), 1.5) : (1 - load) * (1 - load);
        s.Overlap = p.CamOverlap > 0
            ? p.CamOverlap * closed * PipeMath.Clamp(1 - (rpm - 1.3 * p.IdleRpm) / (1.3 * p.IdleRpm), 0, 1) * (.7 + .45 * _hunt) : 0;
        if (_plenum > 1e-4)
        {
            double firing = 120 / (Math.Max(300, rpm) * _count * s.StrokeScale);
            if (!rotary) _plenum *= 1 - _dt / (1.8 * firing);
            else if (s.Overlap <= 0) _plenum *= 1 - _dt / .1;
        }
        else _plenum = 0;
        _huff *= 1 - _dt / .012;
        double sharp = p.BlowdownSharp * PipeMath.Clamp((load - .12) / .88, 0, 1);
        s.OpenRamp = Math.Min(14 / (1 + 1.33 * sharp), .001 * 6 * Math.Max(300, rpm) / (1 + 2 * sharp));
        s.CrackGain = 3 * Math.Sqrt(sharp);

        if (p.HighCamRpm > 0)
        {
            if (!_highCam && rpm > p.HighCamRpm && s.Throttle > .35) _highCam = true;
            else if (_highCam && (rpm < p.HighCamRpm - 250 || s.Throttle < .15)) _highCam = false;
        }
        else _highCam = false;
        s.IntakeAdvance = _highCam ? 18 : 0;
        s.ExhaustOpen = (rotary ? RotaryExhaustOpenDeg : ExhaustOpenDeg) - s.IntakeAdvance;
        s.IntakeGain = _highCam ? 1.7 : 1;

        bool before = _running;
        _running = s.Alive && rpm > Math.Max(p.IdleRpm * .45, 350);
        if (_running && !before) _valveCold = p.ValveColdSeconds;
        if (_valveCold > 0) _valveCold -= _dt;
        if (p.Valve == PipeValve.Open) _valveOpen = true;
        else if (p.Valve == PipeValve.Closed) _valveOpen = false;
        else if (_valveCold > 0 || rpm > p.ValveRpm) _valveOpen = true;
        else if (rpm < p.ValveRpm - 500) _valveOpen = false;
        double muffler = _valveOpen ? p.Muffler : Math.Min(1, p.Muffler + .55);
        if (_mufflerNow < 0) _mufflerNow = muffler;
        if (Math.Abs(muffler - _mufflerNow) > .002)
        {
            _mufflerNow += (muffler - _mufflerNow) * Math.Min(1, _dt / .25);
            foreach (PipeOutlet outlet in _outlet) outlet.SetMuffler(_rate, _mufflerNow);
        }

        _theta += rpm * 6 * _dt;
        if (_theta >= p.CycleDeg) _theta -= p.CycleDeg;
        _headerOut[0] = _headerOut[1] = 0;
    }

    /// <summary>Pression dans un cylindre pendant la détente, à <paramref name="deg"/> degrés du point mort haut.</summary>
    private static double Expansion(double deg) => Math.Pow(1 + 4.5 * (1 - Math.Cos(deg * PipeMath.Rad)), -1.3);

    private static double MeanPush()
    {
        double sum = 0;
        for (int i = 0; i < 180; i++) sum += Expansion(i + .5) * Math.Sin((i + .5) * PipeMath.Rad);
        return sum / 720;
    }

    /// <summary>Levée de la soupape d'échappement.</summary>
    private static double ExhaustLift(double deg, double ramp, double opens)
    {
        if (deg < opens || deg >= ExhaustCloseDeg) return 0;
        double t = (deg - opens) / ramp;
        if (t < 1) return t * t * (3 - 2 * t);
        double r = (ExhaustCloseDeg - deg) / 70;
        return r < 1 ? r * r * (3 - 2 * r) : 1;
    }

    private static double IntakeLift(double deg, double opens, double closes)
    {
        if (deg < opens || deg >= closes) return 0;
        double t = Math.Sin(Math.PI * (deg - opens) / (closes - opens));
        return t * t;
    }
}
