using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace EngineSound.Sim;

/// <summary>Commandes du conducteur, écrites par l'interface.</summary>
public sealed class DriverInput
{
    public volatile bool Throttle, Brake, Clutch, AutoGearbox, PadClutch;
    /// <summary>Accélérateur dosé à la souris, de 0 à 1 ; ignoré tant que la touche est enfoncée.</summary>
    public double Pedal;
    // Manette, de 0 à 1.
    public double PadThrottle, PadBrake;
}

/// <summary>
/// La voiture du jeu : son solveur, à sa fréquence, sur une route plate sans fin. Les voix lisent la même file que dans le jeu ;
/// embrayage, passages, coupures et ralenti viennent donc de la physique, pas du simulateur.
/// </summary>
public sealed class GameCar
{
    public const int Hz = 1000;
    private const float Step = 1f / Hz, RoadAirC = 25f;

    private readonly VehicleSimulator _car;
    private readonly TestRoad _road = new();
    private readonly VehicleSpecs _specs;
    private readonly float[] _ratios;
    private PhysicsTelemetry _telemetry;
    private readonly EngineIrregularitySpecs _defects = new();
    private DrivelineSample _sample;
    private double _due, _hold, _pending;
    private float _yaw;
    private int _wanted;
    private bool _restart, _backfiring;

