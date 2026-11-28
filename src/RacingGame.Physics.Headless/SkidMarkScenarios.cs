using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class SkidMarkScenarios
{
    private sealed class Probe : IVehicleSimulation, IPhysicsTelemetrySource, IDriverCommandSource
    {
        public int Tick;
        public bool Sliding = true, Contact = true;
        public float Speed = 80f;
        public VehicleFrame Reset(in VehicleSpawn spawn) { Tick = 0; return Frame(); }
        public VehicleFrame Step(float dt, in DriverInputs command) { Tick++; return Frame(); }
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => default;
        public bool TryReadTelemetry(out PhysicsTelemetry telemetry)
        {
            WheelTelemetry wheel = new(Contact, SurfaceType.TarmacDry, 4000f, Sliding ? 4000f : 0f,
                0f, Sliding ? -1f : 0f, 0f, 0f, 0f, 0f, 0f)
                { ContactPositionMeters = new Vector3(Tick * Speed / 400f, 0f, 0f) };
            telemetry = new PhysicsTelemetry { SpeedMps = Speed, FrontLeft = wheel };
            return true;
        }
        private VehicleFrame Frame() => new(new VehicleState(Vector3.Zero, Quaternion.Identity,
            new Vector3(Speed, 0f, 0f), Vector3.Zero, 900f, 1));
    }
    private sealed class Curb : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        { sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Curb }; return true; }
    }
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }

    public static void Verify(VehicleSpecs specs)
    {
        Braking(specs, false);
        // In this speed range, ABS pressure release can take slip power below the default trace threshold.
        Braking(specs, true, 45f, 22f);
        NormalDriving(specs);
        Probe probe = new();
        PhysicsSession session = new(probe, probe, assistTrack: new Curb());
        session.ConfigureSkidMarks(new SkidMarkSettings());
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        for (int i = 0; i < 100; i++) session.Advance();
        int count = 0, starts = 0; float previous = 0f;
        while (session.SkidMarks.TryDequeue(out SkidMarkSample sample))
        {
            if (count > 0) Require(MathF.Abs(sample.PositionMeters.X - previous - .05f) < .01f, "espacement des traces");
            Require(sample.Intensity01 > .8f && sample.OnCurb && sample.NormalUp == Vector3.UnitZ, "intensité et surface");
            if (sample.StartsStrip) starts++;
            previous = sample.PositionMeters.X; count++;
        }
        Require(count > 300 && starts == 1, "ruban de roue bloquée continu");
        probe.Sliding = false; probe.Speed = 50f / 3.6f;
        for (int i = 0; i < 100; i++) session.Advance();
        Require(!session.SkidMarks.TryDequeue(out _), "roulage normal sans trace");
        probe.Speed = 80f;
        for (int cycle = 0; cycle < 10; cycle++)
        {
            probe.Sliding = true;
            for (int i = 0; i < 4; i++) session.Advance();
            probe.Sliding = false; session.Advance();
        }
        starts = 0;
        while (session.SkidMarks.TryDequeue(out SkidMarkSample sample)) if (sample.StartsStrip) starts++;
        Require(starts == 10, "rupture à chaque interruption de glisse");
        Queue();
        Console.WriteLine($"  traces : {count} points, espacement 5 cm, {starts} rubans après interruptions ; file SPSC");
    }
    private sealed class WarmSolver(VehicleSimulator solver) : IVehicleSimulation, IPhysicsTelemetrySource
    {
        public VehicleFrame Reset(in VehicleSpawn spawn)
        {
            VehicleRenderSnapshot s = solver.ReadSnapshot();
            return new VehicleFrame(new VehicleState(s.PositionMeters, s.Orientation, s.LinearVelocityMps,
                s.AngularVelocityRadPerSec, s.EngineRpm, s.Gear));
        }
        public VehicleFrame Step(float dt, in DriverInputs command) => ((IVehicleSimulation)solver).Step(dt, in command);
        public bool TryReadTelemetry(out PhysicsTelemetry telemetry) => ((IPhysicsTelemetrySource)solver).TryReadTelemetry(out telemetry);
    }
    private sealed class Brakes(bool abs) : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            new() { RequestedGear = 0, Brake = 1f, Cockpit = abs ? default : new CockpitSelection { AbsLevel = 0 } };
    }
    private sealed class Coast : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => default;
    }
    private static void NormalDriving(VehicleSpecs specs)
    {
        VehicleSimulator solver = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, 400);
        AbsModulatorScenarios.Drive(solver, specs, 50f / 3.6f, 400);
        PhysicsSession session = new(new WarmSolver(solver), new Coast(), assistTrack: new FlatTrack(SurfaceType.TarmacDry));
        session.ConfigureSkidMarks(new SkidMarkSettings());
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        for (int i = 0; i < 400; i++) session.Advance();
        Require(!session.SkidMarks.TryDequeue(out _), "roulage réel à 50 km/h sans trace");
    }
    private static void Braking(VehicleSpecs specs, bool abs, float startKph = 160f, float endKph = 30f)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSimulator solver = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, 400);
        AbsModulatorScenarios.Drive(solver, specs, startKph / 3.6f, 400);
        PhysicsSession session = new(new WarmSolver(solver), new Brakes(abs), assistTrack: new FlatTrack(SurfaceType.TarmacDry));
        session.ConfigureSkidMarks(new SkidMarkSettings());
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        int starts = 0, count = 0, intense = 0;
        Vector3 previous = default;
        bool havePrevious = false;
        PhysicsTelemetry last = default;
        for (int i = 0; i < 20 * 400; i++)
        {
            PublishedStep step = session.Advance();
            last = step.Telemetry.GetValueOrDefault();
            while (session.SkidMarks.TryDequeue(out SkidMarkSample sample))
            {
                if (sample.Wheel != 0) continue;
                if (sample.StartsStrip) { starts++; havePrevious = false; }
                if (havePrevious && !abs)
                    Require(MathF.Abs(Vector3.Distance(previous, sample.PositionMeters) - .05f) < .01f, "espacement au freinage");
                previous = sample.PositionMeters; havePrevious = true; count++;
                if (sample.Intensity01 > .8f) intense++;
            }
            if (step.Vehicle.State.LinearVelocityMps.X <= endKph / 3.6f) break;
        }
        if (abs)
        {
            int cycles = (int)last.AbsModulator.CycleCount.X;
            Require(cycles > 4 && Math.Abs(starts - cycles) <= 1, $"rubans ABS {starts}, cycles {cycles}");
            Console.WriteLine($"  traces ABS {startKph:F0}–{endKph:F0} km/h : {starts} rubans pour {cycles} cycles");
        }
        else Require(count > 10 && starts == 1 && intense > count * .8f, $"freinage bloqué : {count} points, {starts} rubans, {intense} intenses");
    }
    private static void Queue()
    {
        const int count = 10000;
        SkidMarkQueue queue = new(count + 1);
        Exception? error = null;
        Thread producer = new(() =>
        {
            for (int i = 0; i < count; i++)
                if (!queue.TryEnqueue(new SkidMarkSample(i, 0, default, default, default, 0, 0, false, false)))
                    error = new InvalidOperationException("perte SPSC");
        });
        producer.Start();
        for (int i = 0; i < count; i++)
        {
            SkidMarkSample sample;
            while (!queue.TryDequeue(out sample)) Thread.Yield();
            Require(sample.Attempt == i, "ordre et absence de duplication SPSC");
        }
        producer.Join();
        Require(error is null && queue.Dropped == 0, "file SPSC sans perte");
    }
}
