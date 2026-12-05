using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Steering by the rack. The test corner is the one of the suspension scenarios with a very long tie rod, so
/// the rack moves the tie-rod end along the lateral axis and the wheel turns about the kingpin of its ball joints: the same car
/// with the slope-based steering built from the caster, inclination, scrub, camber and toe of that corner must give the same
/// column torque. Then the Ackermann geometry that emerges from the tie-rod position, the rack stop, the exact closing of the
/// torque partition (lateral, vertical, longitudinal) and the absence of allocation.
/// </summary>
internal static class SteeringRackScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float Deg = 180f / MathF.PI;
    /// <summary>Distance of the tie-rod end behind the kingpin in the test corner (m): the steering arm.</summary>
    private const float SteeringArmMeters = .12f;
    private const float VerticalArmMeters = 50f, RealArmMeters = .45f;

    private static string F(double value, string format = "F3") => value.ToString(format, CultureInfo.InvariantCulture);

    private static void Require(bool condition, string message) => SuspensionIntegrationScenarios.Require(condition, message);

    // ---- cars ----------------------------------------------------------------------------------------------------

    private static VehicleSpecs Base(VehicleSpecs porsche)
    {
        VehicleSpecs v = porsche;
        v.Aerodynamics = null;
        v.TarmacDryProfile = v.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        return v;
    }

    /// <summary>Front axle guided by the tables with a rack; the pivot geometry and the Ackermann fraction of the steering block
    /// are left at their defaults (the tables replace them).</summary>
    private static VehicleSpecs Racked(VehicleSpecs porsche, float arm, float tieShift, float limit)
    {
        VehicleSpecs v = Base(porsche);
        v.FrontSuspension = SuspensionIntegrationScenarios.Guided(in porsche, true, 0f, 0f, arm, tieShift, SteeringArmMeters / porsche.SteeringRatio, limit);
        v.Steering = porsche.Steering!.Value with { Front = new SteeringWheelGeometry(), FrontLeft = null, FrontRight = null, AckermannFraction = 1f };
        return v;
    }

    /// <summary>The slope-based steering whose pivot geometry is read from the rest pose of the corner of <paramref name="racked"/>.</summary>
    private static VehicleSpecs Pivot(VehicleSpecs porsche, VehicleSpecs racked)
    {
        SuspensionKinematicsSpecs block = racked.FrontSuspension!.Value.Kinematics!;
        var tables = new SuspensionKinematics(block.ToGeometry(porsche.WheelRadiusMeters), new KinematicsGrid());
        tables.Sample(0f, 0f, out KinematicPose rest);
        VehicleSpecs v = Base(porsche);
        v.Steering = porsche.Steering!.Value with
        {
            Front = new SteeringWheelGeometry
            {
                CasterRadians = rest.CasterRadians, KingpinInclinationRadians = rest.KingpinInclinationRadians,
                ScrubRadiusMeters = rest.ScrubRadiusMeters, CamberRadians = rest.CamberRadians, ToeRadians = rest.ToeInRadians
            },
            FrontLeft = null, FrontRight = null, AckermannFraction = 0f
        };
        Console.WriteLine($"  pivot du coin : chasse {F(rest.CasterRadians * Deg, "F2")} deg, inclinaison {F(rest.KingpinInclinationRadians * Deg, "F2")} deg, déport {F(rest.ScrubRadiusMeters * 1000, "F1")} mm, carrossage {F(rest.CamberRadians * Deg, "F2")} deg, pincement {F(rest.ToeInRadians * Deg, "F3")} deg");
        return v;
    }

    // ---- measurement ---------------------------------------------------------------------------------------------

    /// <summary>Mean over the measure window: column torque, wheel angles, partition by source, the largest gap of the partition,
    /// and the gap of the torque to the sum of the wheel moments times their wheel-per-column ratio.</summary>
    private readonly record struct Reading(float Torque, float YawLeft, float YawRight, float Vertical, float Longitudinal, float Lateral,
        float Residual, float ColumnGap);

    private static Reading Hold(VehicleSpecs specs, float roadAngle, float kph, float seconds = 2.5f)
    {
        VehicleSimulator sim = CalibrationScenarios.Create(specs);
        int gear = 0;
        float speed = kph / 3.6f;
        if (kph > 0f)
        {
            var driver = new CalibrationScenarios.StraightDriver(sim, specs);
            SuspensionIntegrationScenarios.Require(driver.ReachSpeed(speed), "vitesse de départ non atteinte");
            gear = driver.Gear;
        }
        double[] sum = new double[6];
        float residual = 0f, columnGap = 0f, throttle = .25f;
        int count = 0;
        int total = (int)(seconds * Hz), from = total * 3 / 5;
        for (int tick = 0; tick < total; tick++)
        {
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            throttle = kph > 0f ? Math.Clamp(throttle + (speed - v) * .6f * Dt, 0f, 1f) : 0f;
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = roadAngle * specs.SteeringRatio, Throttle = throttle });
            sim.Step(Dt);
            if (tick < from) continue;
            PhysicsTelemetry t = sim.ReadTelemetry();
            ForceFeedbackOutput o = t.ForceFeedback.GetValueOrDefault();
            sum[0] += o.SteeringWheelTorqueNm;
            sum[1] += t.FrontLeft.SteeringAngleRadians;
            sum[2] += t.FrontRight.SteeringAngleRadians;
            sum[3] += o.VerticalNm;
            sum[4] += o.LongitudinalNm;
            sum[5] += o.LateralNm;
            residual = MathF.Max(residual, MathF.Abs(o.LateralNm + o.VerticalNm + o.LongitudinalNm - o.SteeringWheelTorqueNm));
            float byWheels = t.FrontLeft.SteeringPivotMomentNm * t.FrontLeft.WheelToColumnRatio + t.FrontRight.SteeringPivotMomentNm * t.FrontRight.WheelToColumnRatio;
            columnGap = MathF.Max(columnGap, MathF.Abs(byWheels - o.SteeringWheelTorqueNm));
            count++;
        }
        for (int i = 0; i < sum.Length; i++) sum[i] /= count;
        return new((float)sum[0], (float)sum[1], (float)sum[2], (float)sum[3], (float)sum[4], (float)sum[5], residual, columnGap);
    }

    // ---- scenarios -----------------------------------------------------------------------------------------------

    public static void Verify(VehicleSpecs porsche)
    {
        PivotEquivalence(porsche);
        Ackermann(porsche);
        Stop(porsche);
        Cost(porsche);
    }

    /// <summary>A geometry reduced to a fixed pivot gives the torque of the slope-based steering: parked and on a corner.</summary>
    private static void PivotEquivalence(VehicleSpecs porsche)
    {
        VehicleSpecs racked = Racked(porsche, VerticalArmMeters, 0f, .09f);
        VehicleSpecs pivot = Pivot(porsche, racked);
        Require(racked.IsValid && pivot.IsValid, "les deux voitures d'essai doivent être valides");
        // The tables replace the pivot geometry and the Ackermann fraction: keeping them would count twice.
        VehicleSpecs doubled = racked, noRack = racked;
        doubled.Steering = racked.Steering!.Value with { Front = new SteeringWheelGeometry { CasterRadians = .05f } };
        noRack.FrontSuspension = racked.FrontSuspension!.Value with { Kinematics = racked.FrontSuspension!.Value.Kinematics! with { RackTravelLimitMeters = 0f } };
        Require(!doubled.IsValid && !noRack.IsValid, "la géométrie de pivot de physics.steering, ou une crémaillère sans butée, doit être refusée avec kinematics à l'avant");
        const float road = .08f;
        foreach ((string name, float kph, float tolerance) in new[] { ("à l'arrêt", 0f, .04f), ("en virage à 70 km/h", 70f, .10f) })
        {
            Reading r = Hold(racked, road, kph), p = Hold(pivot, road, kph);
            float gap = MathF.Abs(r.Torque - p.Torque) / MathF.Max(MathF.Abs(p.Torque), 1e-3f);
            Console.WriteLine($"  {name}, volant {F(road * porsche.SteeringRatio * Deg, "F0")} deg : couple {F(r.Torque, "F2")} N·m crémaillère, {F(p.Torque, "F2")} pivot fixe (écart {F(gap * 100, "F1")} %) ; " +
                $"braquage {F(r.YawLeft * Deg)} / {F(r.YawRight * Deg)} contre {F(p.YawLeft * Deg)} / {F(p.YawRight * Deg)} deg ; part verticale {F(r.Vertical, "F2")} / {F(p.Vertical, "F2")}, longitudinale {F(r.Longitudinal, "F2")} / {F(p.Longitudinal, "F2")}, latérale {F(r.Lateral, "F2")} / {F(p.Lateral, "F2")}");
            Require(r.YawLeft > 0f && r.YawRight > 0f && MathF.Abs(r.YawLeft - road) < .1f * road && MathF.Abs(r.YawRight - road) < .1f * road,
                $"{name} : un angle de volant positif doit braquer les deux roues à gauche d'environ {road * Deg:F2} deg ({r.YawLeft * Deg:F3} / {r.YawRight * Deg:F3})");
            Require(gap < tolerance, $"{name} : couple au volant {r.Torque:F2} N·m par la crémaillère contre {p.Torque:F2} N·m au pivot équivalent (écart {gap * 100:F1} % > {tolerance * 100:F0} %)");
            // The torque partition is exact: lateral is the remainder, and the torque is the sum of the wheel moments times their ratio.
            Require(r.Residual <= 1e-4f, $"{name} : la partition ne referme pas le couple ({r.Residual:E2} N·m)");
            Require(r.ColumnGap <= 1e-3f, $"{name} : le couple diffère de la somme des moments de roue par leur rapport ({r.ColumnGap:E2} N·m)");
        }
    }

    /// <summary>Ackermann emerges from the position of the tie-rod end: with a rod parallel to the axle the outer wheel still turns
    /// more (the rod is short, its end moves on an arc), and moving the rack end backward or forward shifts the angle gap between the
    /// two wheels in a steady direction. No Ackermann setting is involved.</summary>
    private static void Ackermann(VehicleSpecs porsche)
    {
        const float road = .3f;
        float[] gaps = new float[3];
        float[] shifts = [0f, .06f, -.06f];
        for (int i = 0; i < shifts.Length; i++)
        {
            Reading r = Hold(Racked(porsche, RealArmMeters, shifts[i], .06f), road, 0f, 1.5f);
            gaps[i] = r.YawLeft - r.YawRight;
            Console.WriteLine($"  barre {F(shifts[i] * 1000, "F0")} mm : roue intérieure {F(r.YawLeft * Deg, "F2")} deg, extérieure {F(r.YawRight * Deg, "F2")} deg (écart {F(gaps[i] * Deg, "F2")} deg)");
        }
        const float margin = .3f / Deg;
        Require(gaps[2] > gaps[0] + margin && gaps[0] > gaps[1] + margin,
            $"l'Ackermann doit découler de la position de la biellette : écart intérieure - extérieure {gaps[2] * Deg:F2} / {gaps[0] * Deg:F2} / {gaps[1] * Deg:F2} deg pour -60 / 0 / +60 mm");
    }

    /// <summary>Beyond the rack stop the wheels no longer turn; the left and right turns are mirror images.</summary>
    private static void Stop(VehicleSpecs porsche)
    {
        const float limit = .04f;
        VehicleSpecs specs = Racked(porsche, RealArmMeters, 0f, limit);
        float perRadian = SteeringArmMeters / porsche.SteeringRatio, lock_ = porsche.EffectiveMaximumRoadWheelAngleRadians;
        float atStop = limit / perRadian / porsche.SteeringRatio;
        Require(atStop < lock_, $"le scénario suppose que la butée ({atStop:F3} rad de roue) précède la butée de volant ({lock_:F3} rad)");
        Reading below = Hold(specs, atStop * .7f, 0f, 1f), at = Hold(specs, atStop, 0f, 1f), beyond = Hold(specs, lock_, 0f, 1f), mirror = Hold(specs, -atStop, 0f, 1f);
        Console.WriteLine($"  butée de crémaillère {F(limit * 1000, "F0")} mm : braquage {F(below.YawLeft * Deg)} deg à 70 % de la course, {F(at.YawLeft * Deg)} à la butée, {F(beyond.YawLeft * Deg)} à la butée de volant ; virage à droite {F(mirror.YawRight * Deg)} deg à droite");
        Require(at.YawLeft > below.YawLeft + .002f, "le braquage doit croître jusqu'à la butée");
        Require(MathF.Abs(beyond.YawLeft - at.YawLeft) < 1e-3f && MathF.Abs(beyond.YawRight - at.YawRight) < 1e-3f,
            $"au-delà de la butée le braquage ne doit plus croître ({beyond.YawLeft * Deg:F3} contre {at.YawLeft * Deg:F3} deg)");
        Require(MathF.Abs(at.YawLeft + mirror.YawRight) < 1e-3f && MathF.Abs(at.YawRight + mirror.YawLeft) < 1e-3f,
            $"un virage à droite doit être l'image miroir du virage à gauche ({at.YawLeft * Deg:F3} / {at.YawRight * Deg:F3} contre {mirror.YawRight * Deg:F3} / {mirror.YawLeft * Deg:F3} deg)");
    }

    private static void Cost(VehicleSpecs porsche)
    {
        (long bytes, double microseconds) = SuspensionIntegrationScenarios.Cost(Racked(porsche, RealArmMeters, 0f, .09f));
        Console.WriteLine($"  4 000 pas à 2 000 Hz, direction par la crémaillère : {bytes} octet");
        Console.WriteLine($"  ~ direction par la crémaillère : {F(microseconds, "F1")} µs par pas");
        Require(bytes == 0, $"la direction par la crémaillère a alloué {bytes} octets en 4 000 pas");
    }
}
