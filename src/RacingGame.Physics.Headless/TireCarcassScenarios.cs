using System.Globalization;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Carcass of the tyre (lot S4 of the tire-physics plan): longitudinal relaxation and lateral spring-damper in place of the
/// first-order filter. Both parameters at 0 leave the solver unchanged.</summary>
internal static class TireCarcassScenarios
{
    private const float Length = .2f;
    private static string F(float value, string format = "F3") => value.ToString(format, CultureInfo.InvariantCulture);

    public static void Verify(VehicleSpecs porsche)
    {
        Formulas();
        Relaxation();
        SpringDamper();
        Vehicle(porsche);
    }

    private static void Formulas()
    {
        TireModelSettings neutral = TireModelSettings.Generic;
        Require(neutral.IsValid && neutral.LongitudinalRelaxationLengthMeters == 0f && neutral.CarcassLateralDampingRatio == 0f,
            "les valeurs par défaut doivent être valides et à 0");
        Require(TireCarcass.Relax(.3f, .1f, 30f, 0f, .0025f) == .3f, "longueur 0 : le glissement est repris tel quel, au bit près");
        Require((neutral with { LongitudinalRelaxationLengthMeters = .25f, CarcassLateralDampingRatio = .7f }).IsValid, "carcasse active et bornée valide");
        foreach (TireModelSettings bad in new[]
        {
            neutral with { LongitudinalRelaxationLengthMeters = 1.1f }, neutral with { LongitudinalRelaxationLengthMeters = -.1f },
            neutral with { CarcassLateralDampingRatio = .1f }, neutral with { CarcassLateralDampingRatio = 3.5f },
            neutral with { CarcassLateralDampingRatio = float.NaN }, neutral with { LongitudinalRelaxationLengthMeters = float.NaN }
        })
            Require(!bad.IsValid, "une valeur de carcasse hors bornes doit être refusée");
    }

    /// <summary>Value of the longitudinal response to a unit step after one relaxation length rolled.</summary>
    private static float RelaxedAfterOneLength(int hz, float speed)
    {
        float dt = 1f / hz, value = 0f;
        int steps = (int)MathF.Round(Length / speed * hz);
        for (int i = 0; i < steps; i++) value = TireCarcass.Relax(1f, value, speed, Length, dt);
        return value;
    }

    private static void Relaxation()
    {
        float expected = 1f - MathF.Exp(-1f);
        float slow = RelaxedAfterOneLength(400, 40f), fast = RelaxedAfterOneLength(4000, 40f);
        Console.WriteLine($"  relaxation longitudinale, échelon de glissement, après une longueur ({F(Length, "F2")} m) : {F(slow)} (400 Hz) / {F(fast)} (4 000 Hz), attendu {F(expected)}");
        Require(MathF.Abs(slow - expected) < .02f && MathF.Abs(fast - expected) < .02f, "après une longueur de relaxation, 63,2 % de l’échelon");
        Require(MathF.Abs(slow - fast) < .01f, "la réponse à l’échelon doit être la même à 400 et à 4 000 Hz");
        Require(MathF.Abs(RelaxedAfterOneLength(400, 20f) - RelaxedAfterOneLength(400, 40f)) < .005f,
            "la réponse doit dépendre de la distance parcourue, pas de la vitesse");
    }

    /// <summary>Unit step response in distance: peak value, distance of the peak and final value after 25 lengths.</summary>
    private static (float Peak, float PeakDistance, float Final) Step(int hz, float speed, float damping, float length = Length)
    {
        float dt = 1f / hz, value = 0f, rate = 0f, peak = 0f, peakAt = 0f;
        int steps = (int)(25f * length / speed * hz);
        for (int i = 1; i <= steps; i++)
        {
            TireCarcass.SpringDamper(1f, ref value, ref rate, speed, length, damping, dt);
            Require(float.IsFinite(value) && float.IsFinite(rate), "la carcasse latérale doit rester finie");
            if (value > peak) { peak = value; peakAt = i * dt * speed; }
        }
        return (peak, peakAt, value);
    }

    private static void SpringDamper()
    {
        const float zeta = .5f;
        float overshoot = MathF.Exp(-MathF.PI * zeta / MathF.Sqrt(1f - zeta * zeta));
        var under = Step(4000, 40f, zeta);
        var underSlow = Step(400, 40f, zeta);
        float distance = MathF.PI * Length / MathF.Sqrt(1f - zeta * zeta);
        Console.WriteLine($"  carcasse latérale ζ=0,5 : dépassement {F((under.Peak - 1f) * 100f, "F1")} % (théorie {F(overshoot * 100f, "F1")} %), pic à {F(under.PeakDistance, "F3")} m (théorie {F(distance)} m)");
        Require(MathF.Abs(under.Peak - 1f - overshoot) < .01f, "dépassement de l’amortissement sous-critique");
        Require(MathF.Abs(under.PeakDistance - distance) < .02f, "distance du pic de la réponse sous-critique");
        Require(MathF.Abs(under.Final - 1f) < .01f, "le régime établi de la carcasse est la cible, sans écart statique");
        Require(MathF.Abs(underSlow.Peak - under.Peak) < .005f && MathF.Abs(underSlow.PeakDistance - under.PeakDistance) < .1f,
            "réponse sous-critique à 400 et à 4 000 Hz");
        foreach (float damping in new[] { 1f, 2f })
        {
            var s = Step(400, 40f, damping);
            Require(s.Peak <= 1.001f && MathF.Abs(s.Final - 1f) < .01f, $"ζ={F(damping, "F1")} : sans dépassement, valeur finale 1");
            Require(MathF.Abs(s.Peak - Step(4000, 40f, damping).Peak) < .005f, $"ζ={F(damping, "F1")} : 400 et 4 000 Hz concordent");
        }
        // Stability: exact integration holds at w*dt well above 1 (100 m/s, short length, 400 Hz) and at a standstill.
        var stiff = Step(400, 100f, .3f, .05f);
        Require(MathF.Abs(stiff.Final - 1f) < .01f, "intégration stable à ω·dt élevé");
        float value = 0f, rate = 0f;
        for (int i = 0; i < 4000; i++) TireCarcass.SpringDamper(1f, ref value, ref rate, 0f, Length, .7f, .0025f);
        Require(MathF.Abs(value - 1f) < 1e-3f && MathF.Abs(rate) < 1e-2f, "à l’arrêt, la carcasse converge à vitesse plancher");
    }