    public GameCar(VehicleConfiguration physics)
    {
        _specs = physics.ToVehicleSpecs();
        _ratios = _specs.ForwardGearRatios ?? [];
        // Le solveur relit ces valeurs à chaque allumage.
        if (_specs.EngineCylinders is { } cylinders) cylinders.Irregularity = _defects;
        // Adhérence optimale : piste sèche propre, pneus au milieu de leur fenêtre de température.
        _car = new VehicleSimulator(new SimulationSetup(_specs, _road) { Tires = TireStartConditions.Optimal(in _specs, RoadAirC) });
        _car.Reset(new VehicleSpawn(new Vector3(0, 0, _specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity, 0));
        _telemetry = _car.ReadTelemetry();
    }

    /// <summary>Moteur et transmission au dernier pas.</summary>
    public DrivelineSample Sample => _sample;
    public double Throttle { get; private set; }
    public double Brake { get; private set; }
    public double Clutch { get; private set; }
    public int Gear => _telemetry.GearChange.EngagedGear;
    /// <summary>Rapport engagé, ou celui vers lequel la boîte est en train de passer.</summary>
    public int TargetGear => _telemetry.GearChange is { Phase: not GearShiftPhase.Idle, RequestedGear: not 0 } change ? change.RequestedGear : Gear;
    public double Speed => _telemetry.SpeedMps;
    public bool TractionLimited => _telemetry.TractionTorqueFraction < .98f;
    /// <summary>Plus grande vitesse de suspension des quatre roues, en m/s.</summary>
    public double DamperMps => Math.Max(Math.Max(Math.Abs(_telemetry.FrontLeft.SuspensionSpeedMps), Math.Abs(_telemetry.FrontRight.SuspensionSpeedMps)),
        Math.Max(Math.Abs(_telemetry.RearLeft.SuspensionSpeedMps), Math.Abs(_telemetry.RearRight.SuspensionSpeedMps)));
    /// <summary>Glissement moyen des roues motrices, en m/s.</summary>
    public double SpinMps { get; private set; }
    /// <summary>Vrai si la physique a lancé un retour de flamme pendant le dernier <see cref="Advance"/>.</summary>
    public bool Backfired { get; private set; }

    /// <summary>Le jeu n'a pas de contact à couper : la touche ne relance qu'un moteur calé.</summary>
    public void Restart() => _restart = true;

    /// <summary>Défauts du moteur à l'essai ; tous nuls au départ, comme dans le jeu.</summary>
    public void Spoil(EngineIrregularitySpecs wanted) => (_defects.Burn, _defects.Drift, _defects.Transients) = (wanted.Burn, wanted.Drift, wanted.Transients);

    public void Shift(int direction)
    {
        _wanted = Math.Clamp(_wanted + direction, 0, _ratios.Length);
        _pending = 0;
    }

    /// <summary>Une image du conducteur : pédales progressives du simulateur, et boîte automatique si elle est demandée.</summary>
    public void Drive(DriverInput input, double dt)
    {
        double pedal = input.Throttle ? 1 : Math.Clamp(Math.Max(input.Pedal, input.PadThrottle), 0, 1), stop = input.Brake ? 1 : input.PadBrake;
        Throttle = pedal > Throttle ? Math.Min(pedal, Throttle + dt / .18) : Math.Max(pedal, Throttle - dt / .2);
        Brake += Math.Clamp(stop - Brake, -dt / .15, dt / .15);
        Clutch = input.Clutch || input.PadClutch ? 1 : 0;
        // Rétrogradage refusé par la boîte du jeu : la demande retombe.
        _pending = Gear == _wanted ? 0 : _pending + dt;
        if (_pending > .8) (_wanted, _pending) = (Math.Max(0, Gear), 0);
        _hold -= dt;
        if (!input.AutoGearbox || _hold > 0 || Gear <= 0 || Gear != _wanted) return;
        double share = _telemetry.EngineRpm / _specs.EngineRedlineRpm;
        double lower = Gear > 1 ? share * _ratios[Gear - 2] / _ratios[Gear - 1] : 1;
        if (Throttle > .5 && share > .97 && Gear < _ratios.Length) (_wanted, _hold) = (Gear + 1, .5);
        else if (Gear > 1 && lower < .55 + .2 * Brake) (_wanted, _hold) = (Gear - 1, .35);
    }

    /// <summary>Avance la physique de <paramref name="seconds"/> et remplit la file des voix, celle des voix qui s'effacent, et celle des contacts.</summary>
    public void Advance(double seconds, ReadOnlySpan<DrivelineQueue> heard, ContactPlayer contacts)
    {
        for (_due += seconds * Hz; _due >= 1; _due--)
        {
            DriverInputs inputs = new()
            {
                SteeringWheelAngleRad = Straight(), Throttle = (float)Throttle, Brake = (float)Brake, Clutch = (float)Clutch, DigitalClutch = true,
                RequestedGear = _wanted, RestartEngine = _restart
            };
            _restart = false;
            _car.Advance(Step, inputs);
            _car.ReadDriveline(out _sample);
            foreach (DrivelineQueue queue in heard) queue.TryWrite(in _sample);
            _car.TakeContacts(out ContactSample contact);
            _telemetry = _car.ReadTelemetry();
            contacts.Follow(in contact, in _telemetry);
        }
        VehicleRenderSnapshot shown = _car.ReadSnapshot();
        Backfired = shown.IsBackfireTriggered && !_backfiring;
        _backfiring = shown.IsBackfireTriggered;
        double spin = .5 * (shown.WheelAngularSpeedRearLeftRadPerSec + shown.WheelAngularSpeedRearRightRadPerSec);
        SpinMps = Math.Max(0, Math.Abs(spin * _specs.WheelRadiusMeters - Speed) - .03 * Math.Abs(Speed));
    }

    /// <summary>Sol que la physique trouve sous chaque côté de la voiture ; dents du vibreur en mètres.</summary>
    public void SetGround(Ground left, Ground right, double toothM, double heightM) => (_road.Left, _road.Right, _road.ToothM, _road.HeightM) = (left, right, (float)toothM, (float)heightM);

    /// <summary>Tient la voiture dans l'axe.</summary>
    private float Straight()
    {
        VehicleRenderSnapshot state = _car.ReadSnapshot();
        Vector3 forward = Vector3.Transform(Vector3.UnitX, state.Orientation);
        float yaw = MathF.Atan2(forward.Y, forward.X), rate = (yaw - _yaw) * Hz;
        _yaw = yaw;
        return Math.Clamp(-(yaw * 8f + rate * 1.2f + state.PositionMeters.Y * .25f), -3f, 3f);
    }

    /// <summary>Route plate sans fin, dont chaque côté peut changer de sol.</summary>
    private sealed class TestRoad : ITrackQuery
    {
        /// <summary>Longueur d'empreinte d'un pneu de course (m), estimée.</summary>
        private const float PatchM = .13f;
        public Ground Left, Right;
        public float ToothM = .3f, HeightM = .006f;

        public bool TryQuery(in Vector3 position, out TrackSurfaceSample sample)
        {
            Ground ground = position.Y > .35f ? Left : position.Y < -.35f ? Right : Ground.Road;
            sample = new TrackSurfaceSample
            {
                Normal = Vector3.UnitZ, GripScale = 1f,
                Surface = ground switch { Ground.Kerb => SurfaceType.Curb, Ground.Grass => SurfaceType.Grass, Ground.Gravel => SurfaceType.Gravel, Ground.Sand => SurfaceType.Sand, _ => SurfaceType.TarmacDry }
            };
            // Dents arrondies, lissées par l'empreinte du pneu comme le champ de dents des circuits (KerbTeethField). Leur pente compte
            // autant que leur hauteur : c'est elle qui pousse la roue en arrière et secoue la suspension.
            if (ground == Ground.Kerb)
            {
                (float sin, float cos) = MathF.SinCos(2f * MathF.PI * (position.X / ToothM % 1f));
                float across = MathF.PI * PatchM / ToothM, kept = MathF.Sin(across) / across;
                sample.HeightMeters = .5f * HeightM * (1f - kept * cos);
                sample.Normal = Vector3.Normalize(new Vector3(-kept * MathF.PI * HeightM / ToothM * sin, 0f, 1f));
            }
            return true;
        }
    }
}
