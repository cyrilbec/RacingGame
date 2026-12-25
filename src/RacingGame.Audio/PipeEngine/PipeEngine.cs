namespace RacingGame.Audio;

/// <summary>
/// Conduits et prise de son d'un moteur, calculés échantillon par échantillon : chaque cylindre se vide dans son tube, au régime et
/// avec la force d'allumage que donne un <see cref="PipeDrive"/>. Tiré du simulateur keir.is/revving de @probabletrain, avec l'accord
/// de l'auteur ; niveaux de sortie tenus par les tests <c>PipeEngineTests</c>. Un seul thread, sans allocation en marche.
/// </summary>
public sealed partial class PipeEngine
{
    public const int MaxCylinders = 16;
    /// <summary>Le modèle avance par tranches de cette longueur : la dérive des tubes en dépend.</summary>
    public const int BlockSize = 128;

    private const double ExhaustOpenDeg = 135, RotaryExhaustOpenDeg = 112, ExhaustCloseDeg = 375, IntakeOpenDeg = 345, IntakeCloseDeg = 600;
    private const double FireRpm = 250, OutputGain = 3.5;

    private readonly double _rate, _dt;
    private readonly PipeNoise _noise = new();
    private readonly PipeEngineSpec _spec;

    // Cylindres.
    private int _count;
    private readonly double[] _angle = new double[MaxCylinders], _previous = new double[MaxCylinders], _charged = new double[MaxCylinders], _pressure = new double[MaxCylinders];
    private readonly double[] _crack = new double[MaxCylinders], _openJitter = new double[MaxCylinders], _slowBurn = new double[MaxCylinders];
    private readonly int[] _bank = new int[MaxCylinders];
    private readonly PipeTube[] _header = new PipeTube[MaxCylinders];
    private readonly double[] _headerOut = new double[2];
    private double _theta;

    // Régime, arbre et voiture, tels que le conducteur du modèle les donne.
    private double _omega, _input, _speed, _ratio, _shaftTorque;
    private int _gear;

    // Allumage, charge, détonations.
    private double _load, _driven, _afterglow, _aliveFor, _charge = 1, _throttleBefore, _liftTime, _cutBurst, _popCluster;
    private int _popWait;
    private bool _running, _wasAlive, _highCam, _valveOpen = true;
    private double _valveCold, _mufflerNow = -1;

    private readonly double _blowdown, _crackDecay, _tickDecay;

    public PipeEngine(PipeEngineSpec spec, double rate)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (rate is < 8000 or > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
        (_rate, _dt, _spec) = (rate, 1 / rate, spec);
        for (int i = 0; i < MaxCylinders; i++) _header[i] = new PipeTube();
        _blowdown = 1 / (.0015 * rate);
        _crackDecay = Math.Exp(-1 / (5e-4 * rate));
        _tickDecay = Math.Exp(-1 / (7e-4 * rate));
        _room = new PipeRoom(rate);
        ConfigureSound();
        ConfigureRealism();
        Array.Fill(_slowBurn, 1);
        Assemble(spec);
    }

    private double Rpm => _omega * 60 / (2 * Math.PI);

    /// <summary>Met les cylindres et les conduits aux cotes de <paramref name="spec"/>.</summary>
    private void Assemble(PipeEngineSpec spec)
    {
        spec.Validate();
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
        for (int c = 0; c < _count; c++)
        {
            int rank = 0;
            for (int k = 0; k < _count; k++) if (_angle[k] < _angle[c]) rank++;
            _firingRank[c] = rank;
        }
    }

    private void Render(out float left, out float right)
    {
        Sample s = default;
        PipeDrive drive = _drive;
        Obey(ref s, drive);
        Breathe(ref s);
        for (int c = 0; c < _count; c++) Cylinder(c, ref s);
        Carry(drive);
        Listen(in s, out left, out right);
    }

    /// <summary>Grandeurs d'un échantillon, passées d'une étape à la suivante.</summary>
    private struct Sample
    {
        public double Rpm, Share, Throttle, Load, Effort, Breath, StrokeScale, OpenRamp, CrackGain, ExhaustOpen, IntakeAdvance, IntakeGain;
        public double Intake, Block;
        public bool Alive, Overrun, Quiet, Waking, Combustion;
    }

    /// <summary>Levée de pied, reste d'essence des conduits et réveil du moteur.</summary>
    private void Burn(ref Sample s, bool alive, bool glowing)
    {
        PipeEngineSpec p = _spec;
        double rpm = s.Rpm, load = s.Load;
        s.Overrun = s.Throttle < .03 && rpm > p.IdleRpm * 1.4;
        if (s.Throttle > .1) _liftTime = 0;
        else _liftTime += _dt;
        if (_throttleBefore > .3 && s.Throttle < .05 && rpm > p.IdleRpm * 1.6) _cutBurst = 1;
        _throttleBefore += (s.Throttle - _throttleBefore) * Math.Min(1, _dt / .08);
        _cutBurst *= 1 - _dt / .22;
        _popCluster *= 1 - _dt / .18;
        if (_popWait > 0) _popWait--;

        s.Quiet = s.Overrun || glowing;
        _aliveFor = alive ? _aliveFor + _dt : 0;
        s.Waking = alive && _aliveFor < .5;
        _charge += ((s.Quiet ? 0 : 1) - _charge) * (_dt / (s.Quiet ? glowing ? .3 : .1 : s.Waking ? .35 : .05));
        if (alive && !_wasAlive) _charge = Math.Min(_charge, .15);
        _wasAlive = alive;
        s.Combustion = (alive || glowing) && (!s.Quiet || _charge > .03);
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
        if (_mufflerNow < 0)
        {
            // Clapet fermé dès le départ : les conduits ont été montés ouverts.
            _mufflerNow = muffler;
            foreach (PipeOutlet outlet in _outlet) outlet.SetMuffler(_rate, muffler);
        }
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