    private static VehicleSpecs WithCarcass(VehicleSpecs baseSpecs, float longitudinal, float damping)
    {
        VehicleSpecs specs = baseSpecs;
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        specs.FrontTireModel = specs.GetTireModel(true) with { LongitudinalRelaxationLengthMeters = longitudinal, CarcassLateralDampingRatio = damping };
        specs.RearTireModel = specs.GetTireModel(false) with { LongitudinalRelaxationLengthMeters = longitudinal, CarcassLateralDampingRatio = damping };
        return specs;
    }

    /// <summary>Steady circle: mean utilisation and lateral force of the four tyres over the last seconds.</summary>
    private static (float Utilization, float Lateral, float Hash) Circle(VehicleSpecs specs, int hz, Action<VehicleSimulator>? afterWarmup = null)
    {
        const float radius = 60f, speed = 22f;
        float dt = 1f / hz;
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, speed, hz);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector2 center = new(s.PositionMeters.X, s.PositionMeters.Y + radius);
        float utilization = 0f, lateral = 0f;
        int n = 0;
        for (int i = 0; i < 8 * hz; i++)
        {
            Vector2 radial = new(s.PositionMeters.X - center.X, s.PositionMeters.Y - center.Y);
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan((radial.Length() - radius) / 15f);
            float error = MathF.IEEERemainder(desired - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f;
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = 4, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .3f * (speed - s.LinearVelocityMps.Length()), 0f, 1f),
            });
            sim.Step(dt);
            s = sim.ReadSnapshot();
            if (i == 3 * hz) afterWarmup?.Invoke(sim);
            if (i >= 5 * hz)
            {
                PhysicsTelemetry t = sim.ReadTelemetry();
                utilization += (t.FrontLeft.GripUtilization + t.FrontRight.GripUtilization + t.RearLeft.GripUtilization + t.RearRight.GripUtilization) * .25f;
                lateral += MathF.Abs(t.FrontLeft.LateralForceNewtons) + MathF.Abs(t.FrontRight.LateralForceNewtons) +
                    MathF.Abs(t.RearLeft.LateralForceNewtons) + MathF.Abs(t.RearRight.LateralForceNewtons);
                n++;
            }
        }
        return (utilization / n, lateral / n, s.PositionMeters.X + 3f * s.PositionMeters.Y);
    }

    private static void Vehicle(VehicleSpecs porsche)
    {
        VehicleSpecs plain = WithCarcass(porsche, 0f, 0f), carcass = WithCarcass(porsche, .15f, .7f);
        var reference = Circle(plain, 400);
        var again = Circle(plain, 400);
        Require(BitConverter.SingleToInt32Bits(reference.Hash) == BitConverter.SingleToInt32Bits(again.Hash) &&
            BitConverter.SingleToInt32Bits(reference.Utilization) == BitConverter.SingleToInt32Bits(again.Utilization),
            "paramètres à 0 : le véhicule doit rester déterministe et inchangé");
        var slow = Circle(carcass, 400);
        var fast = Circle(carcass, 4000);
        Console.WriteLine($"  virage établi R60 m à 79 km/h, carcasse active (σx 0,15 m, ζ 0,7) : utilisation {F(slow.Utilization)} / {F(fast.Utilization)} (400 / 4 000 Hz), sans carcasse {F(reference.Utilization)} ; force latérale {F(slow.Lateral, "F0")} / {F(fast.Lateral, "F0")} N");
        Require(BitConverter.SingleToInt32Bits(slow.Hash) != BitConverter.SingleToInt32Bits(reference.Hash), "la carcasse active doit modifier la trajectoire");
        Require(MathF.Abs(slow.Utilization - reference.Utilization) <= .05f * reference.Utilization, "en régime établi la carcasse ne doit pas changer l’utilisation (> 5 %)");
        Require(MathF.Abs(slow.Utilization - fast.Utilization) <= .05f * MathF.Max(slow.Utilization, fast.Utilization), "utilisation à 400 et 4 000 Hz (> 5 %)");
        Require(MathF.Abs(slow.Lateral - fast.Lateral) <= .05f * MathF.Max(slow.Lateral, fast.Lateral), "force latérale à 400 et 4 000 Hz (> 5 %)");

        long bytes = 0;
        Circle(carcass, 400, sim =>
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++) sim.Step(1f / 400);
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        });
        Require(bytes == 0, $"le pas avec carcasse a alloué {bytes} octets en 2000 pas");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
