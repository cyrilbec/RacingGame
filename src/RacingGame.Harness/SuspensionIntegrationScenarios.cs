using RacingGame.Physics;
using RacingGame.Harness;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;
using RacingGame.Physics.Components.Chassis;

namespace RacingGame.Harness;

/// <summary>
/// Kinematic suspension in the solver. The test corner is a parallelogram: two parallel wishbones and a tie
/// rod of equal length, so the upright translates along a circle of known inclination. The roll-centre height is
/// <c>half track x tan(inclination)</c> and the slope of the path in side view is the tilt of the pivot axes, both known exactly.
/// The coil-over stands above the lower ball joint, so the lever ratios are 1 and the manifest rates are the wheel rates.
/// The expected values come from the virtual work of the ground forces on the wheel path, the inertia of the wheel included.
/// </summary>
public static class SuspensionIntegrationScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float G = 9.80665f;
    private const float ArmMeters = .45f;
    private const float Deg = 180f / MathF.PI;

    private static string F(double value, string format = "F3") => value.ToString(format, CultureInfo.InvariantCulture);

    // ---- vehicles ------------------------------------------------------------------------------------------------

    /// <summary>Test corner, left side: wheel at the track, wheel axis carrying the static camber of the tyre model.
    /// <paramref name="rollCenterMeters"/> tilts the arms in front view, <paramref name="sideTiltRadians"/> the pivot axes in side view.</summary>
    public static SuspensionKinematicsSpecs Corner(in VehicleSpecs v, bool front, float rollCenterMeters, float sideTiltRadians, float armMeters,
        float tieShiftMeters = 0f, float rackPerRadian = 0f, float rackLimitMeters = 0f)
    {
        float half = (front ? v.FrontTrackMeters : v.RearTrackMeters) * .5f;
        float x = front ? v.FrontAxleOffsetMeters : v.RearAxleOffsetMeters;
        float theta = MathF.Atan(rollCenterMeters / half), camber = v.GetTireModel(front).StaticCamberRadians;
        Vector3 wheel = new(x, half, v.WheelRadiusMeters);
        Vector3 lowerOuter = wheel + new Vector3(0f, -.06f, -.18f), upperOuter = lowerOuter + new Vector3(0f, -.04f, .32f);
        Vector3 radial = Tilt(new Vector3(0f, MathF.Cos(theta), -MathF.Sin(theta)) * armMeters, sideTiltRadians);
        Vector3 axis = Tilt(new Vector3(.15f, 0f, 0f), sideTiltRadians);
        Vector3 lowerInner = lowerOuter - radial, upperInner = upperOuter - radial, tieOuter = lowerOuter + new Vector3(-.12f, .03f, .02f);
        return new SuspensionKinematicsSpecs
        {
            UpperInner0 = upperInner + axis, UpperInner1 = upperInner - axis, UpperOuter = upperOuter,
            LowerInner0 = lowerInner + axis, LowerInner1 = lowerInner - axis, LowerOuter = lowerOuter,
            TieRodInner = tieOuter - radial + new Vector3(tieShiftMeters, 0f, 0f), TieRodOuter = tieOuter, WheelCenter = wheel,
            RackTravelPerSteeringRadian = rackPerRadian, RackTravelLimitMeters = rackLimitMeters,
            WheelAxis = new Vector3(0f, MathF.Cos(camber), -MathF.Sin(camber)),
            SpringInner = lowerOuter + new Vector3(0f, 0f, .35f), SpringOuter = lowerOuter, AntiRollOuter = lowerOuter
        };
    }

    private static Vector3 Tilt(Vector3 v, float angle)
    {
        (float s, float c) = MathF.SinCos(angle);
        return new Vector3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
    }

    public static AxleSuspensionSpecs Guided(in VehicleSpecs v, bool front, float rollCenter, float sideTilt, float arm,
        float tieShift = 0f, float rackPerRadian = 0f, float rackLimit = 0f)
    {
        AxleSuspensionSpecs legacy = v.GetSuspension(front);
        SuspensionKinematicsSpecs block = Corner(in v, front, rollCenter, sideTilt, arm, tieShift, rackPerRadian, rackLimit);
        var tables = new SuspensionKinematics(block.ToGeometry(v.WheelRadiusMeters), new KinematicsGrid());
        tables.Sample(0f, 0f, out KinematicPose rest);
        float spring = rest.SpringRatio, bar = rest.AntiRollRatio, s2 = 1f / (spring * spring);
        HydraulicDamperSpecs h = legacy.HydraulicDampers;
        return legacy with
        {
            SpringRateNPerMeter = legacy.SpringRateNPerMeter * s2, DampingNsPerMeter = legacy.DampingNsPerMeter * s2,
            AntiRollRateNPerMeter = legacy.AntiRollRateNPerMeter / (bar * bar),
            HydraulicDampers = h with
            {
                SlowCompressionNsPerMeter = h.SlowCompressionNsPerMeter * s2, FastCompressionNsPerMeter = h.FastCompressionNsPerMeter * s2,
                ReboundNsPerMeter = h.ReboundNsPerMeter * s2, BumpStopForceN = h.BumpStopForceN / spring
            },
            Kinematics = block
        };
    }

    /// <summary>The same car on both layouts: steering geometry and aerodynamics removed (the steered axle keeps its slopes until the
    /// rack steering; the splitter would touch the ground), no road roughness. <paramref name="kinematic"/> false is the wheel
    /// sliding on the vertical axis.</summary>
    public static VehicleSpecs Variant(VehicleSpecs porsche, bool kinematic, float rollCenter = 0f, float sideTilt = 0f, float arm = ArmMeters)
    {
        VehicleSpecs v = porsche;
        v.Steering = null;
        v.Aerodynamics = null;
        v.TarmacDryProfile = v.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        if (!kinematic) return v;
        v.FrontSuspension = Guided(in porsche, true, rollCenter, sideTilt, arm);
        v.RearSuspension = Guided(in porsche, false, rollCenter, sideTilt, arm);
        return v;
    }

    private static VehicleSpecs Undamped(VehicleSpecs v)
    {
        // No dissipation: the dampers and the tyre damping removed, the patch of the tyre made free to slide.
        v.TireStaticStiffness = 1e-4f;
        v.TireStaticVelocityDamping = 1e-4f;
        foreach (bool front in new[] { true, false })
        {
            AxleSuspensionSpecs axle = v.GetSuspension(front) with { DampingNsPerMeter = 0f, HydraulicDampers = default };
            UnsprungWheelSpecs wheel = v.GetUnsprungWheel(front)!.Value with { TireDampingNsPerMeter = 0f };
            if (front) { v.FrontSuspension = axle; v.FrontUnsprungWheel = wheel; }
            else { v.RearSuspension = axle; v.RearUnsprungWheel = wheel; }
        }
        return v;
    }

    // ---- measurements --------------------------------------------------------------------------------------------

    /// <summary>Steady cornering averaged over two seconds. Loads are right wheel minus left wheel (the outer one in a left
    /// turn), per axle; <c>Gen</c> is the force along the wheel travel (spring, damper, bar).</summary>
    public readonly record struct Turn(float LateralG, float RollRad, float FrontLoad, float RearLoad, float FrontGen, float RearGen,
        float FrontLateralN, float RearLateralN, float ColumnTorqueNm = 0f);

    public static Turn SteadyTurn(VehicleSpecs specs, float radius, float speed)
    {
        VehicleSimulator sim = CalibrationEnvelope.Create(specs);
        var straight = new CalibrationEnvelope.StraightDriver(sim, specs);
        straight.ReachSpeed(speed * .85f);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float integral = 0, cooldown = 0, throttle = .4f;
        int gear = straight.Gear, count = 0;
        double[] sum = new double[9];
        const int total = 14 * Hz, measureFrom = 12 * Hz;
        for (int tick = 0; tick < total; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - radius;
            Require(MathF.Abs(error) < 4f, $"la voiture a quitté le cercle de {F(radius, "F0")} m à {F(speed * 3.6f, "F0")} km/h");
            float v = state.LinearVelocityMps.Length();
            float target = speed * Math.Min(1f, .85f + tick / (6f * Hz) * .15f);
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan(error / (6f + radius * .08f));
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
            cooldown = MathF.Max(0, cooldown - Dt);
            if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            throttle = Math.Clamp(throttle + (target - v) * .6f * Dt, 0f, 1f);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(throttle + .3f * (target - v), 0f, 1f)
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            if (tick < measureFrom) continue;
            PhysicsTelemetry t = sim.ReadTelemetry();
            Vector3 up = Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(state.Orientation));
            sum[0] += v * v / radial.Length() / G;
            sum[1] += MathF.Abs(MathF.Atan2(up.Y, up.Z));
            sum[2] += t.FrontRight.NormalLoadNewtons - t.FrontLeft.NormalLoadNewtons;
            sum[3] += t.RearRight.NormalLoadNewtons - t.RearLeft.NormalLoadNewtons;
            sum[4] += t.FrontRight.SuspensionForceNewtons - t.FrontLeft.SuspensionForceNewtons;
            sum[5] += t.RearRight.SuspensionForceNewtons - t.RearLeft.SuspensionForceNewtons;
            sum[6] += t.FrontLeft.LateralForceNewtons + t.FrontRight.LateralForceNewtons;
            sum[7] += t.RearLeft.LateralForceNewtons + t.RearRight.LateralForceNewtons;
            sum[8] += MathF.Abs(t.ForceFeedback?.SteeringWheelTorqueNm ?? 0f);
            count++;
        }
        for (int i = 0; i < sum.Length; i++) sum[i] /= count;
        return new((float)sum[0], (float)sum[1], (float)sum[2], (float)sum[3], (float)sum[4], (float)sum[5], (float)sum[6], (float)sum[7], (float)sum[8]);
    }

    /// <summary>Straight braking, averaged over the second half of the braking: axle sums of the loads, of the travel forces and
    /// of the longitudinal forces.</summary>
    public readonly record struct Brake(float DecelerationG, float PitchRad, float FrontLoad, float RearLoad, float FrontGen, float RearGen,
        float FrontLongitudinalN, float RearLongitudinalN);

    public static Brake Braking(VehicleSpecs specs, float kph, float pedal)
    {
        VehicleSimulator sim = CalibrationEnvelope.Create(specs);
        var driver = new CalibrationEnvelope.StraightDriver(sim, specs);
        Require(driver.ReachSpeed(kph / 3.6f), "vitesse de départ non atteinte");
        for (int i = 0; i < Hz / 2; i++) driver.Step(0f, 0f, neutral: true);
        float speed0 = sim.ReadSnapshot().LinearVelocityMps.Length();
        double[] sum = new double[7];
        int count = 0;
        const int total = Hz * 3 / 2;
        for (int tick = 0; tick < total; tick++)
        {
            driver.Step(0f, pedal, neutral: true);
            if (tick < total / 2) continue;
            PhysicsTelemetry t = sim.ReadTelemetry();
            Vector3 up = Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(sim.ReadSnapshot().Orientation));
            sum[0] += MathF.Asin(Math.Clamp(up.X, -1f, 1f));
            sum[1] += t.FrontLeft.NormalLoadNewtons + t.FrontRight.NormalLoadNewtons;
            sum[2] += t.RearLeft.NormalLoadNewtons + t.RearRight.NormalLoadNewtons;
            sum[3] += t.FrontLeft.SuspensionForceNewtons + t.FrontRight.SuspensionForceNewtons;
            sum[4] += t.RearLeft.SuspensionForceNewtons + t.RearRight.SuspensionForceNewtons;
            sum[5] += t.FrontLeft.LongitudinalForceNewtons + t.FrontRight.LongitudinalForceNewtons;
            sum[6] += t.RearLeft.LongitudinalForceNewtons + t.RearRight.LongitudinalForceNewtons;
            count++;
        }
        for (int i = 0; i < sum.Length; i++) sum[i] /= count;
        float decel = (speed0 - sim.ReadSnapshot().LinearVelocityMps.Length()) / (total * Dt) / G;
        return new(decel, (float)sum[0], (float)sum[1], (float)sum[2], (float)sum[3], (float)sum[4], (float)sum[5], (float)sum[6]);
    }

    // ---- equality without block, vertical guide, manifest --------------------------------------------------------

    private static VehicleSpecs Load(string manifest, bool withKinematics, Action<JsonObject>? edit = null, VehicleSpecs? like = null)
    {
        JsonNode root = JsonNode.Parse(manifest)!;
        JsonObject physics = root["physics"]!.AsObject();
        if (withKinematics)
        {
            physics.Remove("steering");
            physics["suspension"]!["front"]!["kinematics"] = ToJson(like!.Value.GetSuspension(true).Kinematics!);
            physics["suspension"]!["rear"]!["kinematics"] = ToJson(like!.Value.GetSuspension(false).Kinematics!);
        }
        edit?.Invoke(physics);
        return VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString()))).Physics.ToVehicleSpecs();
    }

    private static JsonNode Point(Vector3 p) => new JsonArray(JsonValue.Create(p.X), JsonValue.Create(p.Y), JsonValue.Create(p.Z));

    private static JsonObject ToJson(SuspensionKinematicsSpecs b) => new()
    {
        ["type"] = b.Type, ["upperInner"] = new JsonArray(Point(b.UpperInner0), Point(b.UpperInner1)), ["upperOuter"] = Point(b.UpperOuter),
        ["lowerInner"] = new JsonArray(Point(b.LowerInner0), Point(b.LowerInner1)), ["lowerOuter"] = Point(b.LowerOuter),
        ["tieRodInner"] = Point(b.TieRodInner), ["tieRodOuter"] = Point(b.TieRodOuter), ["wheelCenter"] = Point(b.WheelCenter),
        ["wheelAxis"] = Point(b.WheelAxis), ["springInner"] = Point(b.SpringInner), ["springOuter"] = Point(b.SpringOuter),
        ["antiRollOuter"] = Point(b.AntiRollOuter), ["rackTravelPerSteeringRadian"] = b.RackTravelPerSteeringRadian,
        ["rackTravelLimitMeters"] = b.RackTravelLimitMeters
    };

    /// <summary>The manifest block reaches the specs, a car built from it runs, and the unusable blocks are refused at load.</summary>
    private static void Manifest(VehicleSpecs porsche, string manifest)
    {
        VehicleSpecs source = Variant(porsche, true);
        VehicleSpecs loaded = Load(manifest, true, like: source);
        Require(loaded.IsValid && loaded.FrontSuspension!.Value.Kinematics == source.FrontSuspension!.Value.Kinematics &&
            loaded.RearSuspension!.Value.Kinematics == source.RearSuspension!.Value.Kinematics,
            "physics.suspension.*.kinematics doit atteindre les specs à l'identique");
        VehicleSimulator sim = CalibrationEnvelope.Create(loaded);
        Require(sim.ReadTelemetry().FrontLeft.NormalLoadNewtons > 1000f, "un véhicule chargé depuis le manifeste doit se poser sur ses roues");

        void Refused(string what, Action<JsonObject> edit)
        {
            try { Load(manifest, true, edit, source); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException($"{what} : un bloc kinematics inutilisable doit être refusé au chargement (InvalidDataException)");
        }
        Refused("pivot absent", physics => physics["suspension"]!["front"]!["kinematics"]!.AsObject().Remove("upperInner"));
        Refused("point incomplet", physics => physics["suspension"]!["rear"]!["kinematics"]!["tieRodInner"] = new JsonArray(JsonValue.Create(0f), JsonValue.Create(0f)));
        Refused("type inconnu", physics => physics["suspension"]!["front"]!["kinematics"]!["type"] = "multilink");
        Refused("centre de roue hors de la voie", physics => physics["suspension"]!["front"]!["kinematics"]!["wheelCenter"] = Point(source.FrontSuspension!.Value.Kinematics!.WheelCenter + new Vector3(0f, .2f, 0f)));
        Refused("biellette trop courte pour suivre le débattement", physics =>
        {
            Vector3 outer = source.RearSuspension!.Value.Kinematics!.TieRodOuter;
            physics["suspension"]!["rear"]!["kinematics"]!["tieRodInner"] = Point(outer + new Vector3(-.06f, 0f, 0f));
        });
        // On the steered axle the rack drives the wheels: a block without rack travel is refused together with physics.steering.
        try { Load(manifest, false, physics => physics["suspension"]!["front"]!["kinematics"] = ToJson(source.FrontSuspension!.Value.Kinematics!)); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("kinematics à l'avant avec physics.steering mais sans course de crémaillère : refus attendu");
    }

    // ---- roll centre and anti-dive -------------------------------------------------------------------------------

    // ---- energy, rate, allocation --------------------------------------------------------------------------------

    private static (Vector3 Position, Vector3 Velocity, float Roll) Maneuver(VehicleSpecs specs, int hz)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        VehicleFrame frame = default;
        for (int step = 1; step <= 6 * hz; step++)
        {
            float t = step / (float)hz;
            frame = sim.Step(1f / hz, new DriverInputs
            {
                RequestedGear = t < 2f ? 1 : 2, Throttle = t < 3.5f ? 1f : 0f, Brake = t >= 4.5f ? .5f : 0f,
                SteeringWheelAngleRad = t is > 2.5f and < 5.5f ? .35f : 0f
            });
        }
        Vector3 up = Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(frame.State.Orientation));
        return (frame.State.PositionMeters, frame.State.LinearVelocityMps, MathF.Atan2(up.Y, up.Z));
    }

    // ---- rigid axle (plan 109, prompt 11) ------------------------------------------------------------------------

    /// <summary>The Porsche on guided wheels whose rear axle is a rigid axle of mass <paramref name="massKg"/> and roll inertia
    /// <paramref name="inertiaKgM2"/> (null = independent rear wheels); <paramref name="modern"/> puts the car in the new mode.</summary>
    private static VehicleSpecs RigidVariant(VehicleSpecs porsche, bool modern, float? massKg, float inertiaKgM2 = 0f, bool undamped = false)
    {
        VehicleSpecs v = Variant(porsche, true, .08f, .10f);
        if (undamped) v = Undamped(v);
        if (massKg is { } mass)
            v.RearSuspension = v.RearSuspension!.Value with
            {
                Kinematics = v.RearSuspension.Value.Kinematics! with
                {
                    Linked = new LinkedAxleSpecs
                    {
                        Kind = LinkedAxleKind.Rigid, TrackMeters = v.RearTrackMeters, AxleMassKg = mass, AxleRollInertiaKgM2 = inertiaKgM2,
                        Guidance = LateralGuidance.Watt, BodyEndHeightMeters = .30f
                    }
                }
            };
        if (modern)
        {
            PhysicsModelAxleSpecs axle = new()
            {
                BrushStiffnessLongitudinalNPerM2 = 7e6f, BrushStiffnessLateralNPerM2 = 6.9e6f, CarcassLongitudinalStiffnessNPerM = 250000f,
                CarcassLateralStiffnessNPerM = 250000f, CarcassTorsionalStiffnessNmPerRad = 600f, BrakeInboard = false
            };
            v.PhysicsModel = new PhysicsModelSpecs
            {
                Revision = PhysicsModelRevision.Current, Front = axle, Rear = axle,
                SuspensionProducer = massKg is null ? PhysicsModelSuspensionProducer.Tables : PhysicsModelSuspensionProducer.Linkage
            };
        }
        return v;
    }

    /// <summary>Drop on a rolled car: peak change of the rear travel difference over the first 80 ms and the state after one second.</summary>
    private static (float Difference, Vector3 Position, float RollRad, float RearLeft, float RearRight) RigidDrop(VehicleSpecs specs, float rollRad = .03f)
    {
        float rest = CalibrationEnvelope.Create(Variant(specs, false)).ReadSnapshot().PositionMeters.Z;
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.ResetVehicle(new Vector3(0f, 0f, rest + .02f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, rollRad));
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        float peak = 0f, first = 0f;
        VehicleRenderSnapshot snapshot = default;
        for (int i = 0; i < Hz; i++)
        {
            sim.Step(Dt);
            snapshot = sim.ReadSnapshot();
            float difference = snapshot.SuspensionCompressionRearLeftMeters - snapshot.SuspensionCompressionRearRightMeters;
            if (i == 0) first = difference;
            else if (i < Hz / 12) peak = MathF.Max(peak, MathF.Abs(difference - first));
        }
        Vector3 forward = Vector3.Transform(Vector3.UnitY, snapshot.Orientation);
        return (peak, snapshot.PositionMeters, MathF.Asin(Math.Clamp(forward.Z, -1f, 1f)), snapshot.SuspensionCompressionRearLeftMeters, snapshot.SuspensionCompressionRearRightMeters);
    }

    /// <summary>Mass and roll inertia of a rigid axle inside the step: the 2×2 solve is the analytic response, it reduces to two
    /// independent wheels for the axle of two point masses, the inertia and the mass change the response, the energy stays bounded
    /// without dissipation (both modes) and the step allocates nothing.</summary>
    public static void RigidAxle(VehicleSpecs porsche)
    {
        // 1. Analytic 2x2 solve without stiffness nor damping: heave m/2 per wheel, roll I/t² per wheel.
        const double mass = 90, inertia = 40, track = 1.5, dt = 1e-3, force = 100;
        double a = mass / 4 + inertia / (track * track), b = mass / 4 - inertia / (track * track);
        (double heaveLeft, double heaveRight) = RacingGame.Physics.Components.Chassis.VerticalDynamics.ImplicitCoupledPairSpeedChange(a, b, force, force, 0, 0, 0, 0, 0, 0, dt);
        (double rollLeft, double rollRight) = RacingGame.Physics.Components.Chassis.VerticalDynamics.ImplicitCoupledPairSpeedChange(a, b, force, -force, 0, 0, 0, 0, 0, 0, dt);
        Require(Math.Abs(heaveLeft - dt * force / (mass / 2)) < 1e-12 && Math.Abs(heaveRight - heaveLeft) < 1e-12,
            $"pompage pur : Δq̇ {heaveLeft:G6} au lieu de {dt * force / (mass / 2):G6}");
        double expectedRoll = dt * force * track * track / (2 * inertia);
        Require(Math.Abs(rollLeft - expectedRoll) < 1e-12 && Math.Abs(rollRight + expectedRoll) < 1e-12,
            $"roulis pur : Δq̇ {rollLeft:G6} et {rollRight:G6} au lieu de ±{expectedRoll:G6}");

        float mu = porsche.RearUnsprungWheel!.Value.MassKg, t = porsche.RearTrackMeters;
        foreach (bool modern in new[] { false, true })
        {
            string mode = modern ? "mode nouveau" : "mode historique";
            // 2. Two point masses at ±t/2 give diag(m_u): the same car with independent rear wheels, to the rounding of the solve.
            var free = RigidDrop(RigidVariant(porsche, modern, null));
            var pointMasses = RigidDrop(RigidVariant(porsche, modern, 2f * mu, mu * t * t / 2f));
            var heavy = RigidDrop(RigidVariant(porsche, modern, 2f * mu, 30f * mu * t * t / 2f));
            var heavier = RigidDrop(RigidVariant(porsche, modern, 40f * mu, mu * t * t / 2f));
            Console.WriteLine($"  pont rigide, {mode} : écart arrière maximal {F(free.Difference * 1e3)} mm (roues libres), {F(pointMasses.Difference * 1e3)} mm (deux masses ponctuelles), " +
                $"{F(heavy.Difference * 1e3)} mm (inertie ×30), {F(heavier.Difference * 1e3)} mm (masse ×20) ; écart d'état {F(Vector3.Distance(free.Position, pointMasses.Position) * 1e3, "F4")} mm");
            Require(Vector3.Distance(free.Position, pointMasses.Position) < 5e-4f && MathF.Abs(free.RollRad - pointMasses.RollRad) < 1e-4f &&
                    MathF.Abs(free.RearLeft - pointMasses.RearLeft) < 5e-4f && MathF.Abs(free.RearRight - pointMasses.RearRight) < 5e-4f,
                $"{mode} : l'essieu de deux masses ponctuelles doit égaler deux roues libres (position {Vector3.Distance(free.Position, pointMasses.Position):G3} m)");
            // 3. The roll inertia and the mass of the axle enter the step: the wheels no longer follow the chassis as independent masses
            // (a heavy axle lags behind the spring, so the travel difference changes by more than 10 %).
            Require(MathF.Abs(heavy.Difference - free.Difference) > .1f * free.Difference,
                $"{mode} : l'inertie de roulis du pont doit modifier l'écart des roues ({heavy.Difference * 1e3:F3} mm contre {free.Difference * 1e3:F3} mm)");
            Require(MathF.Abs(heavier.Difference - free.Difference) > .005f * free.Difference || Vector3.Distance(heavier.Position, free.Position) > 1e-4f,
                $"{mode} : la masse d'essieu doit entrer dans le pas");
        }

        List<string> energyFailures = [];
        // 4. Energy of a free oscillation without dissipation stays bounded with a mass matrix that is not diagonal, in both modes
        // (rigid axle against two independent rear wheels and two point masses, which carry the same diagonal; the heavy axle is
        // four times the wheels in mass and inertia).
        // The balance of the new mode leaves out the states of the tyre (carcass, relaxation): the energy is checked in the historical mode.
        foreach ((bool modern, int EnergyHz) in new[] { (false, 400), (false, 2000) })
        {
            double reference = 0;
            foreach ((string name, float? axleMass, float axleInertia) in new[]
                         { ("roues libres", (float?)null, 0f), ("masses ponctuelles", 2f * mu, mu * t * t / 2f), ("pont réaliste", 3f * mu, 1.5f * mu * t * t / 2f), ("pont lourd", 5f * mu, 3f * mu * t * t / 2f) })
            {
                VehicleSpecs specs = RigidVariant(porsche, modern, axleMass, axleInertia, undamped: true);
                float rest = CalibrationEnvelope.Create(Variant(porsche, false)).ReadSnapshot().PositionMeters.Z;
                VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
                sim.ResetVehicle(new Vector3(0f, 0f, rest + .003f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, .002f));
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
                sim.Step(1f / EnergyHz);
                double e0 = sim.MechanicalEnergyJoules(), drift = 0;
                for (int i = 0; i < 3 * EnergyHz; i++)
                {
                    sim.Step(1f / EnergyHz);
                    drift = Math.Max(drift, Math.Abs(sim.MechanicalEnergyJoules() - e0));
                }
                if (axleMass is null) reference = drift;
                double spring = 2 * porsche.GetSuspension(true).SpringRateNPerMeter + 2 * porsche.GetSuspension(false).SpringRateNPerMeter;
                double tyre = 2 * porsche.FrontUnsprungWheel!.Value.TireRateNPerMeter + 2 * porsche.RearUnsprungWheel!.Value.TireRateNPerMeter;
                double scale = .5 * spring * tyre / (spring + tyre) * .003 * .003;
                Console.WriteLine($"  pont rigide, {(modern ? "mode nouveau" : "mode historique")} à {EnergyHz} Hz, {name} : dérive de l'énergie {F(drift, "F3")} J (énergie de l'oscillation {F(scale, "F3")} J, roues libres {F(reference, "F3")} J)");
                if (!(drift < .10 * scale && drift < 1.25 * reference + .01))
                    energyFailures.Add($"{(modern ? "nouveau" : "historique")} {EnergyHz} Hz, {name} : dérive de {drift:F3} J, plus de 10 % de {scale:F3} J ou de 125 % des roues libres ({reference:F3} J)");
            }
        }
        Require(energyFailures.Count == 0, $"pont rigide, énergie : {string.Join(" ; ", energyFailures)}");

        // 5. No allocation per step.
        (long bytes, _) = Cost(RigidVariant(porsche, true, 2f * mu, 4f * mu * t * t / 2f));
        Require(bytes == 0, $"le pont rigide a alloué {bytes} octets en 4 000 pas");
    }

    public static (long Bytes, double Microseconds) Cost(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        DriverInputs inputs = new() { RequestedGear = 2, Throttle = .8f, SteeringWheelAngleRad = .3f };
        for (int i = 0; i < 2000; i++) sim.Step(1f / 2000f, in inputs);
        long before = GC.GetAllocatedBytesForCurrentThread();
        InfoTimingBench timer = InfoTimingBench.Start();
        for (int i = 0; i < 4000; i++) sim.Step(1f / 2000f, in inputs);
        double microseconds = timer.Microseconds / 4000;
        return (GC.GetAllocatedBytesForCurrentThread() - before, microseconds);
    }

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
