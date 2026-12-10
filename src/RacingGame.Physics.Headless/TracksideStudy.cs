using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

// Prototype confined to the headless executable. One world per attempt, stepped once on the
// player's simulation thread, immediately before all vehicle solvers consume external impulses.
internal static partial class TracksideStudy
{
    private sealed class StudyDriver(World world, IChassisCollisionBody[] cars) : IDriverCommandSource
    {
        public void Reset() => world.Reset();
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            world.Step(cars, step.DeltaSeconds);
            return default;
        }
    }

    public static void Benchmark(VehicleSpecs specs, StageSetup stage, int hz, int count, bool prototype)
    {
        VehicleSpawn spawn = stage.GetSpawn(specs, out _);
        VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        Vector3[] positions = new Vector3[count];
        for (int i = 0; i < count; i++)
            positions[i] = spawn.PositionMeters + new Vector3(3 + 0.4f * i, 2, 0);
        World world = new(positions, new Vector3(25, 0, 0));
        IDriverCommandSource source = prototype ? new StudyDriver(world, [solver]) : new AdversairesScenarios.ConstantDriver(default);
        using PhysicsSession session = new(solver, source, rate: new(hz));
        RealtimePhysicsLoop loop = new(session, spawn);
        loop.Start();
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(3.2));
            RealtimeLoopMetrics m = loop.Metrics;
            if (!m.WindowComplete) throw new InvalidOperationException("Fenêtre de cadence incomplète.");
            Console.WriteLine(FormattableString.Invariant(
                $"  {m.AchievedHz:F1} Hz, {m.AverageCalculationMs * 1000 / (hz / 1000):F2} µs/pas, max {m.MaxCalculationMs:F3} ms/lot, p99 {m.P99LatenessMs:F1} ms, abandons {m.DroppedBatches}, {m.AllocatedBytes} octets"));
            if (prototype && world.ActiveCount != count)
                throw new InvalidOperationException($"Charge active finale {world.ActiveCount}/{count}.");
            if (m.DroppedBatches != 0 || (hz == 1000 && (m.P99LatenessMs > 1 || m.AllocatedBytes != 0))
                || (hz == 2000 && m.AchievedHz is < 1990 or > 2010))
                throw new BenchThresholdException($"Cadence {m.AchievedHz:F1} Hz, p99 {m.P99LatenessMs:F1} ms, abandons {m.DroppedBatches}, {m.AllocatedBytes} octets.");
        }
        finally
        {
            if (!loop.Stop(HeadlessEnvironment.Guard)) throw new InvalidOperationException("Arrêt du banc impossible.");
        }
    }

    private sealed class World(Vector3[] starts, Vector3 velocity, StageSolid? cushion = null)
    {
        private const float ConeMassKg = 5, SlideDeceleration = 4;
        public readonly Vector3[] Positions = (Vector3[])starts.Clone();
        public readonly Vector3[] Velocities = new Vector3[starts.Length];
        public readonly int[] Strikes = new int[2];
        public readonly Vector3[] BeforeStrike = new Vector3[2];
        public float MaxImpulseError { get; private set; }
        public StageSolid? Cushion => cushion;
        public int ActiveCount { get; private set; }
        public void Reset()
        {
            starts.CopyTo(Positions, 0);
            Array.Fill(Velocities, velocity);
            Array.Clear(Strikes);
            Array.Clear(BeforeStrike);
            MaxImpulseError = 0;
            ActiveCount = velocity == default ? 0 : starts.Length;
        }

        public void Step(IChassisCollisionBody[] cars, float dt)
        {
            if (Positions.Length == 0 && Cushion is null) return;
            for (int carIndex = 0; carIndex < cars.Length; carIndex++)
            {
                IChassisCollisionBody body = cars[carIndex];
                if (Cushion is { } layer) Compress(body, layer, dt);
                if (Positions.Length == 0) continue;
                body.GetBoundingSphere(out Vector3 center, out float reach);
                float travel = body.ContactVelocityAt(center).Length() * dt;
                for (int id = 0; id < Positions.Length; id++)
                {
                    float bound = reach + ConeRadius + travel + Velocities[id].Length() * dt;
                    Vector3 offset = center - Positions[id];
                    if (offset.X * offset.X + offset.Y * offset.Y <= bound * bound)
                        StrikeCone(body, carIndex, id, dt);
                }
            }
            ActiveCount = 0;
            for (int id = 0; id < Positions.Length; id++)
            {
                Vector3 v = Velocities[id];
                if (v == default) continue;
                float speed = v.Length();
                float duration = MathF.Min(dt, speed / SlideDeceleration);
                Positions[id] += v * (duration * (1 - .5f * SlideDeceleration * duration / speed));
                Velocities[id] = v * MathF.Max(0, 1 - SlideDeceleration * dt / speed);
                if (Velocities[id] != default) ActiveCount++;
            }
        }

        private static void Compress(IChassisCollisionBody body, StageSolid layer, float dt)
        {
            Vector3 face = layer.Center - layer.HalfSize.Z * layer.Front;
            for (int i = 0; i < body.CollisionSphereCount; i++)
            {
                body.GetCollisionSphere(i, out Vector3 sphere, out float radius, out _, out _);
                Vector3 offset = sphere - face;
                if (MathF.Abs(Vector3.Dot(offset, layer.Right)) > layer.HalfSize.X ||
                    MathF.Abs(Vector3.Dot(offset, layer.Up)) > layer.HalfSize.Y) continue;
                Vector3 point = sphere + radius * layer.Front;
                float speed = Vector3.Dot(body.ContactVelocityAt(point), layer.Front);
                float depth = Vector3.Dot(offset, layer.Front) + radius;
                float duration = depth < 0 && speed > 0 ? MathF.Max(0, dt + depth / speed) : dt;
                if (duration == 0 || depth + MathF.Max(0, speed * dt) < 0) continue;
                // Unilateral, overdamped layer; the rigid rear face uses the stock swept chassis solver.
                float force = MathF.Max(0, 50_000 * MathF.Max(0, depth) + 72_000 * speed);
                body.ApplyContactImpulse(point, -force * duration * layer.Front);
            }
        }

        private void StrikeCone(IChassisCollisionBody body, int car, int id, float dt)
        {
            for (int i = 0; i < body.CollisionSphereCount; i++)
            {
                body.GetCollisionSphere(i, out Vector3 sphere, out float radius, out _, out _);
                Vector3 offset = Positions[id] - sphere;
                if (MathF.Abs(offset.Z) > ConeRadius + radius) continue;
                offset.Z = 0;
                Vector3 relative = Velocities[id] - body.ContactVelocityAt(sphere);
                relative.Z = 0;
                float radiusSum = radius + ConeRadius;
                float gap = offset.LengthSquared() - radiusSum * radiusSum;
                if (gap > 0)
                {
                    float a = relative.LengthSquared(), b = Vector3.Dot(offset, relative);
                    float discriminant = b * b - a * gap;
                    if (b >= 0 || discriminant < 0) continue;
                    float arrival = gap / (-b + MathF.Sqrt(discriminant));
                    if (arrival > dt) continue;
                    offset += arrival * relative;
                }
                if (offset.LengthSquared() < 1e-10f) continue;
                Vector3 normal = Vector3.Normalize(offset);
                Vector3 point = sphere + radius * normal;
                Vector3 carBefore = body.ContactVelocityAt(point);
                Vector3 coneBefore = Velocities[id];
                float closing = Vector3.Dot(carBefore - coneBefore, normal);
                if (closing <= 0) continue;
                float inverse = body.InverseContactMass(point, normal);
                if (!(inverse > 0) || !float.IsFinite(inverse)) continue;
                Vector3 impulse = 1.08f * closing / (inverse + 1f / ConeMassKg) * normal;
                body.ApplyContactImpulse(point, -impulse);
                Velocities[id] += impulse / ConeMassKg;
                float carImpulse = Vector3.Dot(body.ContactVelocityAt(point) - carBefore, normal) / inverse;
                float coneImpulse = ConeMassKg * Vector3.Dot(Velocities[id] - coneBefore, normal);
                MaxImpulseError = MathF.Max(MaxImpulseError, MathF.Abs(carImpulse + coneImpulse));
                BeforeStrike[car] = coneBefore;
                Strikes[car]++;
                break;
            }
        }
    }
}
