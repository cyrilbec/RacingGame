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
                { ContactPositionMeters = new Vector3(Tick * Speed / 400f, 0f, 0f), TireSaturation = Sliding ? 6f : 0f };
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

    private static WheelTelemetry Wheel(float saturation, float watts, bool contact = true) =>
        new(contact, SurfaceType.TarmacDry, 4000f, watts / 40f, 0f, -1f, 0f, 0f, 0f, 0f, 0f) { TireSaturation = saturation };

    /// <summary>Intensity law on synthetic wheels at 40 m/s: both the saturation past the peak and the friction power are required.</summary>
    private static void Mapping()
    {
        SkidMarkSettings s = new();
        float strong = 2f * s.FullWatts, far = 2f * s.FullSaturation;
        float At(float saturation, float watts, bool contact = true) => s.Intensity(Wheel(saturation, watts, contact), 40f);
        Require(s.OnsetSaturation >= 1f, $"un pneu ne marque pas avant le glissement de toute son empreinte (départ {s.OnsetSaturation:F2})");
        Require(At(1f, strong) == 0f && At(s.OnsetSaturation, strong) == 0f, "pneu au pic d'adhérence : aucune trace, quelle que soit la puissance");
        Require(At(far, s.StartWatts) == 0f, "glissement lent (manœuvre) : aucune trace");
        Require(At(far, strong) == 1f, "glissement complet et puissant : trace pleine");
        float middle = At(.5f * (s.OnsetSaturation + s.FullSaturation), strong);
        Require(middle is > .4f and < .6f && At(.5f * (s.OnsetSaturation + s.FullSaturation), .5f * (s.StartWatts + s.FullWatts)) < middle,
            $"trace graduée entre les seuils ({middle:F2})");
        Require(At(far, strong, false) == 0f && At(float.NaN, strong) == 0f && At(far, float.NaN) == 0f, "sans contact ou entrées non finies : aucune trace");
    }

    private static float Strongest(SkidMarkSettings s, in PhysicsTelemetry t) =>
        MathF.Max(MathF.Max(s.Intensity(t.FrontLeft, t.SpeedMps), s.Intensity(t.FrontRight, t.SpeedMps)),
            MathF.Max(s.Intensity(t.RearLeft, t.SpeedMps), s.Intensity(t.RearRight, t.SpeedMps)));

    /// <summary>Constant-radius corner: no mark while the tyres hold near the limit, marks once the car runs wide.</summary>
    private static void Cornering(VehicleSpecs specs)
    {
        const float Radius = 100f, Share = .94f;
        SkidMarkSettings settings = SkidMarkSettings.For(specs.PhysicsModel is not null);
        float wide = 0f;
        float limit = WetTireScenarios.Circle(specs, SurfaceType.TarmacDry, null, Radius, null, 70f, .8f,
            (t, _) => wide = MathF.Max(wide, Strongest(settings, t))).PeakSpeed;
        SkidMarkQueue queue = new();
        SkidMarkEmitter emitter = new(settings, queue, null);
        int tick = 0, points = 0;
        float saturation = 0f, watts = 0f;
        float heldG = WetTireScenarios.Circle(specs, SurfaceType.TarmacDry, null, Radius, Share * limit, 25f, observe: (t, speed) =>
        {
            if (++tick <= 10 * 400) return;
            emitter.Process(1, in t);
            while (queue.TryDequeue(out _)) points++;
            foreach (WheelTelemetry w in (ReadOnlySpan<WheelTelemetry>)[t.FrontLeft, t.FrontRight, t.RearLeft, t.RearRight])
            {
                saturation = MathF.Max(saturation, w.TireSaturation);
                watts = MathF.Max(watts, SkidMarkSettings.SlipPowerWatts(in w, t.SpeedMps));
            }
        }).MeanG;
        Console.WriteLine($"  traces en appui, R {Radius:F0} m : limite {limit:F1} m/s ; tenu à {Share * limit:F1} m/s ({heldG:F2} g) saturation {saturation:F2}, {watts / 1000f:F1} kW de glissement, {points} points ; sortie large intensité {wide:F2}");
        Require(watts > settings.StartWatts, $"l'appui tenu doit dissiper plus que le seuil de puissance pour éprouver le critère de saturation ({watts:F0} W)");
        Require(points == 0, $"appui tenu à {Share:P0} de la vitesse limite : des pneus qui tiennent ne marquent pas ({points} points)");
        Require(wide > 0f, "voiture qui sort large : les pneus qui glissent marquent");
    }

    public static void Verify(VehicleSpecs specs)
    {
        Mapping();
        Cornering(specs);
        int locked = Braking(specs, false);
        int regulated = Braking(specs, true);
        // Mode nouveau : la saturation publiée plafonne à 1, le pic de la brosse ; un ABS qui régule au pic le frôle par moments et laisse de
        // courtes marques faibles (intensité < 0,5, aucune pleine), 4 % de la roue bloquée mesurés : seuil de 10 % au lieu de 2 %.
        int share = specs.PhysicsModel is null ? 50 : 10;
        Require(regulated * share <= locked, $"freinage ABS : {regulated} points contre {locked} roue bloquée ({100 / share} % au plus)");
        // Low speed: the first bite may overshoot the peak before the ABS releases the pressure.
        Braking(specs, true, 45f, 22f);
        NormalDriving(specs);
        Probe probe = new();
        PhysicsSession session = new(probe, probe, assistTrack: new Curb());
        session.ConfigureSkidMarks(SkidMarkSettings.For(specs.PhysicsModel is not null));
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
        session.ConfigureSkidMarks(SkidMarkSettings.For(specs.PhysicsModel is not null));
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        for (int i = 0; i < 400; i++) session.Advance();
        Require(!session.SkidMarks.TryDequeue(out _), "roulage réel à 50 km/h sans trace");
    }
    /// <summary>Full braking on dry tarmac; returns the number of points left by the front-left wheel.</summary>
    private static int Braking(VehicleSpecs specs, bool abs, float startKph = 160f, float endKph = 30f)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSimulator solver = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, 400);
        AbsModulatorScenarios.Drive(solver, specs, startKph / 3.6f, 400);
        PhysicsSession session = new(new WarmSolver(solver), new Brakes(abs), assistTrack: new FlatTrack(SurfaceType.TarmacDry));
        session.ConfigureSkidMarks(SkidMarkSettings.For(specs.PhysicsModel is not null));
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        int starts = 0, count = 0, intense = 0;
        float peakSaturation = 0f, peakIntensity = 0f;
        Vector3 previous = default;
        bool havePrevious = false;
        PhysicsTelemetry last = default;
        for (int i = 0; i < 20 * 400; i++)
        {
            PublishedStep step = session.Advance();
            last = step.Telemetry.GetValueOrDefault();
            peakSaturation = MathF.Max(peakSaturation, last.FrontLeft.TireSaturation);
            while (session.SkidMarks.TryDequeue(out SkidMarkSample sample))
            {
                if (sample.Wheel != 0) continue;
                if (sample.StartsStrip) { starts++; havePrevious = false; }
                if (havePrevious && !abs)
                    Require(MathF.Abs(Vector3.Distance(previous, sample.PositionMeters) - .05f) < .01f, "espacement au freinage");
                previous = sample.PositionMeters; havePrevious = true; count++;
                if (sample.Intensity01 > .8f) intense++;
                peakIntensity = MathF.Max(peakIntensity, sample.Intensity01);
            }
            if (step.Vehicle.State.LinearVelocityMps.X <= endKph / 3.6f) break;
        }
        if (abs)
        {
            int cycles = (int)last.AbsModulator.CycleCount.X;
            // An ABS that regulates keeps the tyre near its peak: no solid mark, whatever the number of cycles.
            Require(cycles > 4 && intense == 0, $"freinage ABS {startKph:F0}–{endKph:F0} km/h : {cycles} cycles, {intense} points intenses");
            Console.WriteLine($"  traces ABS {startKph:F0}–{endKph:F0} km/h : {count} points en {starts} rubans pour {cycles} cycles, saturation max {peakSaturation:F2}, intensité max {peakIntensity:F2}");
        }
        else
        {
            Require(count > 10 && starts == 1 && intense > count * .8f, $"freinage bloqué : {count} points, {starts} rubans, {intense} intenses");
            Console.WriteLine($"  traces roue bloquée {startKph:F0}–{endKph:F0} km/h : {count} points en un ruban, saturation max {peakSaturation:F2}");
        }
        return count;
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
