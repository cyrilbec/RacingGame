using System.Globalization;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Camber of the tyre (lot S3 of the tire-physics plan): thrust, lateral mu around an optimum lean, load across the
/// three tread bands. Every parameter at 0 leaves the solver unchanged.</summary>
internal static class TireCamberScenarios
{
    private const float Inward = .05f;      // ~2.9 degrees of inward lean
    private const float Thrust = 2.5f;
    private const float Optimum = .05f;
    private const float Curvature = 60f;
    private const float LaneShift = 10f;

    private static string F(float value, string format = "F3") => value.ToString(format, CultureInfo.InvariantCulture);

    private static TireModelSettings Camber(TireModelSettings tire, float inward, float thrust, float curvature, float shift) =>
        tire with
        {
            StaticCamberRadians = -inward, CamberThrustPerRad = thrust, CamberGripOptimumRadians = curvature > 0f ? Optimum : 0f,
            CamberGripLossPerRad2 = curvature, CamberLoadShiftPerRad = shift
        };

    private static VehicleSpecs WithRearCamber(VehicleSpecs baseSpecs, float inward, float thrust, float curvature, float shift)
    {
        VehicleSpecs specs = baseSpecs;
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        specs.RearTireModel = Camber(specs.GetTireModel(false), inward, thrust, curvature, shift);
        return specs;
    }

    public static void Verify(VehicleSpecs porsche)
    {
        Formulas();
        Bands();
        Thrusts(porsche);
        GripOptimum(porsche);
        Consistency(porsche);
    }

    private static void Formulas()
    {
        TireModelSettings neutral = TireModelSettings.Generic;
        Require(neutral.IsValid && !neutral.UsesCamber, "les valeurs par défaut doivent être valides et sans carrossage");
        Require(neutral.CamberGripFactor(.1f) == 1f && neutral.CamberLaneShift(.1f) == 0f, "paramètres à 0 : facteur de grip 1 et déport de charge nul, au bit près");
        TireModelSettings t = Camber(neutral, 0f, Thrust, Curvature, LaneShift);
        Require(t.IsValid && t.UsesCamber, "un carrossage actif et borné doit être valide");
        Require(t.CamberGripFactor(0f) == 1f, "le grip est inchangé sans carrossage");
        float peak = t.CamberGripFactor(Optimum);
        Require(MathF.Abs(peak - (1f + Curvature * Optimum * Optimum)) < 1e-6f, $"pic de grip 1 + s·γo² = {1f + Curvature * Optimum * Optimum:F4}, mesuré {peak:F4}");
        foreach (float d in new[] { .01f, .03f, .06f })
            Require(t.CamberGripFactor(Optimum - d) < peak && t.CamberGripFactor(Optimum + d) < peak &&
                MathF.Abs(t.CamberGripFactor(Optimum - d) - t.CamberGripFactor(Optimum + d)) < 1e-6f,
                $"le grip doit décroître symétriquement autour de l’optimum (écart {d})");
        Require(t.CamberGripFactor(-.5f) == .5f && t.CamberGripFactor(.0f + 5f) == .5f, "le facteur de grip est borné à 0,5");
        Require(t.CamberLaneShift(10f) == .9f && t.CamberLaneShift(-10f) == -.9f, "le déport de charge est borné à ±0,9");
        foreach (TireModelSettings bad in new[]
        {
            neutral with { CamberThrustPerRad = 7f }, neutral with { CamberThrustPerRad = -1f }, neutral with { CamberGripOptimumRadians = .2f },
            neutral with { CamberGripLossPerRad2 = 500f }, neutral with { CamberLoadShiftPerRad = 16f }, neutral with { StaticCamberRadians = .3f },
            neutral with { CamberThrustPerRad = float.NaN }
        })
            Require(!bad.IsValid, "une valeur de carrossage hors bornes doit être refusée");
    }

    /// <summary>Mean tread temperature of each band after a loaded rolling run.</summary>
    private static float[] BandMeans(TireSpatialState state, int wheel)
    {
        float[] means = new float[TireSpatialState.Lanes];
        for (int lane = 0; lane < means.Length; lane++)
        {
            for (int sector = 0; sector < TireSpatialState.Sectors; sector++) means[lane] += state.Temperature(wheel, lane, sector);
            means[lane] /= TireSpatialState.Sectors;
        }
        return means;
    }

    private static TireSpatialState Run(TireModelSettings settings, float inward)
    {
        var state = new TireSpatialState();
        for (int wheel = 0; wheel < 4; wheel++)
            for (int i = 0; i < 4000; i++)
                state.Step(wheel, .0025f, 20f, 30f, 85f, .04f, .06f, 6000f, 3800f, 1f, 0f, settings, inward);
        return state;
    }

    private static bool Same(TireSpatialState a, TireSpatialState b)
    {
        for (int wheel = 0; wheel < 4; wheel++)
            for (int lane = 0; lane < TireSpatialState.Lanes; lane++)
                for (int sector = 0; sector < TireSpatialState.Sectors; sector++)
                    if (BitConverter.SingleToInt32Bits(a.Temperature(wheel, lane, sector)) != BitConverter.SingleToInt32Bits(b.Temperature(wheel, lane, sector)) ||
                        BitConverter.SingleToInt32Bits(a.Wear(wheel, lane, sector)) != BitConverter.SingleToInt32Bits(b.Wear(wheel, lane, sector))) return false;
        return true;
    }

