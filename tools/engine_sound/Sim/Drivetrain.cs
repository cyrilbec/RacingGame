using System.Text.Json.Nodes;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Données mécaniques lues dans le bloc <c>physics</c> du véhicule ; aucune valeur propre à une voiture.</summary>
public sealed class DrivetrainData
{
    public required (double Rpm, double Nm)[] Torque { get; init; }
    public required double[] Ratios { get; init; }
    /// <summary>Régime maximal du fichier : la courbe de couple s'étire avec celui que l'on choisit.</summary>
    public double CurveRedlineRpm = 8750, TorqueScale = 1;
    public double PeakTorqueNm => Torque.Max(p => p.Nm);
    public double StallRpm = 650;
    public double IdleRpm = 1900, RedlineRpm = 8750, CutRpm = 8750, ResumeRpm = 8475, MinimumCutSeconds = .045;
    public double Inertia = .12, BrakeNmAtIdle = 22, BrakeNmAtRedline = 120, IdleTorqueNm = 140;
    public double FinalDrive = 3.7, Efficiency = .94, ClutchNm = 700, ShiftCutSeconds = .05, ShiftEngageSeconds = .08;
    /// <summary>Embrayage simulé : couple qu'il passe, en part du couple maximal, et temps de retour de la pédale au clavier.</summary>
    public double ClutchFactor = 1.7, PedalSeconds = .2;
    public double MassKg = 1300, WheelRadius = .35, DragArea = .8, LaunchRpm = 3000;

    public static DrivetrainData Load(JsonObject vehicle, EnginePreset preset)
    {
        JsonNode? physics = vehicle["physics"], engine = physics?["engine"], gearbox = physics?["gearbox"];
        double Number(JsonNode? node, double fallback) => node is JsonValue v && v.TryGetValue(out double d) ? d : fallback;
        var torque = engine?["torqueCurve"] is JsonArray curve
            ? curve.Select(p => (Number(p?[0], 0), Number(p?[1], 0))).ToArray()
            : [(preset.IdleRpm, 250), (preset.RedlineRpm * .7, 450), (preset.RedlineRpm, 400)];
        double mass = 0;
        foreach (JsonNode? part in physics?["massComponents"] as JsonArray ?? []) mass += Number(part?["massKg"], 0);
        foreach (string axle in new[] { "front", "rear" })
            mass += 2 * Number(physics?["suspension"]?[axle]?["unsprungWheel"]?["massKg"], 0);
        JsonNode? aero = physics?["aerodynamics"], limiter = engine?["limiter"], dynamics = engine?["dynamics"];
        JsonNode? shift = gearbox?["shiftDynamics"], clutch = gearbox?["clutch"];
        DrivetrainData data = new()
        {
            Torque = torque,
            Ratios = gearbox?["forwardRatios"] is JsonArray ratios ? ratios.Select(r => Number(r, 1)).ToArray() : [3.1, 2.3, 1.8, 1.5, 1.25, 1.05],
            IdleRpm = preset.IdleRpm, RedlineRpm = preset.RedlineRpm
        };
        data.CutRpm = Number(limiter?["cutRpm"], preset.RedlineRpm);
        data.ResumeRpm = Number(limiter?["resumeRpm"], data.CutRpm - 250);
        data.MinimumCutSeconds = Number(limiter?["minimumCutSeconds"], .045);
        data.CurveRedlineRpm = preset.RedlineRpm;
        data.Inertia = Number(dynamics?["inertiaKgM2"], .12) + Number(gearbox?["inputInertiaKgM2"], .05);
        data.BrakeNmAtIdle = Number(dynamics?["engineBrakeNmAtIdle"], 22);
        data.BrakeNmAtRedline = Number(dynamics?["engineBrakeNmAtRedline"], 110);
        data.IdleTorqueNm = Number(dynamics?["idleControlTorqueNm"], 140);
        data.StallRpm = Number(dynamics?["stallRpm"], 650);
        data.FinalDrive = Number(gearbox?["finalDriveRatio"], 3.7);
        data.Efficiency = Number(gearbox?["efficiency"], .94);
        data.ClutchNm = Number(clutch?["staticCapacityNm"], 700);
        data.LaunchRpm = Number(clutch?["assistLaunchRpm"], preset.RedlineRpm * .4);
        data.ShiftCutSeconds = Number(shift?["torqueReductionSeconds"], .02) + Number(shift?["synchronizationSeconds"], .03);
        data.ShiftEngageSeconds = Number(shift?["engagementSeconds"], .02) + Number(shift?["torqueRecoverySeconds"], .06);
        data.WheelRadius = Number(physics?["wheelRadiusMeters"], .35);
        if (mass > 300) data.MassKg = mass;
        double cd = Number(aero?["body"]?["dragCoefficient"], .4) + Number(aero?["coolingDrag"]?["dragCoefficient"], 0);
        data.DragArea = cd * Number(aero?["referenceAreaM2"], 2.0);
        return data;
    }

