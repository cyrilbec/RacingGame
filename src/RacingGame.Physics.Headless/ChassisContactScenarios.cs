using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class ChassisContactScenarios
{
    private const float Dt = 1f / 400f;
    internal static readonly FieldInfo LinearVelocity = VelocityField("_velocity");
    private static readonly FieldInfo AngularVelocity = VelocityField("_angularVelocity");
    private static FieldInfo VelocityField(string name) =>
        typeof(VehicleSimulator).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    public static void Measure(VehicleSpecs specs, StageSetup stage, string mode)
    {
        Trial[] trials = CreateTrials(specs, stage);
        switch (mode)
        {
            case "metrics":
                foreach (Trial trial in trials) Replay(trial);
                break;
            case "cpu":
                RoadFrame road = stage.Course.Road.At(stage.Course.SpawnStation);
                VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
                Trial cruise = new("sans contact de caisse", specs, stage.Terrain, stage.Terrain,
                    spawn.PositionMeters, spawn.Orientation, new Vector3(road.Forward * 16, 0), default,
                    default, null, 160, default, true);
                TimeSteps(cruise);
                TimeSteps(trials[0] with { Name = "impacts répétés", Steps = 8 });
                TimeSteps(trials[2] with { Name = "frôlements répétés sur la spéciale", Steps = 32 });
                break;
            case "queries":
                ProfileQueries(stage);
                break;
        }
    }

    private static Trial[] CreateTrials(VehicleSpecs stock, StageSetup stage)
    {
        VehicleSpecs passive = stock;
        passive.FrontUnsprungWheel = passive.RearUnsprungWheel = null;
        ImportedTrack terrain = stage.Terrain;
        StageProp wallProp = terrain.Props.First(prop => prop.Kind == StagePropKind.Wall);
        StageSolid wall = wallProp.Solids[0];
        StageProp railProp = terrain.Props.First(prop => prop.Kind == StagePropKind.Guardrail);
        StageSolid rail = railProp.Solids[0];
        float wallRadius = .25f;
        passive.ChassisCollisionSpheres = [Sphere(passive, new(1.2f, .48f, 0), wallRadius), Sphere(passive, new(1.2f, -.48f, 0), wallRadius)];
        Vector3 front = wall.Front;
        Vector3 along = Vector3.Cross(Vector3.UnitZ, front);
        Quaternion facing = Yaw(-front);
        Vector3 nose = wall.Center + front * (wall.HalfSize.Z + wallRadius + 1.2f);
        Trial frontal = new("frontal", passive, EmptySurface.Instance, terrain,
            nose + front * .094f, facing, -front * 12, default, front, wall, 64);
        Trial oblique = frontal with
        {
            Name = "oblique", Orientation = Yaw(-front + .33f * along), Velocity = -front * 7f + along * 9f,
            Steps = 64
        };

        Vector3 roadForward = new(stage.Course.Road.At(wallProp.Station).Forward, 0);
        Vector3 outside = -MathF.CopySign(1, Vector3.Dot(roadForward, wall.Right)) * wall.Right;
        Vector3 corner = wall.Center + outside * wall.HalfSize.X + front * wall.HalfSize.Z;
        Vector3 pointA = corner - outside * .55f + front * wallRadius;
        Vector3 pointB = corner + outside * wallRadius - front * .13f;
        VehicleSpecs cornerSpecs = passive;
        Vector3 midpoint = (pointA + pointB) * .5f;
        cornerSpecs.ChassisCollisionSpheres = [Sphere(passive, pointA - midpoint, wallRadius), Sphere(passive, pointB - midpoint, wallRadius)];
        Trial junction = new("angle à deux appuis", cornerSpecs, EmptySurface.Instance, terrain,
            midpoint + .041f * (front + outside), Quaternion.Identity, -7f * (front + outside),
            default, front, wall, 64, outside);

        Vector3 railDirection = Vector3.Dot(rail.Right, new Vector3(stage.Course.Road.At(railProp.Station).Forward, 0)) > 0
            ? rail.Right : -rail.Right;
        Vector3 railNormal = rail.Front;
        if (Vector3.Dot(railNormal, rail.Center - stage.Course.Road.At(railProp.Station).Center) > 0) railNormal = -railNormal;
        VehicleSpecs glideSpecs = stock;
        const float glideRadius = .27f;
        Vector3 glidePosition = rail.Center - railDirection * 1.1f + railNormal * (rail.HalfSize.Z + glideRadius + .035f);
        terrain.TryQuery(glidePosition, out TrackSurfaceSample ground);
        glidePosition.Z = ground.HeightMeters + stock.CenterOfMassHeightMeters - .07f;
        Quaternion glideOrientation = Yaw(railDirection);
        Vector3 glideArm = Vector3.Transform(new Vector3(0, 0, rail.Center.Z - glidePosition.Z), Quaternion.Conjugate(glideOrientation));
        glideSpecs.ChassisCollisionSpheres = [Sphere(stock, glideArm, glideRadius)];
        Trial glide = new("glissière", glideSpecs, terrain, terrain, glidePosition, glideOrientation,
            railDirection * 8f - railNormal * 1.2f, default, railNormal, rail, 220);
        Trial sustained = SustainedScrape(passive, terrain, rail, railDirection, railNormal);

        VehicleSpecs bellySpecs = passive;
        bellySpecs.ChassisCollisionSpheres = [
            Sphere(passive, new(.62f, .46f, -.5f), .24f), Sphere(passive, new(.62f, -.46f, -.5f), .24f),
            Sphere(passive, new(-.62f, .46f, -.5f), .24f), Sphere(passive, new(-.62f, -.46f, -.5f), .24f)
        ];
        Trial belly = new("soubassement", bellySpecs, new BellySurface(), null,
            new(0, 0, 1.20f), Quaternion.Identity, new(0, 0, -4), default, Vector3.UnitZ, null, 320);

        // The chord cuts the rounded upper edge of a real 18 cm rail. Both endpoint spheres are clear.
        Vector3 edge = rail.Center + rail.Up * rail.HalfSize.Y + railNormal * rail.HalfSize.Z;
        Vector3 edgeNormal = Vector3.Normalize(rail.Up + railNormal);
        Vector3 across = Vector3.Normalize(rail.Up - railNormal);
        VehicleSpecs thinSpecs = passive;
        const float thinRadius = .05f;
        thinSpecs.ChassisCollisionSpheres = [Sphere(passive, Vector3.Zero, thinRadius)];
        Trial thin = new("bord mince", thinSpecs, EmptySurface.Instance, terrain,
            edge + edgeNormal * .046f - across * .084f, Quaternion.Identity, across * 74f, default, edgeNormal, rail, 1);
        Trial miss = thin with { Name = "bord libre", Position = thin.Position + edgeNormal * .007f };
        Vector3 axis = Vector3.Normalize(Vector3.Cross(edgeNormal, across));
        const float armLength = 1.5f, rotationSpeed = 48f;
        VehicleSpecs rotatingSpecs = passive;
        rotatingSpecs.InertiaTensorKgM2 = new(1200f);
        rotatingSpecs.InertiaOffDiagonalKgM2 = Vector3.Zero;
        rotatingSpecs.ChassisCollisionSpheres = [Sphere(passive, edgeNormal * armLength, thinRadius)];
        Trial rotating = thin with
        {
            Name = "bord par rotation", Specs = rotatingSpecs, Position = edge + edgeNormal * (.046f - armLength),
            Orientation = Quaternion.CreateFromAxisAngle(axis, -.5f * rotationSpeed * Dt),
            Velocity = Vector3.Zero, Spin = axis * rotationSpeed
        };
        Trial overlap = frontal with
        {
            Name = "recouvrement initial", Position = nose - front * .035f, Velocity = Vector3.Zero, Steps = 40
        };
        return [frontal, oblique, glide, junction, belly, thin, miss, rotating, overlap, sustained];
    }

    private static Trial SustainedScrape(VehicleSpecs specs, ImportedTrack track, StageSolid rail,
        Vector3 along, Vector3 towardRoad)
    {
        // A narrow, banked support lets gravity load the real rail through the body, with the
        // wheels clear. The low-friction belly pads isolate the loss of speed at the rail.
        Vector3 start = rail.Center - along * 1.05f + towardRoad * (rail.HalfSize.Z + .253f);
        Vector3 normal = Vector3.Normalize(rail.Up - towardRoad * .24f);
        float padHeight = -.46f;
        Quaternion yaw = Yaw(along);
        Quaternion inverse = Quaternion.Conjugate(yaw);
        ITrackQuery platform = new BankedStrip(start + rail.Up * padHeight - normal * .10f, towardRoad, normal);
        specs.ChassisCollisionSpheres = [
            Sphere(specs, Vector3.Transform(along * .42f, inverse), .25f), Sphere(specs, Vector3.Transform(-along * .42f, inverse), .25f),
            Pad(.48f, .13f), Pad(.48f, -.13f), Pad(-.48f, .13f), Pad(-.48f, -.13f)
        ];
        return new("frottement soutenu", specs, platform, track, start, yaw, along * 3.8f, default,
            towardRoad, rail, 200, RailScrape: true);

        ChassisCollisionSphere Pad(float longitudinal, float lateral) => Sphere(specs,
            Vector3.Transform(along * longitudinal + towardRoad * lateral + rail.Up * (padHeight + lateral * .24f), inverse),
            .10f, .015f);
    }

    private static ChassisCollisionSphere Sphere(VehicleSpecs specs, Vector3 offset, float radius, float friction = .48f) =>
        new(specs.CenterOfMassFromAxleMidpointMeters + offset, radius, friction, .12f);

    private static Quaternion Yaw(Vector3 heading) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(heading.Y, heading.X));

    private static Result Replay(Trial trial, bool verifyReset = false)
    {
        VehicleSimulator simulator = Create(trial);
        Start(simulator, trial);
        VehicleRenderSnapshot previous = simulator.ReadSnapshot();
        (VehicleRenderSnapshot, PhysicsTelemetry)[]? history = verifyReset ? new (VehicleRenderSnapshot, PhysicsTelemetry)[trial.Steps] : null;
        float initial = Depth(trial, previous), maximum = 0, residual = initial;
        float normalSpeed = 0, tangentSpeed = 0, yaw = 0, firstImpulse = 0, sumImpulse = 0, secondImpulse = 0;
        double maxUnexplainedEnergy = 0, externalWorkUpperBound = 0;
        double startEnergy = KineticEnergy(trial.Specs, previous), previousEnergy = startEnergy;
        int first = -1, lastUnsettled = -1, contactSteps = 0, peakContacts = 0, sideSteps = 0;
        float restSpeed = 0, restSpin = 0;
        for (int i = 0; i < trial.Steps; i++)
        {
            simulator.Step(Dt);
            VehicleRenderSnapshot state = simulator.ReadSnapshot();
            PhysicsTelemetry telemetry = simulator.ReadTelemetry();
            if (history is not null) history[i] = (state, telemetry);
            Vector3 impulse = telemetry.ChassisImpulseNewtonSeconds;
            Vector3 velocity = state.LinearVelocityMps;
            float normal = Vector3.Dot(velocity, trial.Normal);
            residual = Depth(trial, state);
            maximum = MathF.Max(maximum, residual);
            peakContacts = Math.Max(peakContacts, telemetry.ChassisContactCount);
            if (telemetry.ChassisContactCount > 0) contactSteps++;
            if (trial.RailScrape && trial.Solid is { } rail)
            {
                if (trial.Specs.ChassisCollisionSpheres!.Take(2).Any(sphere =>
                    SolidDepth(rail, SphereCenter(trial.Specs, state, sphere), sphere.RadiusMeters) >= -.0015f)) sideSteps++;
                Require(!telemetry.FrontLeft.HasContact && !telemetry.FrontRight.HasContact &&
                    !telemetry.RearLeft.HasContact && !telemetry.RearRight.HasContact,
                    "les roues doivent rester à l’écart du support incliné du frottement");
            }
            if (i >= trial.Steps - 120)
            {
                restSpeed = MathF.Max(restSpeed, velocity.Length());
                restSpin = MathF.Max(restSpin, state.AngularVelocityRadPerSec.Length());
            }
            sumImpulse += impulse.Length();
            if (first < 0 && impulse.LengthSquared() > 1)
            {
                first = i;
                normalSpeed = normal;
                tangentSpeed = (velocity - normal * trial.Normal).Length();
                yaw = state.AngularVelocityRadPerSec.Z;
                firstImpulse = impulse.Length();
                secondImpulse = Vector3.Dot(impulse, trial.SecondNormal);
            }
            if (first >= 0 && (residual > .003f ||
                residual > .0005f && (normal < -.05f || Vector3.Dot(velocity, trial.SecondNormal) < -.05f)))
                lastUnsettled = i;
            if (trial.Specs.FrontUnsprungWheel is null)
            {
                Vector3 force = telemetry.TotalForceNewtons;
                // Trapezoidal external work plus a bound for an impulse anywhere inside the tick.
                double workBound = Dt * (Vector3.Dot(force, (previous.LinearVelocityMps + velocity) * .5f)
                    + .5f * force.Length() * impulse.Length() / trial.Specs.MassKg);
                double energy = KineticEnergy(trial.Specs, state);
                externalWorkUpperBound += workBound;
                maxUnexplainedEnergy = Math.Max(maxUnexplainedEnergy, Math.Max(energy - previousEnergy - workBound,
                    energy - startEnergy - externalWorkUpperBound));
                previousEnergy = energy;
            }
            previous = state;
        }
        if (history is not null)
        {
            Start(simulator, trial);
            for (int i = 0; i < history.Length; i++)
            {
                simulator.Step(Dt);
                Require(history[i].Equals((simulator.ReadSnapshot(), simulator.ReadTelemetry())),
                    $"{trial.Name}: état ou télémétrie différents après reset au pas {i}");
            }
        }
        float stabilization = first < 0 || lastUnsettled == trial.Steps - 1 ? float.NaN :
            Math.Max(0, lastUnsettled + 1 - first) * Dt;
        if (trial.Specs.FrontUnsprungWheel.HasValue) maxUnexplainedEnergy = double.NaN;
        Console.WriteLine(FormattableString.Invariant(
            $"  {trial.Name}: init={initial:F4} m max={maximum:F4} m fin={residual:F4} m; entrée={first + 1} vn={normalSpeed:F3} vt={tangentSpeed:F3} m/s lacet={yaw:F3} rad/s; stable={stabilization:F4} s J={firstImpulse:F2}/{sumImpulse:F2} Ns J2={secondImpulse:F2}; appuis={peakContacts}/{contactSteps} pas; proximité rail={sideSteps} pas; excès={maxUnexplainedEnergy:F3} J; fenêtre finale={restSpeed:F4} m/s {restSpin:F4} rad/s"));
        return new(first, maximum, residual, normalSpeed, tangentSpeed, yaw, stabilization, firstImpulse, secondImpulse,
            contactSteps, peakContacts, sideSteps, maxUnexplainedEnergy, restSpeed, restSpin, previous);
    }

    private static double KineticEnergy(VehicleSpecs specs, VehicleRenderSnapshot state)
    {
        Vector3 w = Vector3.Transform(state.AngularVelocityRadPerSec, Quaternion.Conjugate(state.Orientation));
        Vector3 off = specs.InertiaOffDiagonalKgM2;
        return .5 * (specs.MassKg * state.LinearVelocityMps.LengthSquared() +
            Vector3.Dot(specs.InertiaTensorKgM2, w * w)) + off.X * w.X * w.Y + off.Y * w.X * w.Z + off.Z * w.Y * w.Z;
    }

    private static float Depth(Trial trial, VehicleRenderSnapshot state)
    {
        float depth = 0;
        foreach (ChassisCollisionSphere sphere in trial.Specs.ChassisCollisionSpheres!)
        {
            Vector3 center = SphereCenter(trial.Specs, state, sphere);
            if (trial.Solid is { } solid)
                depth = MathF.Max(depth, SolidDepth(solid, center, sphere.RadiusMeters));
            if (trial.Barriers?.TryQueryCollision(center, sphere.RadiusMeters, out TrackCollisionSample obstacle) == true)
                depth = MathF.Max(depth, obstacle.PenetrationMeters);
            if (trial.Surface.TryQuery(center, out TrackSurfaceSample ground))
                depth = MathF.Max(depth, sphere.RadiusMeters - (center.Z - ground.HeightMeters) * ground.Normal.Z);
        }
        return depth;
    }

    private static Vector3 SphereCenter(VehicleSpecs specs, VehicleRenderSnapshot state, ChassisCollisionSphere sphere) =>
        state.PositionMeters + Vector3.Transform(sphere.CenterMeters - specs.CenterOfMassFromAxleMidpointMeters, state.Orientation);

    private static float SolidDepth(in StageSolid solid, Vector3 point, float radius)
    {
        Vector3 delta = point - solid.Center;
        Vector3 local = new(Vector3.Dot(delta, solid.Right), Vector3.Dot(delta, solid.Up), Vector3.Dot(delta, solid.Front));
        Vector3 gap = Vector3.Abs(local) - solid.HalfSize;
        float distance = Vector3.Max(gap, Vector3.Zero).Length() + MathF.Min(0, MathF.Max(gap.X, MathF.Max(gap.Y, gap.Z)));
        return radius - distance;
    }

    private static VehicleSimulator Create(Trial trial) => new(new SimulationSetup(trial.Specs, trial.Surface, trial.Barriers));

    private static void Start(VehicleSimulator simulator, Trial trial)
    {
        simulator.ResetVehicle(trial.Position, trial.Orientation);
        LinearVelocity.SetValue(simulator, trial.Velocity);
        AngularVelocity.SetValue(simulator, trial.Spin);
        simulator.SetDriverInputs(trial.Rolling ? new DriverInputs { RequestedGear = 3, Throttle = .3f } : default);
    }

    private static void TimeSteps(Trial trial)
    {
        VehicleSimulator simulator = Create(trial);
        int resets = 16000 / trial.Steps;
        for (int i = 0; i < 2400 / trial.Steps; i++)
        {
            Start(simulator, trial);
            for (int step = 0; step < trial.Steps; step++) simulator.Step(Dt);
        }
        long[] elapsed = new long[resets * trial.Steps];
        int contactSteps = 0;
        long allocated = 0;
        for (int i = 0; i < resets; i++)
        {
            Start(simulator, trial);
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int step = 0; step < trial.Steps; step++)
            {
                long start = Stopwatch.GetTimestamp();
                simulator.Step(Dt);
                elapsed[i * trial.Steps + step] = Stopwatch.GetTimestamp() - start;
                if (simulator.ReadTelemetry().ChassisContactCount > 0) contactSteps++;
            }
            allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
        }
        PrintTime(trial.Name, elapsed, $"appuis sur {contactSteps} pas, allocations={allocated} o");
    }

    private static void ProfileQueries(StageSetup stage)
    {
        ImportedTrack terrain = stage.Terrain;
        int solids = terrain.Props.Sum(prop => prop.Solids.Count);
        Vector3[] points = Enumerable.Range(0, 2048).Select(i => stage.Course.Road.At(i * stage.Course.Road.Length / 2048).Center).ToArray();
        long[] times = new long[points.Length * 20];
        for (int pass = 0; pass < 3; pass++)
            foreach (Vector3 point in points) terrain.TryQueryCollision(point, .35f, out _);
        for (int i = 0; i < times.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            terrain.TryQueryCollision(points[i % points.Length], .35f, out _);
            times[i] = Stopwatch.GetTimestamp() - start;
        }
        PrintTime("requête statique sur le tracé", times, $"{solids} volumes");
    }

    private static void PrintTime(string name, long[] samples, string details)
    {
        Array.Sort(samples);
        double microseconds = 1e6 / Stopwatch.Frequency;
        Console.WriteLine(FormattableString.Invariant(
            $"  ~ {name}: N={samples.Length} p50={samples[samples.Length / 2] * microseconds:F2} µs p99={samples[(int)Math.Ceiling(.99 * samples.Length) - 1] * microseconds:F2} µs; {details}"));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed record Trial(string Name, VehicleSpecs Specs, ITrackQuery Surface, ITrackCollisionQuery? Barriers,
        Vector3 Position, Quaternion Orientation, Vector3 Velocity, Vector3 Spin, Vector3 Normal, StageSolid? Solid, int Steps,
        Vector3 SecondNormal = default, bool Rolling = false, bool RailScrape = false);

    private readonly record struct Result(int First, float Maximum, float Residual, float Normal, float Tangent, float Yaw,
        float Stabilization, float FirstImpulse, float SecondImpulse, int ContactSteps, int PeakContacts, int SideSteps,
        double UnexplainedEnergy, float RestSpeed, float RestSpin, VehicleRenderSnapshot Final);

    private sealed class EmptySurface : ITrackQuery
    {
        public static EmptySurface Instance { get; } = new();
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample) { sample = default; return false; }
    }

    private sealed class BellySurface : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new() { Normal = Vector3.UnitZ, GripScale = 1, Surface = SurfaceType.TarmacDry };
            return MathF.Abs(point.X) < .9f;
        }
    }

    private sealed class BankedStrip(Vector3 origin, Vector3 across, Vector3 normal) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            Vector3 delta = point - origin;
            float height = origin.Z - (delta.X * normal.X + delta.Y * normal.Y) / normal.Z;
            sample = new() { HeightMeters = height, Normal = normal, GripScale = 1, Surface = SurfaceType.TarmacDry };
            return MathF.Abs(Vector3.Dot(delta, across)) < .43f;
        }
    }

    private sealed class LegacyWall : ITrackCollisionQuery
    {
        public bool TryQueryCollision(in Vector3 point, float radius, out TrackCollisionSample sample)
        {
            sample = new() { Normal = -Vector3.UnitX, PenetrationMeters = point.X + radius - 2f, Friction = .5f, Restitution = .07f };
            return sample.PenetrationMeters > 0;
        }
    }
}
