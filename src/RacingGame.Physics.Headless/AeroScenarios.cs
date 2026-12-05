using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class AeroScenarios
{
    private const float Dt = 1f / 400f;
    private const float Gravity = 9.80665f;
    private const float Speed200 = 200f / 3.6f;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_angularVelocity")]
    private static extern ref Vector3 Spin(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_position")]
    private static extern ref Vector3 Center(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_orientation")]
    private static extern ref Quaternion Orientation(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);

    public static void Legacy(VehicleSpecs specs)
    {
        specs.Aerodynamics = null;
        VehicleSimulator calm = new(new SimulationSetup(specs, Flat));
        VehicleSimulator wind = new(new SimulationSetup(specs, Flat, Atmosphere: new(.8f, new(-16, 3, 2))));
        VehicleSpawn spawn = Spawn(specs, height: 20f);
        foreach (Vector3 velocity in new Vector3[] { default, new(.05f, 0, 0), new(.051f, 0, 0), new(-30, 5, -4) })
        {
            calm.Reset(spawn);
            wind.Reset(spawn);
            Velocity(calm) = Velocity(wind) = velocity;
            VehicleFrame frame = calm.Step(Dt, default);
            VehicleFrame disturbed = wind.Step(Dt, default, new AeroWake(.5f, .1f));
            float speed = velocity.Length();
            Vector3 drag = speed > .05f ? -velocity * ((specs.AerodynamicDragKgPerMeter ?? .62f) * speed) : default;
            PhysicsTelemetry telemetry = calm.ReadTelemetry();
            Require(telemetry.Aero is null && telemetry.TotalForceNewtons == drag + new Vector3(0, 0, -specs.MassKg * Gravity)
                && disturbed.State == frame.State && disturbed.ForceFeedback == frame.ForceFeedback,
                "la loi historique, son seuil et ses sorties doivent rester identiques avec et sans météo/sillage");
        }
    }

    public static void TopSpeed(VehicleSpecs specs, StageSetup stage)
    {
        (float head, float still, float tail) = (Run(-7f), Run(0f), Run(7f));
        Require(head + 2f < still && still + 2f < tail, "le vent relatif doit ordonner les trois vitesses de pointe");
        Console.WriteLine($"  Vmax vent de face / calme / arrière : {head * 3.6f:F1} / {still * 3.6f:F1} / {tail * 3.6f:F1} km/h.");

        float Run(float wind)
        {
            VehicleSimulator sim = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, new(1.225f, new(wind, 0, 0))));
            VehicleSpawn spawn = stage.GetSpawn(specs, out _) with { InitialGear = 4 };
            Seed(sim, specs, spawn, new Vector3(34, 0, 0));
            DriverInputs command = new() { RequestedGear = 4, Throttle = 1f };
            float distance = 0f;
            for (int tick = 0; tick < 75 * 400 && distance < 2820f; tick++)
                distance = sim.Step(Dt, command).State.PositionMeters.X;
            Require(distance >= 2820f, $"la voiture a quitté le couloir ou n’a pas atteint 2 820 m avec un vent de {wind} m/s");
            double forwardSpeed = 0, wheelPower = 0, dragPower = 0, rollingPower = 0, grossTractionPower = 0;
            int chassisContacts = 0;
            float firstSpeed = Velocity(sim).X;
            const int meanSteps = 1600;
            for (int i = 0; i < meanSteps; i++)
            {
                sim.Step(Dt, command);
                PhysicsTelemetry telemetry = sim.ReadTelemetry();
                ref float[] wheels = ref Wheels(sim);
                float speed = Velocity(sim).X;
                wheelPower += wheels[0] * telemetry.FrontLeft.DriveTorqueNm + wheels[1] * telemetry.FrontRight.DriveTorqueNm +
                    wheels[2] * telemetry.RearLeft.DriveTorqueNm + wheels[3] * telemetry.RearRight.DriveTorqueNm;
                float rolling = TotalLoad(telemetry) * specs.TarmacDryProfile.RollingResistance;
                AeroTelemetry aero = telemetry.Aero!.Value;
                dragPower -= speed * Vector3.Transform(aero.ForceNewtons, Orientation(sim)).X;
                rollingPower += speed * rolling;
                grossTractionPower += speed * (rolling + telemetry.FrontLeft.LongitudinalForceNewtons +
                    telemetry.FrontRight.LongitudinalForceNewtons + telemetry.RearLeft.LongitudinalForceNewtons +
                    telemetry.RearRight.LongitudinalForceNewtons);
                chassisContacts += telemetry.ChassisContactCount;
                forwardSpeed += speed;
            }
            float meanSpeed = (float)(forwardSpeed / meanSteps);
            // The existing wheel solver subtracts rolling resistance inside the contact force.
            // Wheel torque balances that net force. Restore the rolling term to compare gross tractive power.
            double resistancePower = dragPower + rollingPower;
            float lastSpeed = Velocity(sim).X;
            double kineticEnergy = .5 * specs.MassKg * (lastSpeed * lastSpeed - firstSpeed * firstSpeed);
            double kineticSum = kineticEnergy / Dt;
            double error = Math.Abs(grossTractionPower - resistancePower - kineticSum) / resistancePower;
            double slip = Math.Abs(wheelPower - dragPower - kineticSum) / dragPower;
            Require(float.IsFinite(meanSpeed) && MathF.Abs(lastSpeed - firstSpeed) < .45f &&
                error < .015 && slip < .08 && chassisContacts == 0,
                $"équilibre à {wind:+0;-0;0} m/s : {meanSpeed * 3.6f:F1} km/h, Δv {Velocity(sim).X - firstSpeed:F2} m/s, " +
                $"résidu d’énergie {error:P2}, écart des roues au contact {slip:P2}, contacts de caisse {chassisContacts}.");
            Console.WriteLine($"  Vent X {wind:+0;-0;0} m/s : roues {wheelPower / meanSteps / 1000:F1} kW, " +
                $"traction brute {grossTractionPower / meanSteps / 1000:F1} kW, traînée + roulement {resistancePower / meanSteps / 1000:F1} kW, " +
                $"accélération résiduelle {kineticSum / meanSteps / 1000:F1} kW, écart {error:P2}.");
            return meanSpeed;
        }
    }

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
            $"accélération latérale {baselineGrip:F2} → {grip:F2} m/s²");
        Console.WriteLine($"  GT3 à assiette fixe : {Downforce(slow):F0} → {Downforce(fast):F0} N. À 200 km/h : " +
            $"Δcourse {compressionGain * 1000:F1} mm, Δcharge {TotalLoad(loaded) - TotalLoad(unloaded):F0} N, " +
            $"{baselineGrip:F2} → {grip:F2} m/s² et couple de direction {baselineTorque:F2} → {torque:F2} N·m.");

        (PhysicsTelemetry Straight, float PeakAcceleration, float PeakColumnTorque) Cornering(float downforce)
        {
            Seed(car, specs, spawn, new(Speed200, 0, 0));
            AeroWake wake = new(1f, downforce);
            for (int i = 0; i < 400; i++)
            {
                Velocity(car).X = Speed200;
                car.Step(Dt, default, wake);
            }
            PhysicsTelemetry straight = car.ReadTelemetry();
            float peak = 0f, peakTorque = 0f;
            for (int i = 0; i < 200; i++)
            {
                Velocity(car).X = Speed200;
                float previous = Velocity(car).Y;
                float steering = MathF.Min(i / 100f, 1f) * .10f * specs.SteeringRatio;
                VehicleFrame frame = car.Step(Dt, new DriverInputs { SteeringWheelAngleRad = steering }, wake);
                peak = MathF.Max(peak, (Velocity(car).Y - previous) / Dt);
                peakTorque = MathF.Max(peakTorque, MathF.Abs(frame.ForceFeedback!.Value.SteeringWheelTorqueNm));
            }
            return (straight, peak, peakTorque);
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
            long start = Stopwatch.GetTimestamp();
            car.Step(Dt, open);
            durations[i] = Stopwatch.GetTimestamp() - start;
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

    private static void Seed(VehicleSimulator car, VehicleSpecs specs, VehicleSpawn spawn, Vector3 velocity)
    {
        car.Reset(spawn);
        Velocity(car) = velocity;
        Array.Fill(Wheels(car), velocity.X / specs.WheelRadiusMeters);
    }

    private static VehicleSpawn Spawn(VehicleSpecs specs, float height = 0f)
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
