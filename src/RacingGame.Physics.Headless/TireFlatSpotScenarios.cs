using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Session;

/// <summary>Flat-spot profile of a tyre: formation, uniform-wear rejection, rate independence, lookup and validation.</summary>
internal static class TireFlatSpotScenarios
{
    private const float HalfPatchRad = .29f;
    private const float PatchAreaM2 = .02f;
    private const float TwoPi = 2f * MathF.PI;

    private static TireModelSettings Settings(float rate = 3f, float max = 3f) =>
        TireModelSettings.Generic with { FlatSpotDepthMmPerMJ = rate, FlatSpotMaxDepthMm = max };

    public static void State()
    {
        TireModelSettings settings = Settings();

        // Locked wheel: centred flat spot at the formula depth, then capped at the maximum.
        var state = new TireFlatSpotState();
        state.Deposit(0, 1f, 1f, HalfPatchRad, 200_000f, settings, PatchAreaM2);
        float expected = 200_000f * 3f * 1e-9f;
        float depth = state.DepthMeters(0);
        Require(MathF.Abs(depth - expected) <= expected * .01f, $"profondeur du plat {depth:E3} m, attendu {expected:E3} m à 1 %");
        float atFlat = state.MeanDeficitMeters(0, 1f, 1f, 0f);
        float opposite = state.MeanDeficitMeters(0, 1f + MathF.PI, 1f + MathF.PI, 0f);
        Require(atFlat > 0f && opposite < 0f && atFlat > depth * .8f, "le déficit doit être maximal face au plat et négatif à l’opposé");
        Require(state.DepthMeters(1) == 0f && state.MeanDeficitMeters(1, 1f, 1f, HalfPatchRad) == 0f, "les autres roues doivent rester sans plat");
        state.Deposit(0, 1f, 1f, HalfPatchRad, 50_000_000f, settings, PatchAreaM2);
        Require(MathF.Abs(state.DepthMeters(0) - 3e-3f) < 1e-7f, "le plat doit être borné à FlatSpotMaxDepthMm");
        state.Reset();
        Require(state.DepthMeters(0) == 0f, "Reset doit effacer le plat");

        // A deposit spanning a full lap creates no flat spot.
        state.Deposit(0, 0f, TwoPi, HalfPatchRad, 200_000f, settings, PatchAreaM2);
        Require(state.DepthMeters(0) < 1e-9f, "un dépôt sur un tour complet ne doit pas créer de plat");

        // Same energy deposited by rolling steps at 400 Hz and 4 000 Hz: no beat pattern.
        const int deposits = 1000;
        float totalEnergy = 200_000f;
        float lockedDepth = totalEnergy * 3f * 1e-9f;
        foreach (float step in new[] { .36f, .036f })
        {
            state.Reset();
            float angle = 0f;
            for (int i = 0; i < deposits; i++)
            {
                state.Deposit(0, -(angle + step), -angle, HalfPatchRad, totalEnergy / deposits, settings, PatchAreaM2);
                angle += step;
            }
            Require(state.DepthMeters(0) < lockedDepth * .02f,
                $"pas {step} rad : le roulement ne doit pas creuser de motif ({state.DepthMeters(0):E3} m pour {lockedDepth:E3} m bloqué)");
        }

        // Mean deficit: zero over a lap, continuous across 0 and 2π.
        state.Reset();
        state.Deposit(0, .05f, .05f, HalfPatchRad, 200_000f, settings, PatchAreaM2);
        Require(MathF.Abs(state.MeanDeficitMeters(0, 0f, TwoPi - 2f * HalfPatchRad, HalfPatchRad)) < 1e-9f, "la moyenne sur un tour doit être nulle");
        float previous = state.MeanDeficitMeters(0, -.3f, -.3f, HalfPatchRad);
        float maxJump = 0f, peak = float.MinValue, peakAngle = 0f;
        for (float a = -.3f; a < TwoPi + .3f; a += .002f)
        {
            float value = state.MeanDeficitMeters(0, a, a, HalfPatchRad);
            maxJump = MathF.Max(maxJump, MathF.Abs(value - previous));
            previous = value;
            if (value > peak) { peak = value; peakAngle = a; }
        }
        float peakWrapped = (peakAngle % TwoPi + TwoPi) % TwoPi;
        Require(MathF.Abs(peakWrapped - .05f) < .15f, $"le déficit doit être maximal face au plat ({peakWrapped:F3} rad)");
        Require(maxJump < state.DepthMeters(0) * .1f, $"saut de déficit {maxJump:E3} m trop grand (passage par 0 ou 2π)");
        Require(MathF.Abs(state.MeanDeficitMeters(0, .05f, .05f, HalfPatchRad) - state.MeanDeficitMeters(0, .05f + TwoPi, .05f + TwoPi, HalfPatchRad)) < 1e-9f,
            "le déficit doit être périodique");

        // Zero rate: nothing is created.
        var none = new TireFlatSpotState();
        none.Deposit(0, 0f, 0f, HalfPatchRad, 1e9f, TireModelSettings.Generic, PatchAreaM2);
        Require(none.DepthMeters(0) == 0f && none.MeanDeficitMeters(0, 0f, 0f, HalfPatchRad) == 0f, "un taux nul ne doit rien créer");

        // No allocation.
        state.Reset();
        long before = GC.GetAllocatedBytesForCurrentThread();
        float sink = 0f;
        for (int i = 0; i < 10_000; i++)
        {
            state.Deposit(i & 3, i * .01f, i * .01f + .02f, HalfPatchRad, 100f, settings, PatchAreaM2);
            sink += state.MeanDeficitMeters(i & 3, i * .01f, i * .01f + .02f, HalfPatchRad) + state.DepthMeters(i & 3);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0 && float.IsFinite(sink), $"le plat ne doit pas allouer ({allocated} octets)");

        // Validation.
        Require(!Settings(60f, 3f).IsValid, "un taux de 60 doit être refusé");
        Require(!Settings(3f, 0f).IsValid, "un taux de 3 avec un maximum à 0 doit être refusé");
        Require(!Settings(3f, 9f).IsValid, "un maximum de 9 doit être refusé");
        Require(!Settings(0f, 3f).IsValid, "un maximum sans taux doit être refusé");
        Require(Settings(3f, 3f).IsValid && TireModelSettings.Generic.IsValid, "les valeurs de départ et l’absence de plat doivent être valides");
        Console.WriteLine($"  plat: profondeur {depth * 1000f:F4} mm, roulement {state.DepthMeters(0) * 1000f:F5} mm");
    }