    /// <summary>Change le régime maximal ; le limiteur garde son écart.</summary>
    public void SetRedline(double rpm)
    {
        double shift = rpm - RedlineRpm;
        RedlineRpm = rpm;
        CutRpm += shift;
        ResumeRpm += shift;
    }

    /// <summary>Change le ralenti ; le régime de calage reste en dessous.</summary>
    public void SetIdle(double rpm)
    {
        IdleRpm = rpm;
        StallRpm = Math.Min(StallRpm, rpm * .5);
    }
}

/// <summary>Commandes du conducteur, écrites par l'interface.</summary>
public sealed class DriverInput
{
    public volatile bool Throttle, Brake, Clutch, Launch;
    public volatile bool AutoClutch = true, AutoGearbox, TractionControl = true;
    /// <summary>Embrayage à glissement et transmission élastique ; faux : passage simplifié, son du jeu.</summary>
    public volatile bool RealClutch = true;
    /// <summary>Limiteur qui retient le régime sans couper l'allumage.</summary>
    public volatile bool SoftLimiter;
    /// <summary>Accélérateur dosé à la souris, de 0 à 1 ; ignoré tant que la touche est enfoncée.</summary>
    public double Pedal;
    // Manette, de 0 à 1.
    public double PadThrottle, PadBrake;
    public volatile bool PadClutch, PadLaunch;
}

/// <summary>
/// Moteur, embrayage, boîte à crabots et voiture, intégrés à chaque échantillon audio : le régime entendu suit la mécanique
/// sans marche. Un seul thread.
/// </summary>
public sealed class Drivetrain(DrivetrainData data, int rate)
{
    private const double Rolling = .015, AirDensity = 1.2, BrakeG = 1.4, GripG = 1.5, DrivenShare = .65, WheelInertia = 3.2;
    private readonly double _dt = 1.0 / rate;
    private const double CrankSeconds = .45;
    private double _omega, _throttle, _clutch = 1, _cutTimer, _shiftTimer, _blipTimer, _autoHold, _cranking, _wheel, _traction = 1;
    private const double FootSeconds = .13;
    private double _pedal, _command = double.NaN;
    private int _target, _shifted;
    private bool _limiting, _catching, _real;
    private readonly ClutchShaft _shaft = new(1.0 / rate);
    private readonly ClutchPilot _pilot = new(1.0 / rate);

