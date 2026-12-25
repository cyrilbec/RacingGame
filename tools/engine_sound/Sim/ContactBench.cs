using System.Numerics;
using System.Reflection;
using RacingGame.Audio;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace EngineSound.Sim;

/// <summary>
/// Essais de contact : une seconde voiture du jeu, lancée par son solveur contre un mur, sur un vibreur, en dérive… Rien n'est
/// commandé au son : la voix lit les efforts que la physique publie à chaque pas.
/// </summary>
public static class ContactBench
{
    private const float Step = 1f / GameCar.Hz;
    /// <summary>Pas joués avant l'essai : la voiture se pose, sans qu'on l'entende.</summary>
    private const int Settling = 200;

    /// <summary>Un essai. Vitesses en km/h à la force 0 puis 1 ; <c>YawDeg</c> : cap de la caisse par rapport à sa route.</summary>
    private sealed record Trial(string Name, float SlowKmh, float FastKmh, float Seconds, ImpactMaterial Wall = ImpactMaterial.None, float WallDeg = 0, float YawDeg = 0,
        Func<float, DriverInputs>? Drive = null, bool Free = false, float DropM = 0, float PushNs = 0, SurfaceType Ground = SurfaceType.TarmacDry, float KerbToothM = 0, bool Hug = false);

    private static readonly Trial[] Trials =
    [
        new("mur de béton, de face", 15, 110, 2.6f, ImpactMaterial.Concrete, 90),
        new("mur de béton, en biais", 40, 200, 3, ImpactMaterial.Concrete, 22),
        new("glissière, frottement long", 60, 220, 3.2f, ImpactMaterial.Armco, 6, Hug: true),
        new("autre voiture dans la portière", 60, 160, 1.6f, PushNs: 1),
        new("saut et réception", 90, 160, 1.6f, DropM: .7f),
        new("roues bloquées", 60, 220, 3.5f, Drive: _ => new() { Brake = 1 }, Free: true),
        new("dérive", 60, 130, 4, YawDeg: 14, Drive: t => new() { SteeringWheelAngleRad = MathF.Min(t, .6f) * -2.5f, Throttle = .7f }, Free: true),
        new("patinage au départ", 0, 0, 3.5f, Drive: _ => new() { Throttle = 1 }, Free: true),
        new("vibreur", 60, 200, 2, KerbToothM: .3f),
        new("bac à gravier", 60, 180, 2.5f, Ground: SurfaceType.Gravel)
    ];

    /// <summary>Essais que les touches maintenues lancent.</summary>
    public const int Barrier = 2, Locked = 5, Drift = 6, Kerb = 8;

    public static IReadOnlyList<string> Names { get; } = [.. Trials.Select(t => t.Name)];

    /// <summary>Matériau du mur de l'essai, pour la voix.</summary>
    public static IImpactMaterialLookup Materials(int trial) => new OneMaterial(Trials[trial].Wall);

