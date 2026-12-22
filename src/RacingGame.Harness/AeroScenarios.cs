using RacingGame.Physics;
using RacingGame.Harness;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public static class AeroScenarios
{
    private const float Dt = 1f / 400f;
    private const float Gravity = 9.80665f;
    private const float Speed200 = 200f / 3.6f;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    public static extern ref Vector3 Velocity(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_angularVelocity")]
    public static extern ref Vector3 Spin(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_position")]
    public static extern ref Vector3 Center(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_orientation")]
    public static extern ref Quaternion Orientation(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);

    public static void Loads(VehicleSpecs specs)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        VehicleSpawn spawn = Spawn(specs);
        AeroTelemetry slow = Measure(car, specs, spawn, new(Speed200 / 2f, 0, 0));
        AeroTelemetry fast = Measure(car, specs, spawn, new(Speed200, 0, 0));
        Require(MathF.Abs(fast.DynamicPressurePa / slow.DynamicPressurePa - 4f) < 1e-5f &&
            Downforce(fast) / Downforce(slow) is > 3.8f and <= 4.01f && fast.FlexFactor < slow.FlexFactor,
            "à assiette égale, q doit quadrupler et la flexion bornée expliquer la petite perte d’appui");
        float expectedPitchMoment = PitchFromAxleLoads(specs, fast);
        Require(MathF.Abs(fast.MomentNm.Y - expectedPitchMoment) < 1f,
            "les bras de levier aux essieux doivent reproduire le moment d’appui");

        var (loaded, grip, torque) = Cornering(1f);
        var (unloaded, baselineGrip, baselineTorque) = Cornering(0f);
        float compressionGain = loaded.FrontLeft.SuspensionCompressionMeters + loaded.RearLeft.SuspensionCompressionMeters -
            unloaded.FrontLeft.SuspensionCompressionMeters - unloaded.RearLeft.SuspensionCompressionMeters;
        Require(compressionGain > .010f && loaded.FrontLeft.TireDeflectionMeters > unloaded.FrontLeft.TireDeflectionMeters &&
            loaded.RearLeft.TireDeflectionMeters > unloaded.RearLeft.TireDeflectionMeters &&
            TotalLoad(loaded) > TotalLoad(unloaded) + 2000f && grip > baselineGrip + 1f &&
            MathF.Abs(torque - baselineTorque) > .5f,
            $"appui GT3 : Δcourse {compressionGain * 1000:F1} mm, Δcharge {TotalLoad(loaded) - TotalLoad(unloaded):F0} N, " +
            $"accélération latérale {baselineGrip:F2} → {grip:F2} m/s², couple de direction {baselineTorque:F2} → {torque:F2} N·m");
        Console.WriteLine($"  GT3 à assiette fixe : {Downforce(slow):F0} → {Downforce(fast):F0} N. À 200 km/h : " +
            $"Δcourse {compressionGain * 1000:F1} mm, Δcharge {TotalLoad(loaded) - TotalLoad(unloaded):F0} N, " +
            $"{baselineGrip:F2} → {grip:F2} m/s² et couple de direction {baselineTorque:F2} → {torque:F2} N·m.");

        (PhysicsTelemetry Straight, float PeakAcceleration, float SettledColumnTorque) Cornering(float downforce)
        {
            Seed(car, specs, spawn, new(Speed200, 0, 0));
            AeroWake wake = new(1f, downforce);
            for (int i = 0; i < 400; i++)
            {
                Velocity(car).X = Speed200;
                car.Step(Dt, default, wake);
            }
            PhysicsTelemetry straight = car.ReadTelemetry();
            float peak = 0f, settledTorque = 0f;
            for (int i = 0; i < 200; i++)
            {
                Velocity(car).X = Speed200;
                float previous = Velocity(car).Y;
                float steering = MathF.Min(i / 100f, 1f) * .10f * specs.SteeringRatio;
                VehicleFrame frame = car.Step(Dt, new DriverInputs { SteeringWheelAngleRad = steering }, wake);
                peak = MathF.Max(peak, (Velocity(car).Y - previous) / Dt);
                // Couple établi (moyenne des 50 derniers pas) et non son pic : le pic tombe au début du braquage (pas 41 à 49 sur 200), pendant le
                // transitoire de la brosse, à 21,7 N·m avec ou sans appui (21,85 avec) parce qu'il ne dépend pas de la charge ; le couple établi, lui,
                // suit la charge (11,7 → 13,1 N·m, +12 % pour +10 % d'accélération latérale).
                if (i >= 150) settledTorque += MathF.Abs(frame.ForceFeedback!.Value.SteeringWheelTorqueNm) / 50f;
            }
            return (straight, peak, settledTorque);
        }
    }

    public static void GroundEffect(VehicleSpecs specs)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        Vector3 speed = new(Speed200, 0, 0);
        VehicleSpawn spawn = Spawn(specs);
        AeroTelemetry level = Measure(car, specs, spawn, speed);

        Seed(car, specs, spawn, speed);
        for (int i = 0; i < 320; i++)
        {
            Velocity(car).X = Speed200;
            car.Step(Dt);
        }
        AeroTelemetry beforeBrake = car.ReadTelemetry().Aero!.Value;
        AeroTelemetry underBrake = beforeBrake;
        for (int i = 0; i < 60; i++)
        {
            car.Step(Dt, new DriverInputs { Brake = .52f });
            AeroTelemetry aero = car.ReadTelemetry().Aero!.Value;
            if (aero.FrontBalance01 > underBrake.FrontBalance01) underBrake = aero;
        }
        Require(underBrake.FrontRideHeightMeters < beforeBrake.FrontRideHeightMeters - .003f &&
            underBrake.FrontBalance01 > beforeBrake.FrontBalance01 + .006f,
            $"au freinage la plongée doit accroître la balance AV ({beforeBrake.FrontBalance01:P2} → {underBrake.FrontBalance01:P2}; hauteur AV {beforeBrake.FrontRideHeightMeters*1000:F1} → {underBrake.FrontRideHeightMeters*1000:F1} mm)");

        AeroTelemetry turning = Measure(car, specs, spawn, speed, steering: .16f * specs.SteeringRatio);
        AeroTelemetry rolled = Measure(car, specs, spawn with { Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .03f) }, speed);
        AeroTelemetry airborne = Measure(car, specs, Spawn(specs, height: 1.5f), speed);
        Require(Downforce(turning) < .96f * Downforce(level) && rolled.MomentNm.X > level.MomentNm.X + 70f &&
            Downforce(airborne) is > 0f && Downforce(airborne) < .4f * Downforce(level),
            "la carte doit tenir compte du braquage, différencier les appuis d’un roulis et conserver un appui résiduel en saut");

        Seed(car, specs, spawn, speed);
        Vector3 low = Center(car) - new Vector3(0, 0, .055f);
        AeroTelemetry first = HoldPose(car, low, spawn.Orientation, speed, 1);
        AeroTelemetry stalled = HoldPose(car, low, spawn.Orientation, speed, 24);
        AeroTelemetry recovering = HoldPose(car, low + new Vector3(0, 0, .055f), spawn.Orientation, speed, 1);
        AeroTelemetry reattached = HoldPose(car, low + new Vector3(0, 0, .055f), spawn.Orientation, speed, 100);
        Require(first.Stall01 is > .08f and < .30f && stalled.Stall01 > .97f && recovering.Stall01 > .85f &&
            reattached.Stall01 < .01f && Downforce(stalled) < .35f * Downforce(level),
            "au ras du sol le flux décroche progressivement puis reprend plus lentement");
        Console.WriteLine($"  Freinage GT3 : balance {beforeBrake.FrontBalance01:P2} → {underBrake.FrontBalance01:P2}. " +
            $"Décrochage {first.Stall01:F2} → {stalled.Stall01:F2} → {recovering.Stall01:F2} → {reattached.Stall01:F3}.");
    }

    public static void ActiveAndRealtime(VehicleSpecs specs)
    {
        AerodynamicsSpec ground = specs.Aerodynamics!;
        specs.Aerodynamics = ground with
        {
            AeroMap = ground.AeroMap! with { ActiveGroup = "drs" },
            ActiveAero =
            [
                new() { Id = "drs", SlewTimeSeconds = .20f, DragMultiplier = .35f, DownforceMultiplier = .65f,
                    MinSpeedMps = 25f, MinThrottle = .2f, MaxLateralAccelerationMps2 = 5f }
            ]
        };
        VehicleSimulator car = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        VehicleSpawn spawn = Spawn(specs) with { InitialGear = 4 };
        DriverInputs open = new() { RequestedGear = 4, Throttle = .45f, ActiveAeroRequested = true };
        DriverInputs brake = open with { Brake = .6f };
        var firstRun = Replay(400);
        var secondRun = Replay(400);
        Require(firstRun == secondRun, "le reset doit reproduire l’état complet de l’aéro active et la trajectoire");
        var faster = Replay(800);
        var finest = Replay(4000);
        float fineError = Vector3.Distance(firstRun.State.PositionMeters, finest.State.PositionMeters);
        Require(fineError < .10f && MathF.Abs(Downforce(firstRun.Aero) - Downforce(finest.Aero)) < 125f,
            $"à 400/4 000 Hz, dérive de position {fineError:F3} m et d’appui {Downforce(firstRun.Aero) - Downforce(finest.Aero):F0} N");
        float distanceError = Vector3.Distance(firstRun.State.PositionMeters, faster.State.PositionMeters);
        Require(distanceError < .10f && MathF.Abs(Downforce(firstRun.Aero) - Downforce(faster.Aero)) < 125f,
            $"à 400/800 Hz, dérive de position {distanceError:F3} m et d’appui {Downforce(firstRun.Aero) - Downforce(faster.Aero):F0} N");

        Seed(car, specs, spawn, new(45, 0, 0));
        for (int i = 0; i < 160; i++) car.Step(Dt, open);
        AeroTelemetry deployed = car.ReadTelemetry().Aero!.Value;
        car.Step(Dt, open with { ActiveAeroRequested = false });
        Require(deployed.ActiveAero.Openings.X == 1f && car.ReadTelemetry().Aero!.Value.ActiveAero.Openings.X < 1f,
            "relâcher la commande doit refermer l’actionneur");

        const int ticks = 4000;
        var durations = new long[ticks];
        Seed(car, specs, spawn, new(45, 0, 0));
        for (int i = 0; i < ticks; i++) car.Step(Dt, open);
        Seed(car, specs, spawn, new(45, 0, 0));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < durations.Length; i++)
        {
            InfoTimingBench timer = InfoTimingBench.Start();
            car.Step(Dt, open);
            durations[i] = timer.Ticks;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(bytes == 0, $"le solveur aéro a alloué {bytes} octets en {ticks} pas");
        Array.Sort(durations);
        double scale = 1e6 / Stopwatch.Frequency;
        Console.WriteLine($"  DRS : 400/800 Hz Δx {distanceError:F4} m, " +
            $"Δappui {MathF.Abs(Downforce(firstRun.Aero) - Downforce(faster.Aero)):F1} N. " +
            $"{ticks} pas GT3 actifs, {bytes} octet.");
        Console.WriteLine($"  ~ pas GT3 actifs : p50 {durations[ticks / 2 - 1] * scale:F2} µs, p99 {durations[ticks * 99 / 100 - 1] * scale:F2} µs.");

        (VehicleState State, AeroTelemetry Aero) Replay(int hz)
        {
            Seed(car, specs, spawn, new(45, 0, 0));
            AeroTelemetry initial = car.ReadTelemetry().Aero.GetValueOrDefault();
            Require(initial.ActiveAero.Openings == default && car.ReadSnapshot().ActiveAero.Count == 1,
                "le reset doit afficher le dispositif fermé et effacer ses états");
            for (int i = 0; i < hz / 10; i++) car.Step(1f / hz, open);
            AeroTelemetry half = car.ReadTelemetry().Aero!.Value;
            for (int i = 0; i < hz / 8; i++) car.Step(1f / hz, open);
            AeroTelemetry full = car.ReadTelemetry().Aero!.Value;
            for (int i = 0; i < hz / 10; i++) car.Step(1f / hz, brake);
            AeroTelemetry closing = car.ReadTelemetry().Aero!.Value;
            VehicleFrame result = default;
            for (int i = 0; i < hz / 8; i++) result = car.Step(1f / hz, brake);
            AeroTelemetry closed = car.ReadTelemetry().Aero!.Value;
            Require(half.ActiveAero.Openings.X is > .49f and < .51f && full.ActiveAero.Openings.X == 1f &&
                full.DragNewtons < half.DragNewtons * .92f && closing.ActiveAero.Openings.X is > .49f and < .51f &&
                closed.ActiveAero.Openings.X == 0f && result.Presentation.ActiveAero == closed.ActiveAero,
                "le DRS doit parcourir sa course en 200 ms et fermer au freinage malgré une commande maintenue");
            return (result.State, closed);
        }
    }

    private static AeroTelemetry Measure(VehicleSimulator car, VehicleSpecs specs, VehicleSpawn spawn,
        Vector3 velocity, float steering = 0f)
    {
        Seed(car, specs, spawn, velocity);
        car.Step(Dt, new DriverInputs { SteeringWheelAngleRad = steering });
        return car.ReadTelemetry().Aero!.Value;
    }

    private static AeroTelemetry HoldPose(VehicleSimulator car, Vector3 center, Quaternion orientation,
        Vector3 velocity, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Center(car) = center;
            Orientation(car) = orientation;
            Velocity(car) = velocity;
            Spin(car) = default;
            car.Step(Dt);
        }
        return car.ReadTelemetry().Aero!.Value;
    }

    public static void Seed(VehicleSimulator car, VehicleSpecs specs, VehicleSpawn spawn, Vector3 velocity)
    {
        car.Reset(spawn);
        Velocity(car) = velocity;
        Array.Fill(Wheels(car), velocity.X / specs.WheelRadiusMeters);
    }

    public static VehicleSpawn Spawn(VehicleSpecs specs, float height = 0f)
    {
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        return new(new Vector3(0f, 0f, height + specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 0);
    }

    private static float PitchFromAxleLoads(in VehicleSpecs specs, in AeroTelemetry aero)
    {
        float frontMass = 2f * (specs.FrontUnsprungWheel?.MassKg ?? 0f);
        float rearMass = 2f * (specs.RearUnsprungWheel?.MassKg ?? 0f);
        float offset = -(frontMass * specs.FrontAxleOffsetMeters + rearMass * specs.RearAxleOffsetMeters) /
            (specs.MassKg - frontMass - rearMass);
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        float sprungZ = specs.CenterOfMassHeightMeters - sag - (frontMass + rearMass) *
            (specs.WheelRadiusMeters - specs.CenterOfMassHeightMeters) / (specs.MassKg - frontMass - rearMass);
        AerodynamicsSpec settings = specs.Aerodynamics!;
        AeroBodySpec body = settings.Body!;
        float bodyDrag = aero.DynamicPressurePa * body.AreaM2 * (body.DragCoefficient +
            settings.CoolingDrag.DuctOpening * settings.CoolingDrag.DragCoefficient);
        float floorZ = (settings.FrontReferenceHeightMeters + settings.RearReferenceHeightMeters) * .5f;
        return aero.FrontDownforceNewtons * (specs.FrontAxleOffsetMeters - offset) +
            aero.RearDownforceNewtons * (specs.RearAxleOffsetMeters - offset) +
            bodyDrag * (sprungZ - body.PositionMeters[2]) + (aero.DragNewtons - bodyDrag) * (sprungZ - floorZ);
    }

    private static float Downforce(in AeroTelemetry aero) => aero.FrontDownforceNewtons + aero.RearDownforceNewtons;
    private static float TotalLoad(in PhysicsTelemetry state) => state.FrontLeft.NormalLoadNewtons + state.FrontRight.NormalLoadNewtons +
        state.RearLeft.NormalLoadNewtons + state.RearRight.NormalLoadNewtons;
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