    public DrivetrainData Data { get; } = data;
    public bool Running { get; private set; }
    /// <summary>Temps restant au démarreur, en secondes ; 0 une fois le moteur lancé.</summary>
    public double Cranking => _cranking;
    /// <summary>0 point mort, puis les rapports avant.</summary>
    public int Gear { get; private set; }
    public double Speed { get; private set; }
    public double Rpm => _omega * 60 / (2 * Math.PI);
    /// <summary>Charge vue par la combustion, de 0 à 1.</summary>
    public double Load { get; private set; }
    public bool Cut { get; private set; }
    /// <summary>Coupure du passage de rapport seul.</summary>
    public bool ShiftCut { get; private set; }
    public double Throttle => _throttle;
    public double ClutchPedal => 1 - _clutch;
    /// <summary>Embrayage simulé : écart de vitesse au disque (tr/min), disque collé, choc du jeu, arbre d'entrée (tr/min).</summary>
    public double ClutchSlipRpm => _real && Gear > 0 ? (_omega - _shaft.Input) * 30 / Math.PI : 0;
    public bool ClutchStuck => _shaft.Stuck;
    public double Knock => _real ? _shaft.Knock : 0;
    public double BoxRpm => _real && Gear > 0 ? _shaft.Input * 30 / Math.PI : Rpm;
    public double BrakePedal { get; private set; }
    /// <summary>Couple transmis par la boîte, pour le sifflement des pignons (Nm, négatif au frein moteur).</summary>
    public double ShaftTorque { get; private set; }
    public double OutputRps => _wheel / (2 * Math.PI) * Data.FinalDrive;
    /// <summary>Glissement des roues motrices, en m/s.</summary>
    public double Slip => _wheel * Data.WheelRadius - Speed;
    /// <summary>Vrai quand l'antipatinage retient le moteur.</summary>
    public bool TractionActive => _traction < .9;
    /// <summary>Part du couple que garde l'antipatinage ; <see cref="Load"/> l'inclut.</summary>
    public double TractionKeep => _traction;
    /// <summary>1 ou -1 le temps d'un échantillon quand un passage de rapport commence.</summary>
    public int Shifted { get; private set; }
    public double InputRps => Gear > 0 ? OutputRps * Data.Ratios[Gear - 1] : 0;
    /// <summary>Vrai le temps d'un échantillon quand la montée de rapport rallume : bon moment pour une détonation.</summary>
    public bool Banged { get; private set; }

    public void Start()
    {
        if (Running) return;
        Running = true;
        _cranking = CrankSeconds;
        _catching = true;
    }

    public void Stop()
    {
        Running = false;
        _cranking = 0;
        _catching = false;
    }

    public void Shift(int direction)
    {
        int wanted = Math.Clamp((_shiftTimer > 0 ? _target : Gear) + direction, 0, Data.Ratios.Length);
        if (wanted == Gear) return;
        // Rétrogradage refusé s'il ferait dépasser le régime maximal.
        if (direction < 0 && wanted > 0 && OutputRps * Data.Ratios[wanted - 1] * 60 > Data.CutRpm) return;
        _target = wanted;
        _shifted = direction;
        if (_real)
        {
            // Boîte à crabots : le rapport entre tout de suite, l'embrayage absorbe l'écart de vitesse.
            Gear = wanted;
            _shiftTimer = direction > 0 ? Data.ShiftCutSeconds : 0;
            _pilot.Shift(direction < 0 && wanted > 0, Speed, Data);
            return;
        }
        _shiftTimer = Data.ShiftCutSeconds + Data.ShiftEngageSeconds;
        if (direction < 0 && wanted > 0) _blipTimer = Data.ShiftCutSeconds + .02;
    }

    private double TorqueAt(double rpm)
    {
        var t = Data.Torque;
        double scale = Data.TorqueScale;
        rpm *= Data.CurveRedlineRpm / Data.RedlineRpm;
        if (rpm <= t[0].Rpm) return t[0].Nm * scale;
        for (int i = 1; i < t.Length; i++)
            if (rpm <= t[i].Rpm) return scale * (t[i - 1].Nm + (t[i].Nm - t[i - 1].Nm) * (rpm - t[i - 1].Rpm) / (t[i].Rpm - t[i - 1].Rpm));
        return t[^1].Nm * scale;
    }

