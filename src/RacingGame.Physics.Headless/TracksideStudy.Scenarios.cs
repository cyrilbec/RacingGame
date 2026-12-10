using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static partial class TracksideStudy
{
    private const float SphereRadius = .1f, ConeRadius = .12f, Stroke = .85f;
    private const int Hz = 1000;

    // A single sphere centred on the mass reference isolates the normal response.
    private static VehicleSpecs Instrument(VehicleSpecs specs)
    {
        specs.ChassisCollisionSpheres = [new(specs.CenterOfMassFromAxleMidpointMeters, SphereRadius, .48f, .12f)];
        return specs;
    }

    private static void SetVelocity(VehicleSimulator solver, Vector3 velocity) =>
        ChassisContactScenarios.LinearVelocity.SetValue(solver, velocity);

    private static IDriverCommandSource ScenarioDriver(World world, IChassisCollisionBody[] cars) =>
        Environment.GetEnvironmentVariable("RG_TRACKSIDE_STUDY") == "1"
            ? new StudyDriver(world, cars) : new AdversairesScenarios.ConstantDriver(default);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private readonly record struct Impact(float Peak, float BrakeTimeMs, float Rebound, float Depth, float EnergyLost, float SpeedAtBacking);

    private static Impact ImpactAgainst(VehicleSpecs specs, StageSetup stage, float speed, bool soft, int hz, out double microseconds, bool measure = false)
    {
        // Suspend the car above the road for 300 ms to remove tire/road braking.
        Vector3 start = stage.GetSpawn(specs, out _).PositionMeters + 2 * Vector3.UnitZ;
        Vector3 face = start + (SphereRadius + .12f) * Vector3.UnitX;
        StageSolid layer = new(face + Stroke / 2 * Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, new(3, 2, Stroke / 2));
        Vector3 backing = face + (soft ? Stroke : 0) * Vector3.UnitX;
        StageCollisionQuery wall = new([layer with { Center = backing + .02f * Vector3.UnitX, HalfSize = new(3, 2, .02f) }]);
        VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain, wall));
        World world = new([], default, soft ? layer : null);
        using PhysicsSession session = new(solver, ScenarioDriver(world, [solver]), rate: new(hz));
        session.Reset(new(start, Quaternion.Identity));
        SetVelocity(solver, speed * Vector3.UnitX);
        float previous = speed, peak = 0, depth = 0, rebound = 0, atBacking = 0;
        int brakeStart = -1, brakeEnd = -1;
        long ticks = 0;
        int timedSteps = measure ? hz / 20 : 0;
        for (int step = 0; step < 3 * hz / 10; step++)
        {
            long startTime = step < timedSteps ? Stopwatch.GetTimestamp() : 0;
            session.Advance();
            if (step < timedSteps) ticks += Stopwatch.GetTimestamp() - startTime;
            solver.GetCollisionSphere(0, out Vector3 center, out float radius, out _, out _);
            float vx = solver.ReadSnapshot().LinearVelocityMps.X;
            float penetration = center.X + radius - face.X;
            depth = MathF.Max(depth, penetration);
            if (penetration >= Stroke - previous / hz - .002f) atBacking = MathF.Max(atBacking, previous);
            peak = MathF.Max(peak, (previous - vx) * hz);
            if (vx < .9f * speed && brakeStart < 0) brakeStart = step;
            if (vx < .1f * speed && brakeEnd < 0) brakeEnd = step;
            rebound = MathF.Max(rebound, -vx);
            previous = vx;
        }
        Check(brakeEnd >= brakeStart && brakeStart >= 0, "Décélération 90–10 % incomplète.");
        Check(world.Cushion == (soft ? layer : null), "Pose de la barrière modifiée.");
        microseconds = measure ? ticks * 1_000_000d / Stopwatch.Frequency / timedSteps : 0;
        return new(peak, (brakeEnd - brakeStart) * (1000f / hz), rebound, depth,
            .5f * specs.MassKg * (speed * speed - rebound * rebound), atBacking);
    }

    public static void Frontal(VehicleSpecs stock, StageSetup stage, float speed)
    {
        VehicleSpecs specs = Instrument(stock);
        Impact wall = ImpactAgainst(specs, stage, speed, false, Hz, out _);
        Impact tire = ImpactAgainst(specs, stage, speed, true, Hz, out _);
        foreach (var (name, m) in new[] { ("mur", wall), ("pneus", tire) })
            Console.WriteLine(FormattableString.Invariant($"  {name} {speed} m/s : pic {m.Peak:F0} m/s², 90–10 % {m.BrakeTimeMs:F0} ms, rebond {m.Rebound:F3} m/s, enfoncement {m.Depth:F4} m, perte axiale {m.EnergyLost:F0} J, entrée butée {m.SpeedAtBacking:F2} m/s"));
        Check(tire.Depth <= Stroke + .002f && tire.EnergyLost > 0, "Traversée de la butée ou gain d’énergie.");
        Check(tire.Peak < wall.Peak && tire.BrakeTimeMs > wall.BrakeTimeMs && tire.Rebound < wall.Rebound,
            "Les pneus doivent freiner sur davantage de pas, avec un pic et un rebond inférieurs au mur.");
        if (speed >= 90) Check(tire.Depth > Stroke - .01f && tire.SpeedAtBacking < .9f * speed, "La butée doit être sollicitée après freinage.");
    }

    public static void ImpactCost(VehicleSpecs stock, StageSetup stage, int hz)
    {
        VehicleSpecs specs = Instrument(stock);
        const int windows = 9;
        double[] wall = new double[windows], tire = new double[windows];
        for (int i = -2; i < windows; i++)
        {
            for (int order = 0; order < 2; order++)
            {
                bool soft = ((i + order) & 1) != 0;
                ImpactAgainst(specs, stage, 35, soft, hz, out double cost, measure: true);
                if (i >= 0) (soft ? tire : wall)[i] = cost;
            }
        }
        Array.Sort(wall);
        Array.Sort(tire);
        Console.WriteLine($"  médiane de {windows} chocs, premiers 50 ms : mur {wall[windows / 2]:F2} µs/pas, pneus {tire[windows / 2]:F2} µs/pas");
    }

    private sealed class ConeRig : IDisposable
    {
        public readonly VehicleSimulator Player;
        public readonly VehicleSimulator Other;
        public readonly World World;
        public readonly PhysicsSession Session;
        public readonly Vector3 Origin;
        public readonly VehicleSpawn Spawn;
        public ConeRig(VehicleSpecs stock, StageSetup stage, bool two = false)
        {
            VehicleSpecs specs = Instrument(stock);
            Origin = stage.GetSpawn(specs, out _).PositionMeters;
            Player = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
            Other = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, AdvancesTrackState: false));
            World = new([Origin], Vector3.Zero);
            Spawn = Approach(Origin, -1);
            Session = new(Player, ScenarioDriver(World, two ? [Player, Other] : [Player]), rate: new(Hz));
            if (two) Session.AddOpponent(Other, new AdversairesScenarios.ConstantDriver(default), Approach(Origin, 1));
            Reset();
        }

        // The vehicle builds its mass response on its first step after a reset.
        public void Reset()
        {
            Session.Reset(Spawn);
            Session.Advance();
        }

        public static VehicleSpawn Approach(Vector3 plot, int side) =>
            new(plot + side * (SphereRadius + ConeRadius + .002f) * Vector3.UnitX, Quaternion.Identity);
        public void Strike()
        {
            SetVelocity(Player, 5 * Vector3.UnitX);
            for (int i = 0; i < 3; i++) Session.Advance();
            Check(World.Strikes[0] > 0 && World.Velocities[0].X > 0 && World.MaxImpulseError < .01f,
                "Transfert réciproque absent ou déséquilibré.");
        }
        public void Dispose() => Session.Dispose();
    }

    public static void StrikeAgain(VehicleSpecs stock, StageSetup stage)
    {
        using ConeRig rig = new(stock, stage);
        rig.Strike();
        Vector3 firstVelocity = rig.World.Velocities[0];
        ((IVehicleSimulation)rig.Player).Reset(new(rig.Origin - 5 * Vector3.UnitX, Quaternion.Identity));
        int steps = 0;
        while (rig.World.ActiveCount > 0 && steps++ < 2500) rig.Session.Advance();
        Vector3 rest = rig.World.Positions[0];
        Check(steps is > 0 and < 2500 && Vector3.Distance(rest, rig.Origin) > .1f, "Le plot doit se déplacer puis s’endormir.");
        for (int i = 0; i < 100; i++) rig.Session.Advance();
        Check(rig.World.Positions[0] == rest && rig.World.Velocities[0] == default, "Le plot au repos dérive.");
        ((IVehicleSimulation)rig.Player).Reset(ConeRig.Approach(rest, -1));
        rig.Session.Advance();
        int before = rig.World.Strikes[0];
        rig.Strike();
        Console.WriteLine($"  vitesse après premier choc {firstVelocity.X:F3} m/s, repos à {Vector3.Distance(rest, rig.Origin):F3} m après {steps} ms, réveil {rig.World.Velocities[0].X:F3} m/s, écart d’impulsion {rig.World.MaxImpulseError:F5} N·s");
        Check(rig.World.Strikes[0] > before && rig.World.ActiveCount == 1, "Le second choc doit réveiller le même plot.");
    }

    public static void TwoCars(VehicleSpecs stock, StageSetup stage)
    {
        using ConeRig rig = new(stock, stage, true);
        SetVelocity(rig.Player, 5 * Vector3.UnitX);
        SetVelocity(rig.Other, -5 * Vector3.UnitX);
        rig.Session.Advance();
        Console.WriteLine($"  chocs {rig.World.Strikes[0]} + {rig.World.Strikes[1]}, vitesse du plot lue par la deuxième voiture {rig.World.BeforeStrike[1].X:F3} m/s, finale {rig.World.Velocities[0].X:F3} m/s, écart {rig.World.MaxImpulseError:F5} N·s");
        Check(rig.World.Strikes is [1, 1] && rig.World.BeforeStrike[1].X > 0 && rig.World.Velocities[0].X < 0 &&
            rig.World.MaxImpulseError < .01f && rig.Session.CarContactCount == 0, "Les deux voitures doivent agir sur le même état.");
    }

    public static void ResetAttempt(VehicleSpecs stock, StageSetup stage)
    {
        using ConeRig rig = new(stock, stage);
        rig.Strike();
        var after = (rig.World.Positions[0], rig.World.Velocities[0], rig.World.Strikes[0]);
        rig.Reset();
        Check(rig.World.ActiveCount == 0 && rig.World.Positions[0] == rig.Origin && rig.World.Strikes[0] == 0
            && rig.World.Velocities[0] == default, "État initial du plot non restauré.");
        rig.Strike();
        Check(after == (rig.World.Positions[0], rig.World.Velocities[0], rig.World.Strikes[0]), "Le choc rejoué diffère après Reset.");
        Console.WriteLine($"  tentative {rig.Session.Attempt}, position, vitesse et nombre de contacts identiques après 3 pas.");
    }
}
