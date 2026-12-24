using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>
/// Disque d'embrayage et transmission élastique, entre le moteur et les roues. Le disque glisse tant que l'effort demandé dépasse
/// sa capacité, puis colle ; derrière lui un petit arbre d'entrée tord la transmission, qui a du jeu. Propre au simulateur : le jeu
/// entend la souplesse de <see cref="DrivelineFeel"/>. Un seul thread.
/// </summary>
public sealed class ClutchShaft(double dt)
{
    private const double InputShare = .08, ShaftKeep = .25, StickRadians = 3, KnockRpm = 300;
    private double _twist, _overall;

    /// <summary>Vitesse de l'arbre d'entrée de boîte (rad/s).</summary>
    public double Input { get; private set; }
    /// <summary>Couple de la transmission, vu du vilebrequin (Nm).</summary>
    public double TorqueNm { get; private set; }
    /// <summary>Le disque tourne avec le moteur.</summary>
    public bool Stuck { get; private set; }
    /// <summary>Choc des dents quand le jeu vient de se rattraper, de 0 à 1 ; nul le reste du temps.</summary>
    public double Knock { get; private set; }

    /// <summary>Point mort : rien n'est relié.</summary>
    public void Release(double engine) => (_twist, _overall, Input, TorqueNm, Stuck, Knock) = (0, 0, engine, 0, false, 0);

    /// <summary>
    /// Un échantillon, rapport engagé : rend la nouvelle vitesse du moteur (rad/s). <paramref name="torqueNm"/> est le couple du moteur,
    /// <paramref name="capacityNm"/> celui que le disque peut passer, <paramref name="wheel"/> la vitesse des roues motrices.
    /// </summary>
    public double Step(double engine, double torqueNm, double inertia, double wheel, double ratio, double finalDrive, double capacityNm, CarSynthSpec s)
    {
        double overall = ratio * finalDrive, side = wheel * overall, small = InputShare * inertia, both = inertia + small;
        // Un crabot impose d'un coup la vitesse des roues à l'arbre d'entrée ; c'est le disque qui encaisse l'écart.
        if (overall != _overall) (_overall, _twist, Input, Stuck) = (overall, 0, side, false);
        double omega = 2 * Math.PI * Math.Min(60, (s.ShaftHz > .5 ? s.ShaftHz : 60) / ratio), stiffness = both * omega * omega;
        double lash = s.ShaftLash * ratio * Math.PI / 360, before = Math.Abs(_twist);
        bool loose = before < lash;
        // Les pneus amortissent déjà le rebond : l'arbre ne garde qu'une part de l'amortissement réglé.
        double held = Stuck ? both : small;
        TorqueNm = loose ? 0 : stiffness * (_twist - Math.CopySign(lash, _twist)) + 2 * ShaftKeep * s.ShaftDamping * Math.Sqrt(stiffness * held) * (Input - side);

        if (Stuck)
        {
            double pull = (torqueNm - TorqueNm) / both;
            if (Math.Abs(torqueNm - inertia * pull) > 1.05 * capacityNm) Stuck = false;
            else Input = engine += pull * dt;
        }
        if (!Stuck)
        {
            double slip = engine - Input;
            // Le frottement s'oppose au glissement, sans jamais l'inverser en un échantillon.
            double friction = Math.CopySign(Math.Min(capacityNm * Math.Tanh(Math.Abs(slip) / StickRadians), Math.Abs(slip) * inertia * small / both / dt), slip);
            engine += (torqueNm - friction) / inertia * dt;
            Input += (friction - TorqueNm) / small * dt;
            double after = engine - Input, pull = (torqueNm - TorqueNm) / both;
            if ((Math.Abs(after) < StickRadians || after * slip < 0) && Math.Abs(torqueNm - inertia * pull) <= capacityNm)
            {
                Stuck = true;
                Input = engine = (inertia * engine + small * Input) / both;
            }
        }
        Input = Math.Max(0, Input);
        _twist += (Input - side) * dt;
        Knock = loose && Math.Abs(_twist) >= lash ? Math.Clamp(Math.Abs(Input - side) * 30 / Math.PI / KnockRpm, 0, 1) : 0;
        return Math.Max(0, engine);
    }
}