    /// <summary>
    /// Joue l'essai dans le solveur ; <paramref name="strength"/>, de 0 à 1, règle la vitesse. Rend un relevé par pas, avec le mur vu de la
    /// voiture et la vibration des roues au même pas.
    /// </summary>
    public static ContactSample[] Run(GameVehicle vehicle, int trial, double strength, out AudioSurroundings[] walls, out CabinVibrationSample[] shakes)
    {
        Trial t = Trials[trial];
        VehicleSpecs specs = vehicle.Specs;
        if (t.Free) (specs.Abs, specs.TractionControl) = (null, null);
        float speed = (t.SlowKmh + (t.FastKmh - t.SlowKmh) * (float)Math.Clamp(strength, 0, 1)) / 3.6f;
        // Le mur part devant la voiture, tourné de WallDeg par rapport à sa route ; elle le touche après un quart de seconde environ.
        float angle = t.WallDeg * MathF.PI / 180;
        Vector2 normal = new(-MathF.Sin(angle), MathF.Cos(angle));
        float reach = 2.4f * MathF.Sin(angle) + 1.05f * MathF.Cos(angle);
        Wall? wall = t.Wall == ImpactMaterial.None ? null : new Wall(-normal * (reach + (.25f + Settling * Step) * speed * MathF.Sin(angle)), normal);
        VehicleSimulator car = new(new SimulationSetup(specs, new Ground(t.Ground, t.KerbToothM), wall, Damage: DamageMode.Full) { Tires = TireStartConditions.Optimal(in specs, 25f) });
        car.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .05f + t.DropM), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, t.YawDeg * MathF.PI / 180), 0));
        // Lancée d'un coup, roues déjà à la vitesse de la voiture : comme les essais de choc du dépôt, faute de départ lancé dans le contrat.
        Field("_velocity").SetValue(car, new Vector3(speed, 0, 0));
        Array.Fill((float[])Field("_wheelAngularSpeed").GetValue(car)!, speed * MathF.Cos(t.YawDeg * MathF.PI / 180) / specs.WheelRadiusMeters);
        car.TakeContacts(out _);

        int gear = t.Drive is null || (speed > 1 && t.Drive(0).Throttle <= 0) ? 0 : speed < 1 ? 1 : 3;
        ContactSample[] steps = new ContactSample[(int)(t.Seconds * GameCar.Hz)];
        walls = new AudioSurroundings[steps.Length];
        shakes = new CabinVibrationSample[steps.Length];
        CabinVibrationFilter? filter = vehicle.CabinVibration is { } cabin ? new(GameCar.Hz, cabin.HighPassHz) : null;
        for (int i = -Settling; i < steps.Length; i++)
        {
            DriverInputs inputs = t.Drive?.Invoke(Math.Max(0, i * Step)) ?? new();
            (inputs.RequestedGear, inputs.DigitalClutch) = (gear, true);
            // Contre la glissière : le volant garde trois degrés vers elle.
            if (t.Hug) (inputs.SteeringWheelAngleRad, inputs.Throttle) = (Hold(car, -.05f), .4f);
            // L'autre voiture : comme le solveur du jeu, une impulsion dans la portière.
            if (t.PushNs > 0 && i == 250)
            {
                VehicleState at = car.ReadSnapshotState();
                car.ApplyContactImpulse(at.PositionMeters + Vector3.Transform(new Vector3(.2f, .95f, 0), at.Orientation),
                    Vector3.Transform(new Vector3(0, -1, 0), at.Orientation) * (specs.MassKg * (.5f + 5 * (float)strength)));
            }
            car.Advance(Step, inputs);
            car.TakeContacts(out ContactSample step);
            PhysicsTelemetry wheels = car.ReadTelemetry();
            CabinVibrationSample shake = filter?.Process(0, i, in wheels) ?? default;
            if (i >= 0) (steps[i], walls[i], shakes[i]) = (step, wall?.Around(ReadSnapshotState(car)) ?? default, shake);
        }
        return steps;
    }

    /// <summary>Volant qui tient un cap (rad).</summary>
    private static float Hold(VehicleSimulator car, float heading)
    {
        VehicleState s = ReadSnapshotState(car);
        Vector3 forward = Vector3.Transform(Vector3.UnitX, s.Orientation);
        return Math.Clamp((heading - MathF.Atan2(forward.Y, forward.X)) * 25f - s.AngularVelocityRadPerSec.Z * 2f, -3f, 3f);
    }

    private static FieldInfo Field(string name) => typeof(VehicleSimulator).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static VehicleState ReadSnapshotState(this VehicleSimulator car)
    {
        VehicleRenderSnapshot s = car.ReadSnapshot();
        return new VehicleState(s.PositionMeters, s.Orientation, s.LinearVelocityMps, s.AngularVelocityRadPerSec, s.EngineRpm, s.Gear);
    }

    private sealed class OneMaterial(ImpactMaterial material) : IImpactMaterialLookup
    {
        public ImpactMaterial MaterialAt(Vector3 worldPositionMeters) => material;
    }

    private sealed class Ground(SurfaceType surface, float toothM) : ITrackQuery, ITrackKerbTeeth
    {
        /// <summary>Vibreur sous les roues droites, au pas et à la hauteur (6 mm) de ceux des circuits du jeu.</summary>
        public KerbTeethField? KerbTeeth { get; } = toothM <= 0 ? null
            : new([new KerbStripDefinition("essai", .5f, toothM, .006f, 0, [.. Enumerable.Range(2, 400).Select(x => new float[] { x, -.85f })])]);

        public bool TryQuery(in Vector3 p, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = surface, MaterialId = SurfaceMaterialId.Asphalt };
            if (toothM > 0 && p.Y < -.35f && p.X > 2) (sample.Surface, sample.MaterialId) = (SurfaceType.Curb, SurfaceMaterialId.Curb);
            return true;
        }
    }

    /// <summary>Mur droit sans fin ; l'espace libre est du côté de la normale.</summary>
    private sealed class Wall(Vector2 point, Vector2 normal) : ITrackCollisionQuery
    {
        /// <summary>Le mur à gauche ou à droite de la voiture : sa distance de côté, et un écho d'autant plus fort qu'il la longe.</summary>
        public AudioSurroundings Around(in VehicleState car)
        {
            Vector3 left = Vector3.Transform(Vector3.UnitY, car.Orientation);
            float toward = -Vector2.Dot(new Vector2(left.X, left.Y), normal), away = Vector2.Dot(new Vector2(car.PositionMeters.X, car.PositionMeters.Y) - point, normal);
            float meters = away / MathF.Max(MathF.Abs(toward), 1e-3f), strength = away > 0 && meters < 22 ? MathF.Abs(toward) : 0;
            return toward > 0 ? new(meters, strength, 0, 0, 0, 0) : new(0, 0, meters, strength, 0, 0);
        }

        public bool TryQueryCollision(in Vector3 p, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample
            {
                Normal = new Vector3(normal, 0f), PenetrationMeters = radius - Vector2.Dot(new Vector2(p.X, p.Y) - point, normal), Friction = .5f, Restitution = .07f
            };
            return sample.PenetrationMeters > 0;
        }
    }
}
