using System.Globalization;
using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Différentiel arrière de l'IndyCar : en virage établi, l'écart de poussée entre roue AR intérieure et extérieure, rapporté à la
/// poussée totale, reste dans la bande du journal rFactor 2 (IR18, Long Beach, 2026-12-15) : environ 0,11 à 0,14 sous gaz,
/// environ 0,55 au lever de pied. Avant le recalage, le blocage sous gaz (0,40 et 75 N·m de précharge) donnait 0,5 à 0,6.
/// </summary>
internal static class IndyCarDifferentialScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float Radius = 60f, Speed = 30f;
    private const float PowerMin = .04f, PowerMax = .22f, CoastMin = .35f, CoastMax = .8f;

    public static void Verify(VehicleConfiguration configuration)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: TireStartConditions.Optimal(in specs, 20f));
        var straight = new CalibrationEnvelope.StraightDriver(sim, specs);
        straight.ReachSpeed(Speed);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + Radius);
        int gear = straight.Gear;
        float integral = 0;
        double powerSum = 0, powerDelta = 0, coastSum = 0, coastDelta = 0, ay = 0;
        int powerCount = 0, coastCount = 0;
        const int powerEnd = 8 * Hz, coastStart = powerEnd + Hz / 10, coastEnd = powerEnd + Hz / 2;
        for (int tick = 0; tick < coastEnd; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - Radius;
            Require(MathF.Abs(error) < 4f, $"la voiture quitte le cercle ({error:F1} m) : la manœuvre ne prouve rien");
            float speed = state.LinearVelocityMps.Length();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float desired = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan(error / 10.8f);
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / Radius) + headingError * .8f + .004f * integral;
            bool coast = tick >= powerEnd;
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = coast ? 0f : Math.Clamp(.3f + .35f * (Speed - speed), 0f, 1f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            PhysicsTelemetry t = sim.ReadTelemetry();
            bool leftOuter = t.RearLeft.NormalLoadNewtons > t.RearRight.NormalLoadNewtons;
            float inner = leftOuter ? t.RearRight.LongitudinalForceNewtons : t.RearLeft.LongitudinalForceNewtons;
            float outer = leftOuter ? t.RearLeft.LongitudinalForceNewtons : t.RearRight.LongitudinalForceNewtons;
            if (tick >= powerEnd - 2 * Hz && tick < powerEnd)
            {
                (powerSum, powerDelta, powerCount) = (powerSum + inner + outer, powerDelta + inner - outer, powerCount + 1);
                ay += speed * speed / radial.Length() / 9.80665f;
            }
            else if (tick >= coastStart)
                (coastSum, coastDelta, coastCount) = (coastSum + inner + outer, coastDelta + inner - outer, coastCount + 1);
        }
        double power = powerDelta / powerSum, coastRatio = coastDelta / -coastSum;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  sous gaz à {ay / powerCount:F2} g : poussée AR {powerSum / powerCount:F0} N, int − ext {powerDelta / powerCount:+0;-0} N, rapport {power:F2} (rF2 0,11 à 0,14) ; " +
            $"lever de pied : frein moteur {-coastSum / coastCount:F0} N, int − ext {coastDelta / coastCount:+0;-0} N, rapport {coastRatio:F2} (rF2 environ 0,55)"));
        Require(powerSum / powerCount > 500, "poussée AR sous gaz trop faible : la manœuvre ne prouve rien");
        Require(-coastSum / coastCount > 300, "frein moteur trop faible au lever de pied : la manœuvre ne prouve rien");
        Require(power >= PowerMin && power <= PowerMax, string.Create(CultureInfo.InvariantCulture, $"blocage sous gaz {power:F2} hors de la bande rF2 [{PowerMin}, {PowerMax}]"));
        Require(coastRatio >= CoastMin && coastRatio <= CoastMax, string.Create(CultureInfo.InvariantCulture, $"blocage au lever de pied {coastRatio:F2} hors de la bande rF2 [{CoastMin}, {CoastMax}]"));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