    private static void Bands()
    {
        TireModelSettings shifted = TireModelSettings.Generic with { CamberLoadShiftPerRad = LaneShift };
        TireSpatialState plain = Run(TireModelSettings.Generic, Inward), flat = Run(shifted, 0f), leaning = Run(shifted, Inward);
        // Without a shift setting, or without lean, the bands are those of the unchanged model.
        Require(Same(plain, Run(TireModelSettings.Generic, 0f)),
            "un déport à 0 doit laisser les bandes inchangées, quel que soit le carrossage");
        Require(Same(flat, Run(TireModelSettings.Generic, 0f)), "sans inclinaison, le déport doit laisser les bandes inchangées");
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float[] reference = BandMeans(plain, wheel), banded = BandMeans(leaning, wheel);
            int inner = (wheel & 1) == 0 ? 2 : 0, outer = 2 - inner;
            Require(banded[inner] > banded[outer] + .5f, $"roue {wheel} : la bande intérieure doit être plus chaude ({F(banded[inner], "F2")} / {F(banded[outer], "F2")} °C)");
            Require(MathF.Abs(reference[inner] - reference[outer]) < 1e-4f, $"roue {wheel} : sans déport les bandes latérales doivent être égales");
            float gain = banded[inner] + banded[outer] + banded[1] - (reference[inner] + reference[outer] + reference[1]);
            float rise = reference[0] + reference[1] + reference[2] - 3f * 20f;
            Require(MathF.Abs(gain) < .03f * rise, $"roue {wheel} : l’énergie doit se conserver (écart {F(gain, "F2")} °C sur {F(rise, "F2")} °C)");
            if (wheel == 0) Console.WriteLine($"  bandes roue gauche, inclinaison 2,9° : {F(banded[0], "F2")} / {F(banded[1], "F2")} / {F(banded[2], "F2")} °C (sans : {F(reference[0], "F2")} / {F(reference[1], "F2")} / {F(reference[2], "F2")})");
        }
    }

    private sealed record Sample(float RearLeftLateral, float RearRightLateral, float RearLeftLoad, float RearRightLoad,
        float RearUtilization, float RearLateral);

    private static void Cruise(VehicleSimulator sim, VehicleSpecs specs, int hz, float speed, float seconds, Action? sample)
    {
        float dt = 1f / hz;
        for (int i = 0; i < (int)(seconds * hz); i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = 4, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .3f * (speed - s.LinearVelocityMps.Length()), 0f, 1f),
            });
            sim.Step(dt);
            sample?.Invoke();
        }
    }

    private static Sample Straight(VehicleSpecs specs, int hz)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 150f / 3.6f, hz);
        Cruise(sim, specs, hz, 150f / 3.6f, 1.5f, null);
        float[] sum = new float[5];
        int n = 0;
        Cruise(sim, specs, hz, 150f / 3.6f, 2f, () =>
        {
            PhysicsTelemetry t = sim.ReadTelemetry();
            sum[0] += t.RearLeft.LateralForceNewtons; sum[1] += t.RearRight.LateralForceNewtons;
            sum[2] += t.RearLeft.NormalLoadNewtons; sum[3] += t.RearRight.NormalLoadNewtons; n++;
        });
        return new(sum[0] / n, sum[1] / n, sum[2] / n, sum[3] / n, 0f, 0f);
    }

    private static void Thrusts(VehicleSpecs porsche)
    {
        Sample none = Straight(WithRearCamber(porsche, 0f, 0f, 0f, 0f), 400);
        Sample zero = Straight(WithRearCamber(porsche, 0f, Thrust, 0f, 0f), 400);
        Sample one = Straight(WithRearCamber(porsche, Inward, Thrust, 0f, 0f), 400);
        Sample two = Straight(WithRearCamber(porsche, 2f * Inward, Thrust, 0f, 0f), 400);
        Sample outward = Straight(WithRearCamber(porsche, -Inward, Thrust, 0f, 0f), 400);
        float Ratio(float lateral, float load) => lateral / load;
        float expected = Thrust * Inward;
        Console.WriteLine($"  poussée arrière à 150 km/h, 2,9° vers l’intérieur : G {F(Ratio(one.RearLeftLateral, one.RearLeftLoad))} D {F(Ratio(one.RearRightLateral, one.RearRightLoad))} × Fz (formule k·γ = {F(expected)})");
        Require(MathF.Abs(Ratio(none.RearLeftLateral, none.RearLeftLoad)) < .01f && MathF.Abs(Ratio(none.RearRightLateral, none.RearRightLoad)) < .01f,
            "sans carrossage, la force latérale arrière en ligne droite doit rester nulle");
        Require(MathF.Abs(Ratio(zero.RearLeftLateral, zero.RearLeftLoad)) < .01f, "une poussée sans inclinaison ne doit rien ajouter");
        // Both rear tyres lean inward: each pushes towards the car axis (left tyre to the right = negative left force).
        Require(Ratio(one.RearLeftLateral, one.RearLeftLoad) is <= -.7f * .125f and >= -1.1f * .125f &&
            Ratio(one.RearRightLateral, one.RearRightLoad) is >= .7f * .125f and <= 1.1f * .125f,
            $"poussée de {F(Ratio(one.RearLeftLateral, one.RearLeftLoad))} / {F(Ratio(one.RearRightLateral, one.RearRightLoad))} × Fz, attendu ±{F(expected)} à 30 % (grip de surface, charge et température)");
        Require(MathF.Abs(MathF.Abs(one.RearLeftLateral / one.RearLeftLoad) - MathF.Abs(one.RearRightLateral / one.RearRightLoad)) < .15f * expected,
            "la poussée doit être symétrique entre la roue gauche et la roue droite");
        float doubled = Ratio(two.RearRightLateral, two.RearRightLoad) / Ratio(one.RearRightLateral, one.RearRightLoad);
        Require(doubled is >= 1.8f and <= 2.2f, $"la poussée doit croître linéairement avec l’inclinaison (×{F(doubled, "F2")} pour ×2)");
        Require(Ratio(outward.RearRightLateral, outward.RearRightLoad) < -.7f * .125f, "un carrossage vers l’extérieur doit inverser la poussée");
    }

    private sealed record Corner(float Utilization, float Lateral, float Thrust);

    /// <summary>Steady circle at constant speed: mean rear grip utilisation and lateral force over the last seconds.</summary>
    private static Corner Circle(VehicleSpecs specs, int hz, float radius = 60f, float speed = 22f, float seconds = 8f, Action<VehicleSimulator>? afterWarmup = null)
    {
        float dt = 1f / hz;
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, speed, hz);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector2 center = new(s.PositionMeters.X, s.PositionMeters.Y + radius);
        float utilization = 0f, lateral = 0f;
        int n = 0;
        for (int i = 0; i < (int)(seconds * hz); i++)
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
                utilization += (t.RearLeft.GripUtilization + t.RearRight.GripUtilization) * .5f;
                lateral += MathF.Abs(t.RearLeft.LateralForceNewtons) + MathF.Abs(t.RearRight.LateralForceNewtons);
                n++;
            }
        }
        return new(utilization / n, lateral / n, 0f);
    }

    private static void GripOptimum(VehicleSpecs porsche)
    {
        // Rear tyres only; the same circle, the rear lean set to nothing, the optimum, then three times the optimum.
        Corner flat = Circle(WithRearCamber(porsche, 0f, 0f, Curvature, 0f), 400);
        Corner best = Circle(WithRearCamber(porsche, Optimum, 0f, Curvature, 0f), 400);
        Corner over = Circle(WithRearCamber(porsche, 3f * Optimum, 0f, Curvature, 0f), 400);
        Corner reference = Circle(WithRearCamber(porsche, 0f, 0f, 0f, 0f), 400);
        Console.WriteLine($"  virage établi R60 m à 79 km/h, utilisation arrière : sans carrossage {F(reference.Utilization)}, γ=0 avec μ(γ) {F(flat.Utilization)}, optimum {F(best.Utilization)}, 3 × optimum {F(over.Utilization)}");
        Require(flat.Utilization >= reference.Utilization && flat.Utilization <= 1.08f * reference.Utilization,
            "à γ statique nul, seul le roulis de caisse incline la roue (le pneu extérieur perd un peu de grip) : utilisation entre 1 et 1,08 fois celle sans carrossage");
        Require(best.Utilization < flat.Utilization - .01f, "à l’optimum, le grip est maximal : l’utilisation arrière doit baisser");
        Require(over.Utilization > flat.Utilization + .01f, "bien au-delà de l’optimum, le grip tombe sous celui à γ nul : l’utilisation doit monter");
    }

    private static void Consistency(VehicleSpecs porsche)
    {
        VehicleSpecs all = WithRearCamber(porsche, Inward, Thrust, Curvature, LaneShift);
        Corner slow = Circle(all, 400), fast = Circle(all, 4000);
        Console.WriteLine($"  cohérence 400/4 000 Hz en virage, tous effets : utilisation arrière {F(slow.Utilization)} / {F(fast.Utilization)}, force latérale {F(slow.Lateral, "F0")} / {F(fast.Lateral, "F0")} N");
        Require(MathF.Abs(slow.Utilization - fast.Utilization) <= .05f * MathF.Max(slow.Utilization, fast.Utilization), "utilisation arrière à 400 et 4 000 Hz (> 5 %)");
        Require(MathF.Abs(slow.Lateral - fast.Lateral) <= .05f * MathF.Max(slow.Lateral, fast.Lateral), "force latérale arrière à 400 et 4 000 Hz (> 5 %)");

        long bytes = 0;
        Circle(all, 400, seconds: 8f, afterWarmup: sim =>
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++) sim.Step(1f / 400);
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        });
        Require(bytes == 0, $"le pas avec carrossage a alloué {bytes} octets en 2000 pas");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
