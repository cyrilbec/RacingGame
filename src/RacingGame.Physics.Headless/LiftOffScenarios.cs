using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Lever de pied en virage stabilisé (rayon 90 m) : la voiture tourne un peu plus serré, sans tête-à-queue, y compris avec un train arrière
/// à 100 °C (état atteint après quelques tours). Avant le recalage thermique des pneus, l'arrière chauffait sous les gaz, perdait de
/// l'adhérence et l'AMG GT3 partait à 33° de dérapage à 95 % de la limite, la Cup à 28° à 90 % ; la Cup et l'IndyCar, trop justes à l'arrière, à 14–44°.
/// </summary>
internal static class LiftOffScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz, Radius = 90f;

    internal readonly record struct Result(float LimitSpeed, float Speed, float YawGain, float PeakSideslipDeg, float RearSlipRiseDeg, float FrontTempC, float RearTempC);

    /// <param name="fraction">Part de la vitesse limite du cercle tenue avant le lever de pied.</param>
    /// <param name="tires">Température de départ des pneus (couvertures) ; null = au milieu de la fenêtre.</param>
    public static Result Run(VehicleSpecs specs, float fraction, TireStartConditions? tires = null)
    {
        TireStartConditions start = tires ?? TireStartConditions.Optimal(in specs, 20f);
        (float _, float limit) = CalibrationEnvelope.Circle(specs, Radius, 10f, tires: start);
        float target = limit * fraction;

        VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: start);
        CalibrationEnvelope.StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(target * .9f);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + Radius);
        int gear = straight.Gear;
        float integral = 0f, heldSteer = 0f, cooldown = 0f;
        int total = 10 * Hz, averaged = Hz;
        for (int tick = 0; tick < total; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - Radius;
            float speed = state.LinearVelocityMps.Length();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan(error / (6f + Radius * .08f));
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / Radius) + headingError * .8f + .004f * integral;
            cooldown = MathF.Max(0f, cooldown - Dt);
            if (cooldown <= 0f && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .35f * (target - speed), 0f, 1f),
                Brake = Math.Clamp((speed - target - 1f) * .15f, 0f, .4f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            if (tick >= total - averaged) heldSteer += steer * specs.SteeringRatio / averaged;
        }

        float steadySpeed = state.LinearVelocityMps.Length();
        float steadyYaw = state.AngularVelocityRadPerSec.Z;
        float steadyRear = RearSlipDeg(sim.ReadTelemetry());
        float peakYaw = steadyYaw, peakBeta = 0f, peakRear = steadyRear;
        for (int tick = 0; tick < 3 * Hz; tick++)
        {
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = heldSteer, Throttle = 0f, Brake = 0f });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float beta = MathF.Abs(MathF.IEEERemainder(MathF.Atan2(state.LinearVelocityMps.Y, state.LinearVelocityMps.X) -
                MathF.Atan2(heading.Y, heading.X), MathF.Tau)) * 180f / MathF.PI;
            peakBeta = MathF.Max(peakBeta, beta);
            if (MathF.Abs(state.AngularVelocityRadPerSec.Z) > MathF.Abs(peakYaw)) peakYaw = state.AngularVelocityRadPerSec.Z;
            peakRear = MathF.Max(peakRear, RearSlipDeg(sim.ReadTelemetry()));
        }
        VehicleRenderSnapshot end = sim.ReadSnapshot();
        return new(limit, steadySpeed, peakYaw / steadyYaw, peakBeta, peakRear - steadyRear, end.TireTempFrontLeftC, end.TireTempRearLeftC);
    }

    private static float RearSlipDeg(PhysicsTelemetry t) =>
        MathF.Abs(t.RearLeft.SlipAngleRadians + t.RearRight.SlipAngleRadians) * .5f * 180f / MathF.PI;

    /// <summary>Rapport de la voiture ; avec <paramref name="enforce"/>, le lever de pied à 90 et 93 % de la limite, train arrière à 100 °C, doit rester sous 8° de dérapage (à 95 % avec un arrière chaud, le cercle lui-même dépasse la limite du pneu).</summary>
    public static void Report(string id, VehicleSpecs specs, bool enforce)
    {
        foreach (float fraction in new[] { .8f, .9f, .93f, .95f })
            foreach ((string label, TireStartConditions? start) in new (string, TireStartConditions?)[] { ("fenêtre", null), ("AV 70 / AR 100", new TireStartConditions(20f, 70f, 100f)) })
            {
                Result r = Run(specs, fraction, start);
                Console.WriteLine($"  {id} [{label}] {fraction:P0} de la limite ({r.Speed * 3.6f:F0} km/h) : gain de lacet ×{r.YawGain:F2}, dérapage max {r.PeakSideslipDeg:F1}°, " +
                    $"dérive AR +{r.RearSlipRiseDeg:F1}°, pneus AV/AR {r.FrontTempC:F0}/{r.RearTempC:F0} °C");
                if (!enforce || fraction is not (.9f or .93f) || start is null) continue;
                if (r.Speed < .9f * fraction * r.LimitSpeed)
                    throw new InvalidOperationException($"{id} : le cercle n'est pas tenu à {fraction:P0} de la limite ({r.Speed * 3.6f:F0} km/h pour {fraction * r.LimitSpeed * 3.6f:F0})");
                if (r.PeakSideslipDeg >= 8f)
                    throw new InvalidOperationException($"{id} : lever de pied à {fraction:P0} avec l'arrière à 100 °C, dérapage de {r.PeakSideslipDeg:F1}° (< 8° attendu)");
            }
    }
}
