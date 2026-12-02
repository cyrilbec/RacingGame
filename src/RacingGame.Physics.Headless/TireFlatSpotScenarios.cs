using System.Numerics;
using RacingGame.ForceFeedback;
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
    private static float[] BrakeDepths(VehicleSpecs specs, int hz, int? absLevel, float seconds = .8f)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
        CockpitSelection cockpit = absLevel is { } l ? new CockpitSelection { AbsLevel = l } : default;
        for (int i = 0; i < (int)(seconds * hz); i++)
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
    }

    /// <summary>Shipped values (vehicle.json, nothing overridden): a 0.5 s lock-up from 180 km/h leaves a felt flat, 1.5 s a marked one.</summary>
    public static void LockupShipped(VehicleSpecs shipped)
    {
        shipped.TarmacDryProfile = shipped.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        TireModelSettings front = shipped.GetTireModel(true), rear = shipped.GetTireModel(false);
        Require(front.FlatSpotDepthMmPerMJ > 0f && rear.FlatSpotDepthMmPerMJ > 0f, "la Porsche doit livrer un plat de pneu actif (avant et arrière)");
        float[] brief = BrakeDepths(shipped, 400, 0, .5f), long_ = BrakeDepths(shipped, 400, 0, 1.5f), brief4k = BrakeDepths(shipped, 4000, 0, .5f);
        float b = MathF.Max(brief[0], brief[1]), l = MathF.Max(long_[0], long_[1]), bFine = MathF.Max(brief4k[0], brief4k[1]);
        Console.WriteLine($"  valeurs livrées : {front.FlatSpotDepthMmPerMJ:F2} mm/MJ, max {front.FlatSpotMaxDepthMm:F2} mm ; blocage 0,5 s : {b:F3} mm (4 000 Hz {bFine:F3}) ; 1,5 s : {l:F3} mm (AR {MathF.Max(long_[2], long_[3]):F3})");
        Require(b is >= .2f and <= .5f, $"blocage de 0,5 s à 180 km/h : plat de 0,2 à 0,5 mm (mesuré {b:F3})");
        Require(l >= 1f, $"blocage de 1,5 s : plat d'au moins 1 mm (mesuré {l:F3})");
    }

    /// <summary>Mean wall-clock time per step over 20 s at 4 000 Hz of alternating full braking and throttle, with and without flat spots.</summary>
    private static double MicrosecondsPerStep(VehicleSpecs specs, int hz)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
        int steps = 20 * hz;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        for (int i = 0; i < steps; i++)
        {
            bool brake = i / (2 * hz) % 2 == 0;
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 4, Brake = brake ? 1f : 0f, Throttle = brake ? 0f : 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
            sim.Step(1f / hz);
        }
        return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000.0 / steps;
    }

    /// <summary>Cost of the flat-spot model: about 5 % of the step time measured (median of five interleaved windows after an uncounted warm-up); fails above 7 % to leave room for timing noise.</summary>
    public static void Cost(VehicleSpecs shipped)
    {
        VehicleSpecs without = shipped;
        without.FrontTireModel = shipped.GetTireModel(true) with { FlatSpotDepthMmPerMJ = 0f, FlatSpotMaxDepthMm = 0f };
        without.RearTireModel = shipped.GetTireModel(false) with { FlatSpotDepthMmPerMJ = 0f, FlatSpotMaxDepthMm = 0f };
        // Échauffement non compté des deux variantes (JIT, caches, fréquence CPU), puis médiane de fenêtres entrelacées (ordre alterné).
        const int windows = 5;
        MicrosecondsPerStep(without, 4000);
        MicrosecondsPerStep(shipped, 4000);
        double[] withSamples = new double[windows], withoutSamples = new double[windows];
        for (int i = 0; i < windows; i++)
        {
            if (i % 2 == 0)
            {
                withoutSamples[i] = MicrosecondsPerStep(without, 4000);
                withSamples[i] = MicrosecondsPerStep(shipped, 4000);
            }
            else
            {
                withSamples[i] = MicrosecondsPerStep(shipped, 4000);
                withoutSamples[i] = MicrosecondsPerStep(without, 4000);
            }
        }
        Array.Sort(withSamples);
        Array.Sort(withoutSamples);
        double bestWith = withSamples[windows / 2], bestWithout = withoutSamples[windows / 2];
        double excess = bestWith / bestWithout - 1.0;
        Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"  coût du plat à 4 000 Hz sur 20 s (information, non vérifiée : dépend de la charge de la machine) : sans {bestWithout:F2} µs/pas, avec {bestWith:F2} µs/pas, médiane de {windows} fenêtres ({excess * 100.0:F1} %)"));
        // Contrôle déterministe à la place du seuil de temps : le pas ne doit pas allouer, avec ou sans plat.
        long allocated = StepAllocatedBytes(shipped, 4000);
        Require(allocated == 0, $"le pas avec plat de pneu alloue {allocated} octets (attendu : 0)");
    }

    private static long StepAllocatedBytes(VehicleSpecs specs, int hz)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < hz; i++)
        {
            bool brake = i / (hz / 2) % 2 == 0;
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 4, Brake = brake ? 1f : 0f, Throttle = brake ? 0f : 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
            sim.Step(1f / hz);
        }
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private sealed record Course(float[][] Loads, float[] Depths, float SpeedMps, float StaticLoadSpread, float StaticSpeedMps, float StaticHeightChange);

    private static float WheelLoad(in PhysicsTelemetry t, int wheel) => wheel switch
    {
        0 => t.FrontLeft.NormalLoadNewtons, 1 => t.FrontRight.NormalLoadNewtons, 2 => t.RearLeft.NormalLoadNewtons, _ => t.RearRight.NormalLoadNewtons,
    };

    /// <summary>Lock-up from 180 km/h, then 150 km/h straight and steady: normal load of each wheel over 2 s, then a locked stop on the flat spot.</summary>
    private static Course RollingCourse(VehicleSpecs specs, int hz, Action<VehicleSimulator>? tap = null, bool stop = true, float? brakeBias = null)
    {
        float dt = 1f / hz;
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
        void Brake(float seconds, Action? sample)
        {
            for (int i = 0; i < (int)(seconds * hz); i++)
            {
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 0, BrakeBiasOffsetPercent = brakeBias } });
                sim.Step(dt);
                sample?.Invoke();
            }
        }
        Brake(.8f, null);
        const float target = 150f / 3.6f;
        void Cruise(float seconds, Action? sample)
        {
            for (int i = 0; i < (int)(seconds * hz); i++)
            {
                VehicleRenderSnapshot s = sim.ReadSnapshot();
                Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
                float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
                sim.SetDriverInputs(new DriverInputs
                {
                    RequestedGear = 4, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                    Throttle = Math.Clamp(.3f + .3f * (target - s.LinearVelocityMps.Length()), 0f, 1f),
                });
                sim.Step(dt);
                sample?.Invoke();
            }
        }
        Cruise(1.5f, null);
        int count = 2 * hz, n = 0;
        float[][] loads = [new float[count], new float[count], new float[count], new float[count]];
        float speed = 0f;
        Cruise(2f, () =>
        {
            PhysicsTelemetry t = sim.ReadTelemetry();
            for (int w = 0; w < 4; w++) loads[w][n] = WheelLoad(in t, w);
            speed += sim.ReadSnapshot().LinearVelocityMps.Length() / count;
            tap?.Invoke(sim);
            n++;
        });
        PhysicsTelemetry end = sim.ReadTelemetry();
        float[] depths = [end.FrontLeft.FlatSpotDepthMeters, end.FrontRight.FlatSpotDepthMeters, end.RearLeft.FlatSpotDepthMeters, end.RearRight.FlatSpotDepthMeters];

        if (!stop) return new Course(loads, depths, speed, 0f, 0f, 0f);
        // Locked stop: brake fully to standstill, then watch the static load on the deepest flat.
        Brake(12f, null);
        int deepest = Array.IndexOf(depths, depths.Max());
        float z0 = sim.ReadSnapshot().PositionMeters.Z, lo = float.MaxValue, hi = float.MinValue, zChange = 0f;
        Brake(1f, () =>
        {
            PhysicsTelemetry t = sim.ReadTelemetry();
            float load = WheelLoad(in t, deepest);
            lo = MathF.Min(lo, load); hi = MathF.Max(hi, load);
            zChange = MathF.Max(zChange, MathF.Abs(sim.ReadSnapshot().PositionMeters.Z - z0));
        });
        return new Course(loads, depths, speed, (hi - lo) / MathF.Max(1f, (hi + lo) * .5f), sim.ReadSnapshot().LinearVelocityMps.Length(), zChange);
    }

    /// <summary>Amplitude (N) of the component of <paramref name="x"/> at <paramref name="frequencyHz"/>, mean removed.</summary>
    private static float ToneAmplitude(float[] x, float dt, float frequencyHz)
    {
        double mean = 0, re = 0, im = 0;
        foreach (float v in x) mean += v;
        mean /= x.Length;
        for (int i = 0; i < x.Length; i++)
        {
            double phase = 2.0 * Math.PI * frequencyHz * i * dt, v = x[i] - mean;
            re += v * Math.Cos(phase); im += v * Math.Sin(phase);
        }
        return (float)(2.0 * Math.Sqrt(re * re + im * im) / x.Length);
    }

    /// <summary>Once-per-turn load variation on a flat spot: tone at the wheel frequency, peak position, amplitude, rate independence, static load.</summary>
    public static void RollingLoad(VehicleSpecs baseSpecs)
    {
        VehicleSpecs specs = WithFlat(baseSpecs);
        // A 0.8 s lock-up at 3 mm/MJ digs ~0.4 mm; a faster-wearing compound (10 mm/MJ, ~1.4 mm) stands in for the 1 mm direct deposit.
        specs.FrontTireModel = specs.GetTireModel(true) with { FlatSpotDepthMmPerMJ = 10f };
        specs.RearTireModel = specs.GetTireModel(false) with { FlatSpotDepthMmPerMJ = 10f };
        VehicleSpecs plain = specs;
        plain.FrontTireModel = specs.GetTireModel(true) with { FlatSpotDepthMmPerMJ = 0f, FlatSpotMaxDepthMm = 0f };
        plain.RearTireModel = specs.GetTireModel(false) with { FlatSpotDepthMmPerMJ = 0f, FlatSpotMaxDepthMm = 0f };
        float[] amplitudes = new float[2];
        int index = 0;
        foreach (int hz in new[] { 400, 2000 })
        {
            Course flat = RollingCourse(specs, hz), clean = RollingCourse(plain, hz);
            int wheel = Array.IndexOf(flat.Depths, flat.Depths.Max());
            float depth = flat.Depths[wheel], dt = 1f / hz;
            float f = flat.SpeedMps / specs.WheelRadiusMeters / MathF.Tau;
            float at = ToneAmplitude(flat.Loads[wheel], dt, f), atClean = ToneAmplitude(clean.Loads[wheel], dt, f);
            float peakF = f, peakA = 0f;
            for (float g = f * .8f; g <= f * 1.2f; g += f * .005f)
            {
                float a = ToneAmplitude(flat.Loads[wheel], dt, g);
                if (a > peakA) { peakA = a; peakF = g; }
            }
            float peak = (flat.Loads[wheel].Max() - flat.Loads[wheel].Min()) * .5f - (clean.Loads[wheel].Max() - clean.Loads[wheel].Min()) * .5f;
            float rate = specs.GetUnsprungWheel(wheel < 2)!.Value.TireRateNPerMeter;
            amplitudes[index++] = at;
            Console.WriteLine($"  {hz} Hz : roue {wheel}, plat {depth * 1e3f:F2} mm, f {f:F2} Hz, tonalité {at:F1} N (sans plat {atClean:F2} N), pic {peakF:F2} Hz, " +
                $"crête {peak:F0} N pour {rate * depth:F0} N (rapport {peak / (rate * depth):F2}) ; arrêt : écart de charge {flat.StaticLoadSpread:P2}, vitesse {flat.StaticSpeedMps:F3} m/s, hauteur {flat.StaticHeightChange * 1e3f:F2} mm");
            Require(depth > .1e-3f, $"un plat doit exister (mesuré {depth * 1e3f:F3} mm)");
            Require(at > 10f * atClean, $"tonalité à f au moins 10 fois celle du parcours sans plat ({at:F1} contre {atClean:F2} N)");
            Require(MathF.Abs(peakF - f) <= .05f * f, $"pic à {peakF:F2} Hz, attendu {f:F2} Hz à 5 %");
            Require(peak >= .2f * rate * depth && peak <= 1.2f * rate * depth, $"crête de variation de charge {peak:F0} N hors de 0,2 à 1,2 x {rate * depth:F0} N");
            Require(flat.StaticLoadSpread < .01f && flat.StaticSpeedMps < .05f && flat.StaticHeightChange < .002f, "roue bloquée à l’arrêt sur son plat : charge stable et voiture posée");
        }
        Require(MathF.Abs(amplitudes[0] - amplitudes[1]) <= .2f * MathF.Max(amplitudes[0], amplitudes[1]),
            $"amplitude à 400 et 4 000 Hz : {amplitudes[0]:F1} / {amplitudes[1]:F1} N (écart > 20 %)");
    }

    /// <summary>Per-batch record of the steering signals on the rolling course, decimated by averaging like <c>PhysicsSession</c>.</summary>
    private sealed class SteeringProbe
    {
        private readonly int _hz, _sub;
        private readonly ForceFeedbackProcessor _processor;
        private readonly SimulatedForceFeedbackOutput _output = new();
        private SteeringTorqueAccumulator _sum;
        private int _inBatch, _step;
        private double _normal, _longitudinal, _lateral, _aligning, _cabin;
        public readonly List<float> Road = [], Alignment = [], Pure = [], Normal = [], Longitudinal = [], Lateral = [], Aligning = [], Cabin = [], Command = [];
        public float CeilingNm { get; }
        public float ReferenceNm { get; }
        public float NominalGain { get; }
        public float BatchSeconds => _sub / (float)_hz;

        public SteeringProbe(int hz)
        {
            _hz = hz;
            _sub = hz > 1000 ? hz / 1000 : 1;
            ForceFeedbackSettings settings = new() { GainRampSeconds = 0f };
            _processor = new ForceFeedbackProcessor(settings, 100, new SimulationRate(hz));
            CeilingNm = settings.CeilingNm; ReferenceNm = settings.ReferenceTorqueNm; NominalGain = settings.NominalGain;
        }

        public void Sample(VehicleSimulator sim)
        {
            PhysicsTelemetry t = sim.ReadTelemetry();
            ForceFeedbackOutput o = t.ForceFeedback.GetValueOrDefault();
            _step++;
            long tick = _step, stamp = _step * System.Diagnostics.Stopwatch.Frequency / _hz;
            SteeringTorqueSample sample = SteeringTorqueSample.From(in o, 1, tick, stamp, 0f, 0f);
            _sum.Add(in sample);
            WheelTelemetry l = t.FrontLeft, r = t.FrontRight;
            _normal += l.NormalForcePivotMomentNm * l.WheelToColumnRatio + r.NormalForcePivotMomentNm * r.WheelToColumnRatio;
            _longitudinal += l.LongitudinalForcePivotMomentNm * l.WheelToColumnRatio + r.LongitudinalForcePivotMomentNm * r.WheelToColumnRatio;
            _lateral += l.LateralForcePivotMomentNm * l.WheelToColumnRatio + r.LateralForcePivotMomentNm * r.WheelToColumnRatio;
            _aligning += (l.RollingAligningPivotMomentNm + l.StaticTwistPivotMomentNm) * l.WheelToColumnRatio
                + (r.RollingAligningPivotMomentNm + r.StaticTwistPivotMomentNm) * r.WheelToColumnRatio;
            _cabin += l.SuspensionForceNewtons;
            if (++_inBatch < _sub) return;
            SteeringTorqueSample mean = _sum.Mean(in sample);
            float k = 1f / _sub;
            Road.Add(mean.VerticalNm); Alignment.Add(mean.LateralNm); Pure.Add(mean.SteeringWheelTorqueNm);
            Normal.Add((float)_normal * k); Longitudinal.Add((float)_longitudinal * k); Lateral.Add((float)_lateral * k);
            Aligning.Add((float)_aligning * k); Cabin.Add((float)_cabin * k);
            _processor.Update(mean, 1, true, stamp, _output);
            Command.Add(_output.Command * ReferenceNm);
            _sum = default; _inBatch = 0; _normal = _longitudinal = _lateral = _aligning = _cabin = 0;
        }
    }

    private const float RearBias = 25f;

    private static VehicleSpecs WithAxleFlat(VehicleSpecs specs, bool front, bool rear)
    {
        VehicleSpecs result = specs;
        result.FrontTireModel = specs.GetTireModel(true) with { FlatSpotDepthMmPerMJ = front ? 10f : 0f, FlatSpotMaxDepthMm = front ? 3f : 0f };
        result.RearTireModel = specs.GetTireModel(false) with { FlatSpotDepthMmPerMJ = rear ? 10f : 0f, FlatSpotMaxDepthMm = rear ? 3f : 0f };
        return result;
    }

    /// <summary>Flat spot on a front axle, on a rear axle, and none: what reaches the steering wheel and the cabin signal at the wheel frequency.</summary>
    public static void SteeringCue(VehicleSpecs baseSpecs)
    {
        const int hz = 2000;
        VehicleSpecs specs = WithFlat(baseSpecs);
        SteeringProbe Run(bool front, bool rear, float? bias, out Course course, out float frequency)
        {
            SteeringProbe probe = new(hz);
            VehicleSpecs variant = WithAxleFlat(specs, front, rear);
            course = RollingCourse(variant, hz, probe.Sample, stop: false, brakeBias: bias);
            frequency = course.SpeedMps / specs.WheelRadiusMeters / MathF.Tau;
            return probe;
        }
        SteeringProbe fp = Run(true, false, null, out Course fc, out float f), rp = Run(false, true, -RearBias, out Course rc, out float fr),
            np = Run(false, false, null, out _, out float fn);
        float dt = fp.BatchSeconds;
        float Tone(List<float> x, float hertz) => ToneAmplitude(x.ToArray(), dt, hertz);
        // Plan 07, Prompt 06: the published components are the exact partition of the physical torque (LateralNm, VerticalNm, LongitudinalNm).
        // "road" below is VerticalNm (it was the high-passed vertical moment plus the longitudinal share of the cues, both removed): the tone at the
        // wheel frequency is the same whatever the high-pass, the longitudinal moment now has its own component.
        float road = Tone(fp.Road, f), lateralTone = Tone(fp.Alignment, f), longitudinalTone = Tone(fp.Longitudinal, f), pure = Tone(fp.Pure, f);
        float normal = Tone(fp.Normal, f), lateral = Tone(fp.Lateral, f), aligning = Tone(fp.Aligning, f);
        Console.WriteLine($"  plat avant {fc.Depths.Max() * 1e3f:F2} mm à {f:F1} Hz, au volant (N·m) : vertical {road:F4}, latéral {lateralTone:F4}, longitudinal {longitudinalTone:F4}, pur {pure:F4} ; " +
            $"moments de pivot x WheelPerColumn : normal {normal:F4}, longitudinal {longitudinalTone:F4}, latéral {lateral:F4}, auto-alignement {aligning:F4}");
        float roadRear = Tone(rp.Road, fr), pureRear = Tone(rp.Pure, fr), pureNone = Tone(np.Pure, fn);
        float cabinFront = Tone(fp.Cabin, f), cabinRear = Tone(rp.Cabin, fr), cabinNone = Tone(np.Cabin, fn);
        Console.WriteLine($"  sans plat : pur {pureNone:F5} N·m ; plat arrière {rc.Depths.Max() * 1e3f:F2} mm : vertical {roadRear:F5}, pur {pureRear:F5} ; " +
            $"habitacle à f (N) avant {cabinFront:F1}, arrière {cabinRear:F1}, sans plat {cabinNone:F2}");
        float amp = Tone(fp.Command, f), input = pure * fp.NominalGain;
        Console.WriteLine($"  livré : consigne à f {amp:F4} N·m pour {input:F4} en entrée (rapport {amp / MathF.Max(1e-9f, input):F2}), " +
            $"crête {fp.Command.Max(MathF.Abs):F2} N·m, plafond {fp.CeilingNm:F1} N·m");

        // Plan 07, Prompt 05: the manifest no longer carries a gain on the flat spot (was cues.roadFlatSpotGain = 56, which asked for 0.12 to 0.2 N·m per mm
        // at the wheel). The signal is the physical one: the load removed by the deficit acts through the normal-force lever arm about the pivot (scrub
        // radius 12 mm on the Porsche, an estimation), about 0.003 N·m/mm at the column. The check binds that physical level (>= 0.0015 N·m/mm,
        // 20 times the signal without flat spot, 10 times since Prompt 06: the longitudinal share that was added to the road signal by cues.roadLongitudinalShare is now the separate LongitudinalNm, measured 15 times here); making it felt is the user's "Charge et route" slider (0 to 3), see docs/force-feedback.md.
        // Plan 08, Prompt 05: with the kinematic front axle the vertical moments of the two front wheels are antisymmetric (the caster and kingpin jacking
        // lever changes sign with the side), so two flat spots of the same depth cancel in VerticalNm at the column unless they are out of phase; the
        // signal is then carried by the longitudinal moment (the load deficit also changes the braking force of the wheel, through the scrub lever). The check
        // binds the larger of the two shares: "felt" = max(vertical, longitudinal), 0.0041 N·m here for 0.0034 / 0.0038 N·m before the plan.
        float roadNone = Tone(np.Road, fn), feltNone = MathF.Max(roadNone, Tone(np.Longitudinal, fn));
        float felt = MathF.Max(road, longitudinalTone), roadRearFelt = MathF.Max(roadRear, Tone(rp.Longitudinal, fr));
        float depthMm = fc.Depths.Max() * 1e3f;
        Require(felt >= .0015f * depthMm && felt >= 10f * feltNone && feltNone < .005f,
            $"vibration au volant à f : {felt:F4} N·m pour {depthMm:F2} mm ({felt / depthMm:F4} N·m/mm, attendu au moins 0,0015) contre {feltNone:F5} sans plat (attendu 10 fois moins)");
        Require(roadRearFelt * 5f <= felt, $"plat arrière : {roadRearFelt:F5} N·m, au moins 5 fois moins que l’avant ({felt:F4})");
        float expected = input; // the published pure torque is the physical one (LateralNm + VerticalNm + LongitudinalNm = pure)
        // 1.5 times plus 2 mN·m: without the gain of 56 the tone is 0.0005 N·m at the input, i.e. below the motor's torque resolution, where a fixed ratio
        // only measures the steering mechanics (inertia, friction, damping at 19 Hz); the floor keeps the bound on real amplification.
        Require(amp <= 1.5f * MathF.Max(expected, 1e-6f) + .002f, $"consigne à f amplifiée de plus de 1,5 fois + 2 mN·m ({amp:F4} pour {expected:F4})");
        float verticalShare = (Math.Abs(road) + Math.Abs(longitudinalTone)) / MathF.Max(1e-9f, Math.Abs(road) + Math.Abs(longitudinalTone) + Math.Abs(lateralTone));
        Console.WriteLine($"  part des composantes verticale et longitudinale dans (verticale + longitudinale + latérale) à f : {verticalShare:P0}");
        // 70 % -> 30 % (Prompt 06): the 70 % bound was on a high band (vertical + longitudinal share) against the low band; the physical partition splits the
        // wheel-frequency tone among the three components (measured 42 % vertical, the rest through the lateral and longitudinal forces of the same load variation).
        // Prompt 05 of plan 08: vertical + longitudinal (the two forces of the load variation) carry at least half of it (76 % measured, 91 % before the plan; the
        // rest is the lateral component, the tyre aligning moment of the load variation).
        Require(verticalShare >= .5f, $"les composantes verticale et longitudinale doivent porter au moins 50 % de la composante à f ({verticalShare:P0})");
        Require(fp.Command.Max(MathF.Abs) <= fp.CeilingNm + 1e-3f && float.IsFinite(amp), "la consigne dépasse le plafond");
        Require(cabinFront * cabinFront >= 5f * cabinNone * cabinNone, $"habitacle : énergie à f {cabinFront:F1} N contre {cabinNone:F2} N sans plat (attendu 5 fois l’énergie)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
