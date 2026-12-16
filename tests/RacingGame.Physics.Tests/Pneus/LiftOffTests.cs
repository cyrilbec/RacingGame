using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>
/// Lever de pied en virage stabilisé (rayon 90 m) : la voiture tourne un peu plus serré, sans tête-à-queue, y compris avec un train arrière
/// à 100 °C (état atteint après quelques tours). Avant le recalage thermique des pneus, l'arrière chauffait sous les gaz, perdait de
/// l'adhérence et la Cup partait à 28° de dérapage à 90 % de la limite, l'AMG GT3 à 33° et l'IndyCar à 44° à 95 %.
/// </summary>
public sealed class LiftOffTests
{
    public static IEnumerable<object[]> Cas() =>
        new[] { TestVehicles.ReferenceId, "porsche_992_gt3_cup", TestVehicles.SecondId, "indycar_2026_road" }.Select(id => new object[] { id });

    [Theory(DisplayName = "lever de pied : virage stabilisé, {0}")]
    [MemberData(nameof(Cas))]
    public void LiftOff_StaysControllable(string id) => Report(id, TestVehicles.Specs(id));

    private const int Hz = 400;
    private const float Dt = 1f / Hz, Radius = 90f;

    private readonly record struct Result(float LimitSpeed, float Speed, float YawGain, float PeakSideslipDeg, float RearSlipRiseDeg, float FrontTempC, float RearTempC);

    /// <param name="fraction">Part de la vitesse limite du cercle tenue avant le lever de pied.</param>
    /// <param name="tires">Température de départ des pneus (couvertures) ; null = au milieu de la fenêtre.</param>
    private static Result Run(VehicleSpecs specs, float fraction, TireStartConditions? tires = null)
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

    /// <summary>Rapport de la voiture ; le lever de pied à 90 et 93 % de la limite, train arrière à 100 °C, doit rester sous 8° de dérapage (à 95 % avec un arrière chaud, le cercle lui-même dépasse la limite du pneu).</summary>
    private static void Report(string id, VehicleSpecs specs)
    {
        foreach (float fraction in new[] { .8f, .9f, .93f, .95f })
            foreach ((string label, TireStartConditions? start) in new (string, TireStartConditions?)[] { ("fenêtre", null), ("AV 70 / AR 100", new TireStartConditions(20f, 70f, 100f)) })
            {
                Result r = Run(specs, fraction, start);
                Console.WriteLine($"  {id} [{label}] {fraction:P0} de la limite ({r.Speed * 3.6f:F0} km/h) : gain de lacet ×{r.YawGain:F2}, dérapage max {r.PeakSideslipDeg:F1}°, " +
                    $"dérive AR +{r.RearSlipRiseDeg:F1}°, pneus AV/AR {r.FrontTempC:F0}/{r.RearTempC:F0} °C");
                if (fraction is not (.9f or .93f) || start is null) continue;
                if (r.Speed < .9f * fraction * r.LimitSpeed)
                    Assert.Fail($"{id} : le cercle n'est pas tenu à {fraction:P0} de la limite ({r.Speed * 3.6f:F0} km/h pour {fraction * r.LimitSpeed * 3.6f:F0})");
                if (r.PeakSideslipDeg >= 8f)
                    Assert.Fail($"{id} : lever de pied à {fraction:P0} avec l'arrière à 100 °C, dérapage de {r.PeakSideslipDeg:F1}° (< 8° attendu)");
            }
    }
}
