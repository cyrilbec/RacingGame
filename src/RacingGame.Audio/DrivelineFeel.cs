namespace RacingGame.Audio;

/// <summary>
/// Souplesse de la transmission dans le régime entendu. La physique relie le moteur aux roues sans élasticité : ici, au passage de
/// rapport, le moteur reste libre un instant, l'embrayage le freine à couple limité vers la vitesse des roues, puis l'arbre le
/// relance ; le régime passe sous sa cible et oscille quelques fois. De même quand le couple change d'un coup (lever de pied, remise
/// des gaz) : l'arbre se détord, traverse son jeu, tape de l'autre côté et rebondit. Plus le rapport est long, plus l'arbre paraît
/// raide. Ne change que le son. Un seul thread.
/// </summary>
public sealed class DrivelineFeel(int rate)
{
    private const double WindowSeconds = .6, LongestShiftSeconds = .3, SlipRpm = 250, FreeFallRpmPerSecond = 2500, ClutchNm = 600, ShakeShare = .75;
    /// <summary>Profondeur du battement du moteur, dehors et dans l'habitacle.</summary>
    public const double SwellOutside = .2, SwellCabin = .35;
    private readonly double _dt = 1.0 / rate;
    private double _twist, _grip = 1, _side, _sinceShift = 10, _torque, _base, _tremor, _tremorTwist;
    private int _gear;
    private bool _engaged;
    private bool _wasCut, _up, _waiting, _started, _locked;

    /// <summary>Régime entendu.</summary>
    public double Rpm => _base + _tremor;
    /// <summary>Allumage coupé par une montée de rapport : la physique publie une coupure plus longue, remise du couple comprise.</summary>
    public bool Cut { get; private set; }
    /// <summary>Plafond de la charge pendant et après une montée de rapport, de 0 à 1.</summary>
    public double LoadKeep { get; private set; } = 1;
    /// <summary>Régime de l'arbre de boîte : il oscille avec le moteur une fois l'embrayage fermé.</summary>
    public double BoxRpm { get; private set; }
    /// <summary>Couple passé par la boîte (Nm), oscillation de l'arbre comprise.</summary>
    public double TorqueNm { get; private set; }
    /// <summary>Part oscillante de ce couple, de -1 à 1.</summary>
    public double Shake { get; private set; }

    /// <summary>Choc des dents quand le jeu vient de se rattraper, de 0 à 1 ; nul le reste du temps.</summary>
    public double Knock { get; private set; }

    /// <summary>Le moteur force et se relâche avec l'arbre : léger battement du niveau.</summary>
    public double Swell(CarSynthSpec s, double depth) => 1 + depth * s.ShiftJolt * Shake;

    public void Clear()
    {
        (_twist, _grip, _sinceShift, LoadKeep) = (0, 1, 10, 1);
        _torque = TorqueNm = Shake = _tremor = _tremorTwist = Knock = 0;
        _engaged = _locked = _started = _up = _waiting = _wasCut = Cut = false;
    }

