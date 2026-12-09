using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Tread heating on hard braking and sustained cornering, measured on flat dry tarmac.</summary>
internal static class TireThermalScenarios
{
    private const int Frequency = 400;
    private const float Dt = 1f / Frequency;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);

    /// <summary>
    /// A threshold stop from 216 to 80 km/h sends its kinetic energy to the brake discs; only the
    /// tyre's own slip work heats the tread. Returns the front and rear tread mean rise.
    /// </summary>
    public static (float Front, float Rear) BrakingHeat(VehicleSpecs specs)
    {
        VehicleSimulator car = Seed(specs, 60f);
        Vector4 before = Treads(car);
        Vector4 bulkBefore = car.ReadSnapshot().TireBulkTemperatureC;
        float maxFrontSlip = 0f;
        for (int tick = 0; tick < 10 * Frequency && car.ReadSnapshot().LinearVelocityMps.X > 22f; tick++)
        {
            car.Step(Dt, new DriverInputs { RequestedGear = 4, Brake = .8f });
            PhysicsTelemetry t = car.ReadTelemetry();
            maxFrontSlip = MathF.Max(maxFrontSlip, MathF.Abs(t.FrontLeft.LongitudinalSlipRatio));
        }
        Vector4 rise = Treads(car) - before;
        float front = (rise.X + rise.Y) * .5f, rear = (rise.Z + rise.W) * .5f;
        float disc = car.ReadSnapshot().BrakeDiscTempFrontLeftC;
        Console.WriteLine($"  freinage 216→80 km/h : bande AV +{front:F1} °C, AR +{rear:F1} °C, disque AV {disc:F0} °C, glissement AV max {maxFrontSlip:F3}");
        Require(disc > 60f, "l’énergie de freinage doit chauffer les disques");
        // The thin surface rises fast with slip work, but the disc power must not reach the carcass.
        VehicleRenderSnapshot after = car.ReadSnapshot();
        float bulkFront = (after.TireBulkTemperatureC.X + after.TireBulkTemperatureC.Y) * .5f - (bulkBefore.X + bulkBefore.Y) * .5f;
        float bulkRear = (after.TireBulkTemperatureC.Z + after.TireBulkTemperatureC.W) * .5f - (bulkBefore.Z + bulkBefore.W) * .5f;
        Require(front < 50f && rear < 50f && bulkFront < 5f && bulkRear < 5f,
            $"un freinage sans blocage ne doit pas surchauffer le pneu (surface AV +{front:F1} °C, AR +{rear:F1} °C ; masse AV +{bulkFront:F1} °C, AR +{bulkRear:F1} °C)");
        return (front, rear);
    }

    /// <summary>Holds a 120 m radius near the limit for 30 s; prints axle tread temperatures and slip angles.</summary>
    public static (float Front, float Rear) CorneringHeat(VehicleSpecs specs)
    {
        const float radius = 120f, speed = 42f;
        VehicleSimulator car = Seed(specs, speed);
        VehicleRenderSnapshot state = car.ReadSnapshot();
        Vector2 center = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float frontSlip = 0f, rearSlip = 0f;
        int samples = 0;
        for (int tick = 0; tick < 30 * Frequency; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - center.X, state.PositionMeters.Y - center.Y);
            Require(MathF.Abs(radial.Length() - radius) < 15f, "la voiture doit tenir le rayon");
            float v = state.LinearVelocityMps.Length();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan((radial.Length() - radius) / 15f);
            float error = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f;
            car.Step(Dt, new DriverInputs
            {
                RequestedGear = 4, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .3f * (speed - v), 0f, 1f),
            });
            state = car.ReadSnapshot();
            if (tick >= 25 * Frequency)
            {
                PhysicsTelemetry t = car.ReadTelemetry();
                frontSlip += (MathF.Abs(t.FrontLeft.SlipAngleRadians) + MathF.Abs(t.FrontRight.SlipAngleRadians)) * 28.65f;
                rearSlip += (MathF.Abs(t.RearLeft.SlipAngleRadians) + MathF.Abs(t.RearRight.SlipAngleRadians)) * 28.65f;
                samples++;
            }
        }
        Vector4 treads = Treads(car);
        float front = MathF.Max(treads.X, treads.Y), rear = MathF.Max(treads.Z, treads.W);
        Console.WriteLine($"  virage R{radius:F0} m à {speed * 3.6f:F0} km/h pendant 30 s : bande AV max {front:F0} °C, AR max {rear:F0} °C, " +
            $"dérive AV {frontSlip / samples:F1}° / AR {rearSlip / samples:F1}°");
        return (front, rear);
    }

    private static VehicleSimulator Seed(VehicleSpecs specs, float speed)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 0));
        for (int i = 0; i < Frequency / 2; i++) car.Step(Dt, new DriverInputs { Brake = 1f });
        Velocity(car) = new Vector3(speed, 0f, 0f);
        Array.Fill(Wheels(car), speed / specs.WheelRadiusMeters);
        return car;
    }

    private static Vector4 Treads(VehicleSimulator car)
    {
        VehicleRenderSnapshot s = car.ReadSnapshot();
        return new(s.TireTempFrontLeftC, s.TireTempFrontRightC, s.TireTempRearLeftC, s.TireTempRearRightC);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