    /// <summary>Un échantillon ; <paramref name="place"/> donne la souplesse de la transmission, <paramref name="push"/> la poussée inégale des explosions.</summary>
    public void Step(DriverInput input, CarSynthSpec place, double push = 0)
    {
        double rpm = Rpm;
        if (_real != input.RealClutch)
        {
            (_real, _shiftTimer, _target) = (input.RealClutch, 0, Gear);
            _shaft.Release(_omega);
            _pilot.Reset();
        }
        Banged = false;
        (Shifted, _shifted) = (_shifted, 0);
        double pedal = input.Throttle ? 1 : Math.Clamp(Math.Max(input.Pedal, input.PadThrottle), 0, 1);
        // Embrayage simulé : le pied met un temps à bouger, et l'assistance reprend l'accélérateur pendant un passage.
        _pedal += Math.Clamp(pedal - _pedal, -_dt / FootSeconds, _dt / FootSeconds);
        if (_real) pedal = double.IsNaN(_command) ? _pedal : _command;
        _throttle += (pedal - _throttle) * (pedal > _throttle ? _dt / .045 : _dt / (_real ? .012 : .03));
        BrakePedal += ((input.Brake ? 1 : input.PadBrake) - BrakePedal) * _dt / .05;
        bool launch = (input.Launch || input.PadLaunch) && Speed < 4;

        if (input.AutoGearbox && _shiftTimer <= 0 && !(_real && _pilot.Shifting) && Gear > 0 && (_autoHold -= _dt) <= 0)
        {
            if (rpm > Data.CutRpm - 300 && Gear < Data.Ratios.Length && _pedal > .5) { Shift(1); _autoHold = .5; }
            else if (Gear > 1 && rpm < Data.RedlineRpm * (.45 + .1 * BrakePedal)) { Shift(-1); _autoHold = .35; }
        }

        // Embrayage : pédale, ou assistance qui le referme à mesure que le moteur monte au-dessus du ralenti.
        double engage = input.Clutch || input.PadClutch || launch ? 0 : 1;
        if (engage > 0 && input.AutoClutch && Gear is > 0 and <= 2)
        {
            double inputRpm = InputRps * 60;
            double slipStart = Data.IdleRpm * .95, full = Data.IdleRpm + 900 + 2200 * _throttle;
            if (inputRpm < Data.IdleRpm) engage = Math.Clamp((rpm - slipStart) / (full - slipStart), 0, 1);
        }
        double engageFoot = engage;
        if (Gear == 0) engage = 0;
        if (_real)
        {
            _command = _pilot.Step(input, Data, rpm, InputRps * 60, Gear, _throttle, launch, _shaft.Stuck);
            _clutch = Gear > 0 ? _pilot.Closed : Math.Min(_pilot.Closed, engageFoot);
        }
        else _clutch += (engage - _clutch) * (engage > _clutch ? _dt / .09 : _dt / .02);

        // Passage de rapport : allumage coupé et roues désaccouplées, puis réaccouplement.
        bool shifting = _shiftTimer > 0, shiftCut = false;
        if (shifting && _real)
        {
            // Sans assistance, seul l'allumage coupé aide le crabot ; avec elle, l'accélérateur se ferme et l'embrayage s'ouvre.
            _shiftTimer -= _dt;
            shiftCut = !input.AutoClutch;
            Banged = _shiftTimer <= 0 && _pedal > .5;
        }
        else if (shifting)
        {
            _shiftTimer -= _dt;
            bool up = _target > Gear;
            if (_shiftTimer > Data.ShiftEngageSeconds)
            {
                shiftCut = up || (_target == 0);
                if (_target > 0 && !up)
                    _omega += (OutputRps * Data.Ratios[_target - 1] * 2 * Math.PI - _omega) * _dt / .025;
                else if (_target > 0)
                    _omega += (Math.Max(OutputRps * Data.Ratios[_target - 1] * 2 * Math.PI, Data.IdleRpm * Math.PI / 30) - _omega) * _dt / .03;
            }
            else if (Gear != _target)
            {
                Banged = _target > Gear && _throttle > .5;
                Gear = _target;
            }
        }

        // Limiteur : coupure franche, qui dure au moins le temps prévu.
        double cutAt = launch ? Math.Max(Data.LaunchRpm, Data.IdleRpm + 1500) : Data.CutRpm;
        _cutTimer -= _dt;
        if (rpm >= cutAt) { _limiting = true; _cutTimer = launch ? .02 : Data.MinimumCutSeconds; }
        else if (rpm < (launch ? cutAt - 120 : Data.ResumeRpm) && _cutTimer <= 0) _limiting = false;
        double held = 1;
        if (input.SoftLimiter && !launch)
        {
            // Limiteur doux : le couple s'efface à l'approche du régime maximal, sans coupure.
            _limiting = false;
            held = Math.Clamp((cutAt - rpm) / 120, 0, 1);
        }

        // Antipatinage : réduit le couple ; le synthétiseur saute des allumages selon `tractionSkip`.
        double allowed = 1 + .08 * Speed;
        double wantedTraction = input.TractionControl && Slip > allowed ? Math.Clamp(1 - (Slip - allowed) / (1 + .1 * Speed), _real ? .5 : .1, 1) : 1;
        _traction += (wantedTraction - _traction) * (wantedTraction < _traction ? _dt / .015 : _dt / .12);
        ShiftCut = shiftCut;
        Cut = _limiting || shiftCut;

        double flare = Math.Min(Data.IdleRpm * 2.2, Data.RedlineRpm * .4);
        if (_catching && _cranking <= 0 && rpm > flare) _catching = false;
        double demand = _real && !_catching ? _throttle * held * _traction : _catching ? Math.Max(.45, _throttle) : _blipTimer > 0 ? .8 : shifting && _target > Gear ? 0 : _throttle * held * _traction;
        _blipTimer -= _dt;
        double friction = Data.BrakeNmAtIdle + (Data.BrakeNmAtRedline - Data.BrakeNmAtIdle) *
            Math.Clamp((rpm - Data.IdleRpm) / (Data.RedlineRpm - Data.IdleRpm), 0, 1);
        double idle = Running ? Math.Clamp((Data.IdleRpm - rpm) * .5 + friction, 0, Data.IdleTorqueNm) : 0;
        double combustion = Running && !_limiting && !shiftCut ? demand * (TorqueAt(rpm) + friction) : 0;
        double torque = Math.Max(combustion, Running && demand < .2 ? idle : 0) - (rpm > 1 ? friction : 0);
        Load = Running ? Math.Clamp(Math.Max(demand, rpm < Data.IdleRpm * 1.2 ? idle / Math.Max(1, TorqueAt(rpm)) : 0), 0, 1) : 0;

        // Frottement régularisé de l'embrayage.
        double transmitted = 0, overall = 0;
        if (_real)
        {
            torque += push * Data.PeakTorqueNm * Data.TorqueScale;
            if (Gear > 0)
            {
                overall = Data.Ratios[Gear - 1] * Data.FinalDrive;
                double capacity = Data.ClutchFactor * Data.PeakTorqueNm * Data.TorqueScale * _clutch * _clutch;
                _omega = _shaft.Step(_omega, torque, Data.Inertia, _wheel, Data.Ratios[Gear - 1], Data.FinalDrive, capacity, place);
                transmitted = _shaft.TorqueNm;
            }
            else
            {
                _omega = Math.Max(0, _omega + torque / Data.Inertia * _dt);
                _shaft.Release(_omega);
            }
        }
        else if (Gear > 0 && !(shifting && Gear != _target))
        {
            overall = Data.Ratios[Gear - 1] * Data.FinalDrive;
            double slip = _omega - _wheel * overall;
            double capacity = Data.ClutchNm * _clutch * _clutch;
            transmitted = Math.Clamp(slip * 300, -capacity, capacity);
        }
        ShaftTorque = transmitted;

        if (!_real) _omega = Math.Max(0, _omega + (torque - transmitted) / Data.Inertia * _dt);
        // Calage : l'embrayage a arrêté le moteur.
        if (Running && _cranking <= 0 && !_catching && Gear > 0 && _clutch > .5 && Rpm < Data.StallRpm) Running = false;
        if (_cranking > 0)
        {
            // Démarreur : le vilebrequin tourne par à-coups, puis le moteur prend et s'envole avant de retomber au ralenti.
            _cranking -= _dt;
            _omega = (260 + 60 * Math.Sin(_cranking * 90)) * Math.PI / 30;
            Load = .15;
            Cut = false;
        }

        // Roues motrices et pneus : l'effort suit le glissement, jusqu'à la limite d'adhérence.
        double wheelTorque = overall > 0 ? transmitted * overall * (transmitted > 0 ? Data.Efficiency : 1 / Data.Efficiency) : 0;
        double drive = GripG * 9.81 * Data.MassKg * DrivenShare * Math.Tanh(Slip / (.35 + .03 * Speed));
        _wheel = Math.Max(0, _wheel + (wheelTorque - drive * Data.WheelRadius) / WheelInertia * _dt);
        double resist = .5 * AirDensity * Data.DragArea * Speed * Speed + (Speed > .1 ? Rolling * Data.MassKg * 9.81 : 0)
            + BrakePedal * BrakeG * 9.81 * Data.MassKg;
        Speed = Math.Max(0, Speed + (drive - resist) / Data.MassKg * _dt);
    }
}