    private static VehicleSpecs WithFlat(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        specs.FrontTireModel = specs.GetTireModel(true) with { FlatSpotDepthMmPerMJ = 3f, FlatSpotMaxDepthMm = 3f };
        specs.RearTireModel = specs.GetTireModel(false) with { FlatSpotDepthMmPerMJ = 3f, FlatSpotMaxDepthMm = 3f };
        return specs;
    }

    /// <summary>Full brake from 180 km/h for 0.8 s; returns the flat-spot depth of each wheel in mm.</summary>
    private static float[] BrakeDepths(VehicleSpecs specs, int hz, int? absLevel)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
        CockpitSelection cockpit = absLevel is { } l ? new CockpitSelection { AbsLevel = l } : default;
        for (int i = 0; i < (int)(.8f * hz); i++)
        {
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = cockpit });
            sim.Step(1f / hz);
        }
        PhysicsTelemetry t = sim.ReadTelemetry();
        return [t.FrontLeft.FlatSpotDepthMeters * 1e3f, t.FrontRight.FlatSpotDepthMeters * 1e3f,
            t.RearLeft.FlatSpotDepthMeters * 1e3f, t.RearRight.FlatSpotDepthMeters * 1e3f];
    }

    /// <summary>Lock-up forms a flat spot only on a sliding wheel: depth range, ABS effect, steady cornering, rate independence, no effect on the other outputs.</summary>
    public static void Lockup(VehicleSpecs baseSpecs)
    {
        VehicleSpecs specs = WithFlat(baseSpecs);
        string Fmt(float[] d) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"AV {d[0]:F3}/{d[1]:F3} AR {d[2]:F3}/{d[3]:F3} mm");
        float[] locked = BrakeDepths(specs, 400, 0), abs = BrakeDepths(specs, 400, null), fine = BrakeDepths(specs, 4000, 0);
        Console.WriteLine($"  freinage à fond 180 km/h 0,8 s, 400 Hz : {Fmt(locked)} ; avec ABS : {Fmt(abs)} ; 4 000 Hz : {Fmt(fine)}");
        float front = MathF.Max(locked[0], locked[1]), frontAbs = MathF.Max(abs[0], abs[1]), frontFine = MathF.Max(fine[0], fine[1]);
        Require(front is >= .1f and <= 3.0001f, $"plat avant entre 0,1 et 3 mm (mesuré {front:F3})");
        Require(frontAbs * 5f <= front, $"avec ABS le plat doit être au moins 5 fois moins profond ({frontAbs:F3} contre {front:F3})");
        Require(MathF.Abs(front - frontFine) <= .15f * MathF.Max(front, frontFine), $"profondeur à 400 et 4 000 Hz : {front:F3} / {frontFine:F3} mm (écart > 15 %)");

        // Steady cornering, no lock-up.
        const float radius = 120f, speed = 42f;
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, 400);
        AbsModulatorScenarios.Drive(sim, specs, speed, 400);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector2 center = new(s.PositionMeters.X, s.PositionMeters.Y + radius);
        for (int i = 0; i < 60 * 400; i++)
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
            sim.Step(1f / 400);
            s = sim.ReadSnapshot();
        }
        PhysicsTelemetry c = sim.ReadTelemetry();
        float cornering = MathF.Max(MathF.Max(c.FrontLeft.FlatSpotDepthMeters, c.FrontRight.FlatSpotDepthMeters),
            MathF.Max(c.RearLeft.FlatSpotDepthMeters, c.RearRight.FlatSpotDepthMeters)) * 1e3f;
        Console.WriteLine($"  virage stabilisé R{radius:F0} m à {speed * 3.6f:F0} km/h pendant 60 s : plat max {cornering:E2} mm");
        Require(cornering < .02f, $"virage stabilisé sans blocage : plat < 0,02 mm (mesuré {cornering:F4})");

        // The flat spot does not act on the contact yet: identical outputs with and without it.
        VehicleSpecs plain = specs;
        plain.FrontTireModel = specs.GetTireModel(true) with { FlatSpotDepthMmPerMJ = 0f, FlatSpotMaxDepthMm = 0f };
        plain.RearTireModel = specs.GetTireModel(false) with { FlatSpotDepthMmPerMJ = 0f, FlatSpotMaxDepthMm = 0f };
        VehicleSimulator a = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, 400), b = AbsModulatorScenarios.Spawn(plain, SurfaceType.TarmacDry, 400);
        AbsModulatorScenarios.Drive(a, specs, 180f / 3.6f, 400);
        AbsModulatorScenarios.Drive(b, plain, 180f / 3.6f, 400);
        for (int i = 0; i < 800; i++)
        {
            var input = new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } };
            a.SetDriverInputs(input); b.SetDriverInputs(input);
            a.Step(1f / 400); b.Step(1f / 400);
            VehicleRenderSnapshot sa = a.ReadSnapshot(), sb = b.ReadSnapshot();
            PhysicsTelemetry ta = a.ReadTelemetry(), tb = b.ReadTelemetry();
            bool same = sa.PositionMeters == sb.PositionMeters && sa.Orientation == sb.Orientation &&
                sa.LinearVelocityMps == sb.LinearVelocityMps && sa.AngularVelocityRadPerSec == sb.AngularVelocityRadPerSec &&
                ta.FrontLeft.NormalLoadNewtons == tb.FrontLeft.NormalLoadNewtons && ta.FrontLeft.LongitudinalForceNewtons == tb.FrontLeft.LongitudinalForceNewtons &&
                ta.RearRight.NormalLoadNewtons == tb.RearRight.NormalLoadNewtons && ta.RearRight.LateralForceNewtons == tb.RearRight.LateralForceNewtons;
            Require(same, $"le plat ne doit encore rien modifier au contact (écart au pas {i})");
        }
        Console.WriteLine("  état identique au bit près avec et sans plat sur 2 s de blocage");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