/// <summary>
/// Le pied, ou l'assistance, qui commande l'embrayage. L'assistance le ferme quand le moteur ou la route tournent assez vite, l'ouvre
/// d'un coup à chaque passage, coupe les gaz ou donne un coup de gaz pour accorder les vitesses, puis le referme gaz remis : le
/// moteur est rattrapé en glissant. Au départ arrêté elle dose le glissement.
/// </summary>
public sealed class ClutchPilot(double dt)
{
    private const double OpenSeconds = .05, BiteSeconds = .005, PressSeconds = .06, LongestBlip = .7, LaunchBite = .5, LaunchKeep = .9;
    private double _foot, _auto, _open;
    private bool _blip, _launched;

    /// <summary>Fermeture du disque, de 0 (ouvert) à 1.</summary>
    public double Closed { get; private set; } = 1;
    /// <summary>Un passage assisté est en cours : l'accélérateur du conducteur n'agit pas.</summary>
    public bool Shifting => _open > 0;

    public void Reset() => (_foot, _auto, _open, _blip, _launched) = (0, 0, 0, false, false);

    public void Shift(bool down, double speed, DrivetrainData d)
    {
        _blip = down && speed > 1;
        _open = _blip ? LongestBlip : d.ShiftCutSeconds;
    }

    /// <summary>
    /// Un échantillon. <paramref name="road"/> est le régime qu'imposent les roues au rapport engagé (0 : point mort). Rend
    /// l'accélérateur à appliquer pendant un passage, ou NaN quand le conducteur garde la main.
    /// </summary>
    public double Step(DriverInput input, DrivetrainData d, double rpm, double road, int gear, double throttle, bool holding, bool stuck)
    {
        bool pressed = input.Clutch || input.PadClutch;
        _foot = Math.Clamp(_foot + (pressed ? dt / PressSeconds : -dt / Math.Max(.01, d.PedalSeconds)), 0, 1);
        double command = double.NaN, wanted = 1;
        if (input.AutoClutch || holding || _launched)
        {
            if (holding) (_launched, _auto, _open) = (true, 0, 0);
            else if (_launched) Launch(d, rpm, throttle, stuck);
            else
            {
                double from = 1.25 * d.IdleRpm, t = Math.Clamp((Math.Max(rpm, road) - from) / Math.Max(1, .25 * (d.RedlineRpm - from)), 0, 1);
                wanted = gear > 0 ? t * t * (3 - 2 * t) : 1;
                if (_open > 0)
                {
                    _open -= dt;
                    // Les gaz se rouvrent avant la fin du passage : le moteur reste perché, puis l'embrayage le rattrape.
                    if (_blip || _open > .6 * d.ShiftCutSeconds) command = 0;
                    if (_blip && road < d.RedlineRpm)
                    {
                        command = Math.Clamp((1.02 * road - rpm) / 800 + .15, 0, 1);
                        if (Math.Abs(rpm - road) < .03 * road) _open = 0;
                    }
                }
                _auto += Math.Clamp(wanted - _auto, -dt / OpenSeconds, dt / Math.Max(.01, d.ShiftEngageSeconds));
            }
        }
        else (_auto, _open) = (1, 0);
        double target = _open > 0 ? 0 : Math.Min(_auto, 1 - _foot);
        Closed += (target - Closed) * dt / (target < Closed ? BiteSeconds : Math.Max(BiteSeconds, d.ShiftEngageSeconds / 2.7));
        return command;
    }

    /// <summary>Départ arrêté : le disque glisse juste assez pour que le moteur ne s'effondre pas, puis se ferme.</summary>
    private void Launch(DrivetrainData d, double rpm, double throttle, bool stuck)
    {
        _auto = Math.Clamp(Math.Max(_auto, LaunchBite) + Math.Clamp(10 * (rpm / d.LaunchRpm - LaunchKeep), -2, 3) * dt, LaunchBite, 1);
        if ((stuck && _auto > .8) || throttle < .3) _launched = false;
    }
}
