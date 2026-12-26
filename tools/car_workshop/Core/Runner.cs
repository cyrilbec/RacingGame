using System.Numerics;
using System.Reflection;
using RacingGame.Host.Workshop;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;

namespace CarWorkshop;

/// <summary>Une voiture du jeu conduite par un essai, sans thread ni horloge : le même essai redonne les mêmes nombres.</summary>
public sealed class Runner
{
    public const int Hz = 1000;
    public const float Step = 1f / Hz, AirC = 25;
    private readonly VehicleSpecs _specs;
    private readonly Chain _chain;
    private float _integral;

    public Runner(Built car, Player player, Terrain terrain, float kmh)
    {
        _specs = car.Specs;
        _chain = new Chain(car, player);
        Car = NewCar(car.Specs, terrain);
        Car.Reset(terrain.Spawn(in _specs));
        Gear = GearFor(in _specs, kmh / 3.6f);
        Launch(Car, in _specs, kmh / 3.6f);
        Target = kmh / 3.6f;
        // La voiture se pose et la transmission s'accorde à la vitesse.
        for (int i = 0; i < 1500; i++) Advance(0, Hold(), 0);
        Log.Clear();
    }

    public VehicleSimulator Car { get; }
    public List<WorkshopPoint> Log { get; } = [];
    public int Gear { get; set; }
    /// <summary>Vitesse tenue par <see cref="Hold"/>, en m/s.</summary>
    public float Target { get; set; }
    public WorkshopPoint Last { get; private set; }

    /// <summary>Piste sèche propre, pneus au milieu de leur fenêtre de température.</summary>
    public static VehicleSimulator NewCar(in VehicleSpecs specs, Terrain terrain) =>
        new(new SimulationSetup(specs, terrain) { Tires = TireStartConditions.Optimal(in specs, AirC) });

    /// <summary>Lance la voiture d'un coup, roues à la bonne vitesse : le contrat du solveur n'a pas de départ lancé (même procédé que le simulateur son).</summary>
    public static void Launch(VehicleSimulator car, in VehicleSpecs specs, float mps)
    {
        if (mps <= 0) return;
        Field("_velocity").SetValue(car, new Vector3(mps, 0, 0));
        Array.Fill((float[])Field("_wheelAngularSpeed").GetValue(car)!, mps / specs.WheelRadiusMeters);
    }

    private static FieldInfo Field(string name) => typeof(VehicleSimulator).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingFieldException(nameof(VehicleSimulator), name);

    /// <summary>Plus petit rapport qui garde le régime sous 80 % du maximum.</summary>
    public static int GearFor(in VehicleSpecs specs, float mps)
    {
        float[] ratios = specs.ForwardGearRatios ?? [];
        for (int i = 0; i < ratios.Length; i++)
            if (mps < .8f * specs.EngineRedlineRpm * MathF.PI / 30 / (ratios[i] * specs.FinalDriveRatio) * specs.WheelRadiusMeters) return i + 1;
        return Math.Max(1, ratios.Length);
    }

    /// <summary>Accélérateur qui tient la vitesse visée.</summary>
    public float Hold(float most = .8f)
    {
        float error = Target - Last.Speed;
        _integral = Math.Clamp(_integral + error * .15f * Step, 0, .6f);
        return Math.Clamp(_integral + .25f * error, 0, most);
    }

    public WorkshopPoint Advance(float wheel, float throttle, float brake, float handbrake = 0)
    {
        DriverInputs inputs = new() { SteeringWheelAngleRad = wheel, Throttle = throttle, Brake = brake, Handbrake = handbrake, RequestedGear = Gear, DigitalClutch = true };
        ForceFeedbackOutput torque = Car.Advance(Step, in inputs).ForceFeedback.GetValueOrDefault();
        PhysicsTelemetry t = Car.ReadTelemetry();
        VehicleRenderSnapshot body = Car.ReadSnapshot();
        Last = WorkshopPoint.Read(in torque, in t, body.Orientation, in inputs, _chain.Push(in torque, wheel), (Log.Count + 1) * Step);
        Log.Add(Last);
        return Last;
    }
}
