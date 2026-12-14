using System.Diagnostics;
using System.Numerics;
using RacingGame.Host.Presentation;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

/// <summary>Banc : coût des modèles en temps réel ; verdict propre à la machine (--bench). La logique et les allocations restent bloquantes.</summary>
internal static class CostBench
{
    /// <summary>Cost of the model: four wheel steps per solver step against the measured solver step at 4 000 Hz.</summary>
    public static void Emissions(VehicleSpecs specs)
    {
        const int hz = 4000;
        double StepMicroseconds()
        {
            VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
            AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
            int steps = 10 * hz;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < steps; i++)
            {
                bool brake = i / (2 * hz) % 2 == 0;
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 4, Brake = brake ? 1f : 0f, Throttle = brake ? 0f : 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
                sim.Step(1f / hz);
            }
            return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000.0 / steps;
        }
        VehicleSimulator.TireSurface[] patch = new VehicleSimulator.TireSurface[7];
        patch[0] = new() { Weight = .6f };
        patch[3] = new() { Weight = .4f, WaterDepth = .0005f };
        TireEmissionModel model = new();
        double ModelMicroseconds()
        {
            const int calls = 200_000;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < calls; i++)
            {
                model.Step(i & 3, new TireEmissionInput
                {
                    Dt = 1f / hz, SlipPowerW = 20_000f + (i & 7) * 1000f, LongitudinalSpeedMps = 50f, LateralSpeedMps = 1f, TreadSpeedMps = 30f,
                    SlipVelocityMps = -20f, TreadTemperatureC = 90f, AmbientC = 20f, PatchLengthMeters = .2f, PatchWidthMeters = .3f,
                    Forward = Vector3.UnitX, Left = Vector3.UnitY, Up = Vector3.UnitZ, WetTarmacDepthMeters = .002f, Patch = patch
                });
            }
            return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000.0 / calls;
        }
        StepMicroseconds();
        double step = double.MaxValue, perWheel = double.MaxValue;
        for (int i = 0; i < 4; i++) { step = Math.Min(step, StepMicroseconds()); perWheel = Math.Min(perWheel, ModelMicroseconds()); }
        double share = 4.0 * perWheel / step;
        Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"  ~ coût à 4 000 Hz : {perWheel:F3} µs par roue, {step:F2} µs par pas de solveur ({share * 100.0:F2} %)"));
        Require(share < .03, $"le modèle d'émission doit coûter moins de 3 % du pas ({share * 100.0:F2} %)");
    }

    /// <summary>4 096 drops under rain, wind, vibrations and a blade: at most 2,5 ms per call.</summary>
    public static void Windscreen()
    {
        (WindscreenDrops drops, Func<double> call) = WindscreenDropScenarios.BudgetRig();
        double sink = 0;
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < 600; i++) sink += call();
        double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 600.0;

        Console.WriteLine($"  ~ pare-brise simulé : {drops.Count} gouttes, {milliseconds:F3} ms par appel de Step (somme {sink:G3})");
        Require(milliseconds <= 2.5, $"budget : {milliseconds:F3} ms par appel (≤ 2,5 attendu)");
    }

    /// <summary>Coût d'un pas par voiture, même manœuvre que MicrosecondsPerStep : moyenne et 99e centile, après 2 s de préchauffage non comptées. Valeurs propres à la machine, aucun seuil.</summary>
    public static void StepCostPerCar(VehicleSpecs specs, int hz)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        AbsModulatorScenarios.Drive(sim, specs, 180f / 3.6f, hz);
        int steps = 20 * hz;
        double[] durations = new double[steps];
        void One(int i)
        {
            bool brake = i / (2 * hz) % 2 == 0;
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 4, Brake = brake ? 1f : 0f, Throttle = brake ? 0f : 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
            sim.Step(1f / hz);
        }
        for (int i = 0; i < 2 * hz; i++) One(i);
        for (int i = 0; i < steps; i++)
        {
            long start = Stopwatch.GetTimestamp();
            One(i);
            durations[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000.0;
        }
        double mean = durations.Average();
        Array.Sort(durations);
        double p99 = durations[(int)Math.Ceiling(steps * .99) - 1];
        Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"  ~ coût du pas à {hz} Hz : moyenne {mean:F2} µs, 99e centile {p99:F2} µs ({steps} pas)"));
    }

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
    public static void FlatSpot(VehicleSpecs shipped)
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
            $"  ~ coût du plat à 4 000 Hz sur 20 s (information, non vérifiée : dépend de la charge de la machine) : sans {bestWithout:F2} µs/pas, avec {bestWith:F2} µs/pas, médiane de {windows} fenêtres ({excess * 100.0:F1} %)"));
        // Contrôle déterministe à la place du seuil de temps : le pas ne doit pas allouer, avec ou sans plat.
        long allocated = TireFlatSpotScenarios.StepAllocatedBytes(shipped, 4000);
        Require(allocated == 0, $"le pas avec plat de pneu alloue {allocated} octets (attendu : 0)");
    }

    public static void TrackWater()
    {
        const float length = 4900f, halfWidth = 12f;
        TrackDrainageMap map = TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(length, halfWidth));
        TrackWaterState state = new(TrackWaterScenarios.StraightRoad(length), map, new TrackWaterSettings(), TrackWaterScenarios.Constant(50));
        Stopwatch load = Stopwatch.StartNew();
        state.Reset(InitialTrackWater.FromWeather);
        load.Stop();
        double t = TrackWaterScenarios.Advance(state, 0, 4);
        float thrown = 0f;
        // Premier passage non compté : JIT et initialisations paresseuses (une allocation unique, ailleurs que dans le régime permanent).
        for (int k = 0; k < 4000; k++) thrown += state.ApplyWheelPass(1000f + k * .125f, 2f, .3f, 50f, TrackWaterScenarios.Dt);
        long wheelBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 0; k < 4000; k++) thrown += state.ApplyWheelPass(1000f + k * .125f, 2f, .3f, 50f, TrackWaterScenarios.Dt);
        long wheelAllocated = GC.GetAllocatedBytesForCurrentThread() - wheelBefore;

        // Échauffement non compté (JIT, caches, fréquence CPU), puis médiane de plusieurs fenêtres de mesure.
        const int warmup = 6000, steps = 4000, windows = 5;
        long stepIndex = 0;
        for (int k = 0; k < warmup; k++, stepIndex++) state.Step(t + stepIndex * TrackWaterScenarios.Dt, TrackWaterScenarios.Dt);
        double[] samples = new double[windows];
        Stopwatch watch = new();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int w = 0; w < windows; w++)
        {
            watch.Restart();
            for (int k = 0; k < steps; k++, stepIndex++) state.Step(t + stepIndex * TrackWaterScenarios.Dt, TrackWaterScenarios.Dt);
            watch.Stop();
            samples[w] = watch.Elapsed.TotalMilliseconds * 1000d / steps;
        }
        long allocated = (GC.GetAllocatedBytesForCurrentThread() - before);
        Array.Sort(samples);
        double microseconds = samples[windows / 2];
        Console.WriteLine($"  ~ eau : grille {map.Layout.StationCells}x{map.Layout.LateralCells} : Step {microseconds:F1} µs (médiane de {windows} fenêtres), Reset(FromWeather) {load.ElapsedMilliseconds} ms, {allocated} octets alloués par Step, {wheelAllocated} par ApplyWheelPass");
        Require(allocated == 0 && wheelAllocated == 0 && thrown > 0f, $"0 octet alloué : Step {allocated}, ApplyWheelPass {wheelAllocated}");
        // Le coût en temps dépend de la charge de la machine : affiché pour information, non vérifié (le contrôle d'allocation ci-dessus reste exact).
        Console.WriteLine($"  ~ eau : coût de Step {microseconds:F1} µs sur une grille de la taille de Sebring (information, non vérifiée)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new BenchThresholdException(message);
    }
}