    /// <summary>
    /// Un échantillon. <paramref name="rpm"/> est le régime de la physique, <paramref name="inputRpm"/> celui de l'arbre de boîte
    /// (vitesse des roues au rapport engagé), <paramref name="ratio"/> ce rapport (0 : point mort), <paramref name="shiftCut"/> la
    /// coupure d'un passage, <paramref name="push"/> l'écart de poussée des explosions (<see cref="EngineSynthCore.Push"/>).
    /// </summary>
    public void Step(CarSynthSpec s, double rpm, double inputRpm, int gear, double ratio, bool shiftCut, double torqueNm = 0, double push = 0)
    {
        _sinceShift += _dt;
        Knock = 0;
        if (!_started) (_base, _side, _gear, _started) = (rpm, inputRpm, gear, true);
        // La coupure annonce le passage ; le nouveau rapport vient ensuite, souvent après un point mort.
        if (shiftCut && !_wasCut && gear > 0) (_up, _waiting, _sinceShift) = (true, true, 0);
        _wasCut = shiftCut;
        bool between = _waiting && _sinceShift < LongestShiftSeconds;
        if (gear != _gear && !(gear == 0 && between))
        {
            bool shifted = gear > 0 && _gear > 0;
            if (!shifted) (_up, _sinceShift) = (false, 10);
            else if (gear < _gear) (_up, _sinceShift) = (false, 0);
            else if (!between) (_up, _sinceShift) = (true, 0);
            (_gear, _side, _waiting, between) = (gear, inputRpm, false, false);
        }
        _side += (inputRpm - _side) * Math.Min(1, _dt / .022);
        // Les conduits se vident et se remplissent : le couple suit la pédale avec un léger retard.
        _torque += (torqueNm - _torque) * Math.Min(1, _dt / (torqueNm > _torque ? .045 : .08));

        Cut = _up && _sinceShift < .6 * s.ShiftHold;
        LoadKeep += ((Cut ? .05 : 1) - LoadKeep) * _dt / (Cut ? .012 : .05);

        bool elastic = s.ShaftHz > .5;
        if (elastic && _up && (between || _sinceShift < s.ShiftHold))
        {
            _base = Math.Max(_base - FreeFallRpmPerSecond * _dt, Math.Min(rpm, _base));
            Loosen(s, 0);
            (_twist, _grip, _locked, BoxRpm) = (0, 0, false, _side);
            Transmit(0, 0, .005);
            return;
        }
        // Embrayage fermé, ou en train de se fermer après un passage ; un arbre bien plus lent est un embrayage ouvert.
        bool closing = _sinceShift < WindowSeconds && _side > .6 * rpm;
        if (!elastic || gear == 0 || ratio <= 0 || !(closing || Math.Abs(rpm - inputRpm) < SlipRpm))
        {
            _base += (rpm - _base) * Math.Min(1, _dt / .004);
            Loosen(s, push);
            (_twist, _grip, _locked, BoxRpm) = (0, 1, true, _side);
            Transmit(gear == 0 ? 0 : _torque, 0, .005);
            return;
        }
        _grip += (1 - _grip) * _dt / .02;
        double omega = 2 * Math.PI * Math.Min(60, s.ShaftHz / ratio), k = omega * omega, limit = s.ClutchGrip * 1000 * _grip;
        // Le rebond passé, la cible revient sans marche au régime de la physique.
        double wheels = closing ? Math.Min(1, (WindowSeconds - _sinceShift) / .3) : 0, slip = _base - (rpm + (_side - rpm) * wheels);
        // L'embrayage patine au-delà de sa capacité : la torsion de l'arbre ne monte pas plus haut.
        _twist = Math.Clamp(_twist + slip * _dt, -limit / k, limit / k);
        double pull = Math.Clamp(k * _twist + 2 * s.ShaftDamping * omega * slip, -limit, limit);
        _base -= pull * _dt;
        double shaken = Tremble(s, push, k, 2 * s.ShaftDamping * omega, s.ShaftLash * ratio * .0833);
        // L'embrayage se ferme quand le moteur rejoint l'arbre ; ensuite ils oscillent ensemble.
        _locked |= !closing || slip * (_base - _side) <= 0 || Math.Abs(slip) < 20;
        BoxRpm = _locked ? Rpm : _side;
        Transmit(_torque, (pull + shaken) / (s.ClutchGrip * 1000), .003);
    }

    /// <summary>
    /// Écart du moteur à la vitesse des roues, sous l'effet du couple et des explosions inégales. L'arbre élastique amplifie ce qui
    /// tombe sur sa fréquence ; dans son jeu (<paramref name="lash"/>, en tr/min·s) rien ne retient le moteur. Rend la part oscillante de l'effort.
    /// </summary>
    private double Tremble(CarSynthSpec s, double push, double k, double damping, double lash)
    {
        double capacity = s.ClutchGrip * 1000, drive = _torque / ClutchNm * capacity;
        // Embrayage qui vient de se fermer : l'arbre part déjà tendu par le couple du moment.
        if (!_engaged) _tremorTwist = drive / k + lash * Math.Sign(drive);
        _engaged = true;
        double before = Math.Abs(_tremorTwist), stretch = before > lash ? _tremorTwist - Math.CopySign(lash, _tremorTwist) : 0;
        double pull = stretch != 0 ? k * stretch + damping * _tremor : 3 * _tremor;
        _tremor += (drive + push * ShakeShare * capacity - pull) * _dt;
        _tremorTwist += _tremor * _dt;
        if (before <= lash && Math.Abs(_tremorTwist) > lash) Knock = Math.Clamp(Math.Abs(_tremor) / 300, 0, 1);
        return pull - drive;
    }

    /// <summary>Rien ne relie le moteur aux roues : il ne reste que le tremblement des explosions.</summary>
    private void Loosen(CarSynthSpec s, double push)
    {
        _tremor += (push * ShakeShare * s.ClutchGrip * 1000 - 25 * _tremor) * _dt;
        _engaged = false;
    }

    private void Transmit(double steadyNm, double shake, double seconds)
    {
        double a = Math.Min(1, _dt / seconds);
        shake = Math.Clamp(shake, -1.5, 1.5);
        Shake += (shake - Shake) * a;
        TorqueNm += (steadyNm + ClutchNm * shake - TorqueNm) * a;
    }
}
