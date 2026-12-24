using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using static RacingGame.Harness.CalibrationBenchSetup;

namespace RacingGame.Harness.PhysicsView;

/// <summary>Joue une manœuvre avec le solveur du jeu (1 000 Hz) et enregistre ce que publie chaque organe, à <see cref="PhysicsViewClip.Hz"/>.</summary>
public static class PhysicsViewRecorder
{
    private const int StepsPerFrame = Hz / PhysicsViewClip.Hz;
    private const float ToDegrees = 180f / MathF.PI;

    public static PhysicsViewClip Record(string vehicle, VehicleSpecs specs, PhysicsViewManeuver maneuver)
    {
        PhysicsViewTrack track = new();
        VehicleSimulator car = new(new SimulationSetup(specs, track));
        car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity));
        for (int i = 0; i < Hz; i++) car.Step(Dt);

        PhysicsViewDriver driver = new(specs);
        if (maneuver.StartSpeedMps > 0f)
        {
            HandlingBench.PrepareStraight(car, specs, maneuver.StartSpeedMps, driver.Hold);
            driver.Observe(car);
            if (MathF.Abs(driver.Speed - maneuver.StartSpeedMps) > 2f)
                throw new InvalidOperationException($"{vehicle}, {maneuver.Id} : {driver.Speed * 3.6f:F0} km/h au départ au lieu de {maneuver.StartSpeedMps * 3.6f:F0}.");
        }
        driver.Observe(car);
        driver.Gear = Math.Max(1, driver.State.Gear);

        PhysicsViewClip clip = new(vehicle, maneuver);
        if (maneuver.Kerb) clip.KerbStart = track.KerbStart = driver.State.PositionMeters.X + .6f * driver.Speed;
        PhysicsViewForces forces = new(in specs);
        Vector3 previousVelocity = driver.State.LinearVelocityMps;
        int steps = (int)MathF.Round(maneuver.Seconds * Hz);
        for (int step = 0; step <= steps; step++)
        {
            DriverInputs inputs = maneuver.Drive(driver, step * Dt);
            if (specs.SteeringRatio > 0f)
            {
                float stop = specs.EffectiveMaximumRoadWheelAngleRadians * specs.SteeringRatio;
                inputs.SteeringWheelAngleRad = Math.Clamp(inputs.SteeringWheelAngleRad, -stop, stop);
            }
            car.SetDriverInputs(inputs);
            car.Step(Dt);
            driver.Observe(car);
            if (step % StepsPerFrame != 0) continue;
            float seconds = clip.Frames == 0 ? Dt : StepsPerFrame * Dt;
            Vector3 acceleration = (driver.State.LinearVelocityMps - previousVelocity) / seconds;
            previousVelocity = driver.State.LinearVelocityMps;
            Capture(clip, car, driver, in inputs, acceleration, forces);
            clip.Frames++;
        }
        return clip;
    }

    internal static void Capture(PhysicsViewClip clip, VehicleSimulator car, PhysicsViewDriver driver, in DriverInputs inputs, Vector3 acceleration, PhysicsViewForces forces)
    {
        VehicleRenderSnapshot s = driver.State;
        PhysicsTelemetry t = driver.Telemetry;
        Quaternion toBody = Quaternion.Conjugate(s.Orientation);
        Vector3 velocity = Vector3.Transform(s.LinearVelocityMps, toBody), g = Vector3.Transform(acceleration, toBody) / Gravity;
        clip.Add("position", 4, s.PositionMeters.X, s.PositionMeters.Y, s.PositionMeters.Z);
        clip.Add("orientation", 6, s.Orientation.X, s.Orientation.Y, s.Orientation.Z, s.Orientation.W);
        clip.Add("centerOfMass", 4, s.CenterOfMassFromAxleMidpointMeters.X, s.CenterOfMassFromAxleMidpointMeters.Y, s.CenterOfMassFromAxleMidpointMeters.Z);
        clip.Add("speed", 3, driver.Speed);
        clip.Add("velocity", 3, velocity.X, velocity.Y, velocity.Z);
        clip.Add("yawRate", 4, s.AngularVelocityRadPerSec.Z);
        clip.Add("acceleration", 3, g.X, g.Y, g.Z);
        clip.Add("mass", 1, t.VehicleMassKg);
        clip.Add("controls", 3, inputs.SteeringWheelAngleRad, inputs.Throttle, inputs.Brake);
        CapturePowertrain(clip, in s, in t);
        CaptureAero(clip, in t);
        ForceFeedbackOutput feedback = t.ForceFeedback ?? default;
        clip.Add("steering", 3, feedback.SteeringWheelTorqueNm, feedback.LateralNm, feedback.VerticalNm, feedback.LongitudinalNm);
        clip.Add("rack", 5, s.SuspensionHub.RackMeters);
        CaptureTires(clip, in s, in t);
        CaptureSuspension(clip, car, in s, in t, forces);
    }

    private static void CapturePowertrain(PhysicsViewClip clip, in VehicleRenderSnapshot s, in PhysicsTelemetry t)
    {
        clip.Add("rpm", 0, t.EngineRpm);
        clip.Add("gear", 0, s.Gear);
        clip.Add("shiftPhase", 0, (float)t.GearChange.Phase);
        clip.Add("engineTorque", 1, t.Engine.AppliedCombustionTorqueNm, t.Engine.NetTorqueNm);
        clip.Add("boost", 3, t.Engine.BoostAbsoluteBar);
        clip.Add("clutch", 1, (float)t.Drivetrain.ClutchState, t.Drivetrain.ClutchTorqueNm, t.Drivetrain.ClutchSlipRpm, t.Drivetrain.TransmissionInputRpm);
        clip.Add("tractionControl", 3, t.TractionTorqueFraction);
        clip.Add("abs", 3, t.AbsBrakePressure.X, t.AbsBrakePressure.Y, t.AbsBrakePressure.Z, t.AbsBrakePressure.W);
        clip.Add("fuel", 2, t.FuelLevelKg);
        clip.Add("engineTemperature", 1, t.WaterTempC, t.OilTempC);
    }

    private static void CaptureAero(PhysicsViewClip clip, in PhysicsTelemetry t)
    {
        const float none = float.NaN;
        if (t.Aero is not { } aero)
        {
            clip.Add("aero", 1, none, none, none, none);
            clip.Add("rideHeight", 4, none, none);
            return;
        }
        clip.Add("aero", 1, aero.DragNewtons, aero.FrontDownforceNewtons, aero.RearDownforceNewtons, aero.SideForceNewtons);
        clip.Add("rideHeight", 4, aero.FrontRideHeightMeters, aero.RearRideHeightMeters);
    }

    private static void CaptureTires(PhysicsViewClip clip, in VehicleRenderSnapshot s, in PhysicsTelemetry t)
    {
        WheelTelemetry a = t.FrontLeft, b = t.FrontRight, c = t.RearLeft, d = t.RearRight;
        clip.Add("load", 0, a.NormalLoadNewtons, b.NormalLoadNewtons, c.NormalLoadNewtons, d.NormalLoadNewtons);
        clip.Add("forceLong", 0, a.LongitudinalForceNewtons, b.LongitudinalForceNewtons, c.LongitudinalForceNewtons, d.LongitudinalForceNewtons);
        clip.Add("forceLat", 0, a.LateralForceNewtons, b.LateralForceNewtons, c.LateralForceNewtons, d.LateralForceNewtons);
        clip.Add("slipRatio", 4, a.LongitudinalSlipRatio, b.LongitudinalSlipRatio, c.LongitudinalSlipRatio, d.LongitudinalSlipRatio);
        clip.Add("slipAngle", 2, a.SlipAngleRadians * ToDegrees, b.SlipAngleRadians * ToDegrees, c.SlipAngleRadians * ToDegrees, d.SlipAngleRadians * ToDegrees);
        clip.Add("saturation", 3, a.TireSaturation, b.TireSaturation, c.TireSaturation, d.TireSaturation);
        clip.Add("grip", 3, a.GripUtilization, b.GripUtilization, c.GripUtilization, d.GripUtilization);
        clip.Add("slideSpeed", 3, a.SlideSpeedMps, b.SlideSpeedMps, c.SlideSpeedMps, d.SlideSpeedMps);
        clip.Add("aligningMoment", 1, a.AligningMomentNm, b.AligningMomentNm, c.AligningMomentNm, d.AligningMomentNm);
        clip.Add("deflection", 5, s.TireDeflectionMeters.X, s.TireDeflectionMeters.Y, s.TireDeflectionMeters.Z, s.TireDeflectionMeters.W);
        TireDeformationSet shape = s.TireDeformations;
        clip.Add("deflectionLat", 5, shape[0].LateralDeflectionMeters, shape[1].LateralDeflectionMeters, shape[2].LateralDeflectionMeters, shape[3].LateralDeflectionMeters);
        clip.Add("deflectionLong", 5, shape[0].LongitudinalDeflectionMeters, shape[1].LongitudinalDeflectionMeters, shape[2].LongitudinalDeflectionMeters, shape[3].LongitudinalDeflectionMeters);
        clip.Add("tireTemperature", 1, s.TireTempFrontLeftC, s.TireTempFrontRightC, s.TireTempRearLeftC, s.TireTempRearRightC);
        clip.Add("carcassTemperature", 1, s.TireBulkTemperatureC.X, s.TireBulkTemperatureC.Y, s.TireBulkTemperatureC.Z, s.TireBulkTemperatureC.W);
        clip.Add("gasTemperature", 1, s.TireGasTemperatureC.X, s.TireGasTemperatureC.Y, s.TireGasTemperatureC.Z, s.TireGasTemperatureC.W);
        clip.Add("pressure", 3, s.TirePressureBar.X, s.TirePressureBar.Y, s.TirePressureBar.Z, s.TirePressureBar.W);
        clip.Add("wear", 5, s.TireWear01.X, s.TireWear01.Y, s.TireWear01.Z, s.TireWear01.W);
        // Trois bandes par pneu, de la gauche à la droite de la voiture : moyenne des secteurs de chaque bande.
        Span<float> bands = stackalloc float[12];
        const int sectors = 8;
        for (int band = 0; band < bands.Length; band++)
        {
            for (int sector = 0; sector < sectors; sector++) bands[band] += s.TireCells[band * sectors + sector].X;
            bands[band] /= sectors;
        }
        clip.Add("bandTemperature", 1, bands);
        clip.Add("wheelSpeed", 3, s.WheelAngularSpeedFrontLeftRadPerSec, s.WheelAngularSpeedFrontRightRadPerSec, s.WheelAngularSpeedRearLeftRadPerSec, s.WheelAngularSpeedRearRightRadPerSec);
        clip.Add("driveTorque", 1, a.DriveTorqueNm, b.DriveTorqueNm, c.DriveTorqueNm, d.DriveTorqueNm);
        clip.Add("discTemperature", 1, s.BrakeDiscTempFrontLeftC, s.BrakeDiscTempFrontRightC, s.BrakeDiscTempRearLeftC, s.BrakeDiscTempRearRightC);
    }

    private static void CaptureSuspension(PhysicsViewClip clip, VehicleSimulator car, in VehicleRenderSnapshot s, in PhysicsTelemetry t, PhysicsViewForces forces)
    {
        ReadOnlySpan<WheelTelemetry> wheels = [t.FrontLeft, t.FrontRight, t.RearLeft, t.RearRight];
        Span<float> total = stackalloc float[4], spring = stackalloc float[4], damper = stackalloc float[4], bar = stackalloc float[4], heave = stackalloc float[4],
            travel = stackalloc float[4], travel01 = stackalloc float[4], speed = stackalloc float[4], camber = stackalloc float[4], steer = stackalloc float[4], brake = stackalloc float[4];
        // Par roue : centre, axe, contact, rotules haute et basse, biellette (caisse, roue), combiné (caisse, roue), puis bras (quatre ancrages).
        const int points = 13;
        Span<float> linkage = stackalloc float[4 * points * 3];
        int cursor = 0;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            SuspensionHubWheel hub = s.SuspensionHub.Wheels[wheel];
            SuspensionShare share = forces.Split(wheel, in wheels[wheel], in wheels[wheel ^ 1], s.SuspensionHub.RackMeters);
            total[wheel] = wheels[wheel].SuspensionForceNewtons;
            spring[wheel] = share.Spring;
            damper[wheel] = share.Damper + share.Other;
            bar[wheel] = share.AntiRoll;
            heave[wheel] = share.Heave;
            travel[wheel] = hub.CompressionMeters;
            travel01[wheel] = hub.Compression01;
            speed[wheel] = wheels[wheel].SuspensionSpeedMps;
            camber[wheel] = wheels[wheel].CamberAngleRadians * ToDegrees;
            steer[wheel] = hub.SteeringRad * ToDegrees;
            brake[wheel] = PhysicsViewForces.BrakeTorque(car, wheel);
            ReadOnlySpan<Vector3> pose = [hub.WheelCenter, hub.WheelAxis, hub.Contact, hub.UpperOuter, hub.LowerOuter, hub.TieRodInner, hub.TieRodOuter,
                hub.SpringInner, hub.SpringOuter, hub.UpperInner0, hub.UpperInner1, hub.LowerInner0, hub.LowerInner1];
            foreach (Vector3 point in pose)
            {
                linkage[cursor++] = point.X;
                linkage[cursor++] = point.Y;
                linkage[cursor++] = point.Z;
            }
        }
        clip.Add("suspensionForce", 0, total);
        clip.Add("springForce", 0, spring);
        clip.Add("damperForce", 0, damper);
        clip.Add("antiRollForce", 0, bar);
        clip.Add("heaveForce", 0, heave);
        clip.Add("travel", 5, travel);
        clip.Add("travel01", 3, travel01);
        clip.Add("travelSpeed", 4, speed);
        clip.Add("camber", 2, camber);
        clip.Add("wheelAngle", 2, steer);
        clip.Add("brakeTorque", 0, brake);
        clip.Add("linkage", 4, linkage);
    }
}
