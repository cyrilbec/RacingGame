using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Track;
using RacingGame.Session;
using LedState = RacingGame.Host.Presentation.LedState;

namespace RacingGame.Physics.Headless;

/// <summary>Dashboard LED logic, signal path and the systems feeding it (upshift point, pit limiter, fuel, temperatures, delta).</summary>
internal static class DashboardScenarios
{
    private const float Dt = 1f / 400f;

    public static void Logic()
    {
        DashboardLightsConfiguration config = SegmentBarConfig();
        LightsHarness engine = new(config);

        // Thresholds are relative to upshiftRpm, with hysteresis and no flicker around a threshold.
        DashboardSignals s = Running(rpm: 5000f, upshift: 8000f);
        Require(Lit(engine, s, 1d) == 0, "Sous le premier seuil, aucun segment ne doit être allumé.");
        Require(Lit(engine, Running(rpm: 6000f, upshift: 8000f), 1.1d) == 1, "rpm = upshift - 2000 : le premier segment s'allume.");
        Require(Lit(engine, Running(rpm: 6000f, upshift: 9000f), 1.2d) == 0, "Le seuil suit upshiftRpm : 6000 tr/min sous un point à 9000 n'allume rien.");
        Require(Lit(engine, Running(rpm: 7000f, upshift: 8000f), 1.3d) == 3, "rpm = upshift - 1000 : trois segments.");
        int flicker = 0, previous = Lit(engine, Running(rpm: 7000f, upshift: 8000f), 1.4d);
        for (int i = 0; i < 100; i++)
        {
            int lit = Lit(engine, Running(rpm: 7000f + (i % 2 == 0 ? 30f : -30f), upshift: 8000f), 1.5d + i * 0.01);
            if (lit != previous) flicker++;
            previous = lit;
        }
        Require(flicker == 0, "Une oscillation de ±30 tr/min autour d'un seuil ne doit pas faire scintiller le segment (hystérésis 75).");
        Require(Lit(engine, Running(rpm: 6930f, upshift: 8000f), 3d) == 3 && Lit(engine, Running(rpm: 6900f, upshift: 8000f), 3.1d) == 2,
            "Le segment s'éteint sous seuil - hystérésis.");

        // Blinking follows real time, not the number of updates.
        foreach (double step in new[] { 1d / 400, 1d / 144, 1d / 60, 1d / 30 })
        {
            LightsHarness blinker = new(config);
            DashboardSignals limiter = Running(rpm: 9000f, upshift: 9000f);
            limiter.Set(DashboardSignal.RevLimiter, true);
            blinker.Update(in limiter, 0d);
            int edges = 0;
            bool last = false;
            for (double t = 0.5; t < 2.5; t += step)
            {
                bool lit = blinker.Update(in limiter, t)[0].Lit;
                if (lit && !last) edges++;
                last = lit;
            }
            Require(edges is >= 15 and <= 17, $"Clignotement à 8 Hz sur 2 s : {edges} fronts avec un pas de {step * 1000:F1} ms (15 à 17 attendus).");
        }

        // ABS and TC hold, startup test, engine off, unavailable signals.
        DashboardLightsConfiguration indicators = IndicatorConfig();
        LightsHarness lamps = new(indicators);
        DashboardSignals quiet = Running(rpm: 3000f, upshift: 8000f);
        quiet.Set(DashboardSignal.AbsActive, false);
        for (double t = 0; t < 1.2; t += 0.01) lamps.Update(in quiet, t);
        DashboardSignals brief = quiet;
        brief.Set(DashboardSignal.AbsActive, true);
        lamps.Update(in brief, 1.2);
        int absLed = IndexOf(lamps, "abs");
        Require(lamps.Update(in quiet, 1.21)[absLed].Lit && lamps.Update(in quiet, 1.35)[absLed].Lit,
            "Une intervention ABS brève doit rester visible pendant le maintien de 0,2 s.");
        Require(!lamps.Update(in quiet, 1.45)[absLed].Lit, "Le voyant ABS doit s'éteindre une fois le maintien écoulé.");

        LightsHarness testEngine = new(StartupConfig());
        DashboardSignals on = Running(rpm: 1500f, upshift: 8000f);
        ReadOnlySpan<LedState> started = testEngine.Update(in on, 10d);
        Require(started[0].Lit && started[1].Lit && started[2].Lit, "Au démarrage, le test des voyants allume tout.");
        Require(testEngine.Update(in on, 10.3)[0].Lit && !testEngine.Update(in on, 10.69)[0].Lit,
            "Le balayage doit éteindre les LED l'une après l'autre.");
        Require(!AnyLit(testEngine.Update(in on, 11.5)), "Une fois le test fini, seules les LED commandées restent allumées.");
        DashboardSignals off = on;
        off.Set(DashboardSignal.EngineRunning, false);
        Require(!AnyLit(testEngine.Update(in off, 12d)), "Contact coupé : tout est éteint.");
        Require(testEngine.Update(in on, 13d)[0].Lit, "Le test se rejoue au redémarrage du moteur.");

        DashboardSignals none = default;
        Require(!AnyLit(engine.Update(in none, 20d)) && !AnyLit(lamps.Update(in none, 20d)),
            "Des signaux indisponibles doivent laisser les LED éteintes, sans erreur.");

        // Invalid configurations are explicit.
        ExpectInvalid("""{ "elements": [ { "type": "indicator", "signal": "nope", "nodes": ["A"] } ] }""", "unknown signal 'nope'");
        ExpectInvalid("""{ "elements": [ { "type": "gauge", "nodes": ["A"] } ] }""", "unknown element type 'gauge'");
        ExpectInvalid("""{ "elements": [ { "type": "segmentBar", "signal": "rpm", "nodes": ["A","B"], "thresholds": [1] } ] }""", "one value per node");
        ExpectInvalid("""{ "masterSignal": "ignition", "elements": [] }""", "unknown signal 'ignition'");
        ExpectInvalid("""{ "elements": [ { "type": "indicator", "signal": "absActive", "nodes": ["A"], "color": "red" } ] }""", "not a #RRGGBB");
        ExpectInvalid("""{ "elements": [ { "type": "indicator", "signal": "absActive", "nodes": ["A"], "colour": "#fff" } ] }""", "colour");

        // Reusability: another car with a 10-LED linear bar, no delta bar and other lamps, no code involved.
        DashboardLightsConfiguration fictional = VehicleConfigLoader.ParseDashboardLights("""
        {
          "onIntensity": 1.5,
          "elements": [
            { "type": "startupTest", "durationSeconds": 0.5 },
            { "type": "segmentBar", "signal": "rpm",
              "nodes": ["L0","L1","L2","L3","L4","L5","L6","L7","L8","L9"],
              "thresholds": [4000,4500,5000,5500,6000,6400,6800,7200,7600,8000],
              "colors": ["#00FF00","#00FF00","#00FF00","#FFFF00","#FFFF00","#FFFF00","#FF0000","#FF0000","#FF0000","#FF0000"],
              "blinkOffset": 8200, "frequencyHz": 10 },
            { "type": "indicator", "signal": "pitLimiter", "nodes": ["Pit"], "color": "#FFFFFF" },
            { "type": "indicator", "signal": "waterTempC", "compare": "above", "threshold": 105, "nodes": ["Water"], "mode": "blink", "frequencyHz": 4 }
          ]
        }
        """);
        LightsHarness other = new(fictional);
        Require(other.Nodes.Count == 12, $"La config fictive doit exposer 12 LED, pas {other.Nodes.Count}.");
        DashboardSignals bar = default;
        bar.Set(DashboardSignal.EngineRunning, true);
        bar.Set(DashboardSignal.Rpm, 6500f);
        other.Update(in bar, 0d);
        ReadOnlySpan<LedState> fictionalStates = other.Update(in bar, 5d);
        int litCount = 0;
        for (int i = 0; i < 10; i++) litCount += fictionalStates[i].Lit ? 1 : 0;
        Require(litCount == 6 && fictionalStates[3].G > 0.9f && fictionalStates[3].R > 0.9f && fictionalStates[0].R < 0.1f,
            "La barre linéaire fictive doit allumer 6 LED, avec les couleurs de la config.");
        bar.Set(DashboardSignal.PitLimiter, true);
        Require(other.Update(in bar, 5.1)[10].Lit && !other.Update(in bar, 5.2)[11].Lit, "Voyants fictifs : PIT allumé, eau éteinte (signal indisponible).");
        Console.WriteLine("  logique LED : seuils, hystérésis, clignotement 8 Hz indépendant du pas, maintien ABS, test, config fictive");
    }

    public static void Packages(string porschePath)
    {
        VehiclePackageDefinition porsche = VehicleConfigLoader.LoadPackage(porschePath);
        Require(porsche.DashboardLights is { } lights, "La Porsche doit déclarer dashboardLights.");
        LightsHarness engine = new(porsche.DashboardLights!);
        string[] expected = [.. Enumerable.Range(0, 8).Select(i => $"Asset/COCKPIT_HR_185/LEDRPM_{i}_{261 + 2 * i}"),
            "Asset/COCKPIT_HR_185/LED_1_285", "Asset/COCKPIT_HR_185/LED_6_287", "Asset/COCKPIT_HR_185/LED_PIT_289",
            "Asset/COCKPIT_HR_185/LED_3_277", "Asset/COCKPIT_HR_185/LED_0_281", "Asset/COCKPIT_HR_185/LED_5_283",
            "Asset/COCKPIT_HR_185/LED_8_279", "Asset/COCKPIT_HR_185/LED_RACELOGIC_325", "Asset/COCKPIT_HR_185/LED_LIGHTS_208"];
        Require(engine.Nodes.SequenceEqual(expected), "La Porsche doit piloter ses 17 LED dans l'ordre de la carte.");
    }

    /// <summary>Mercedes-AMG GT3 Evo: screen on its model node with the "amg" layout, the lap timer quad, and the 10 shift lights driven by the solver's upshift point.</summary>
    public static void AmgPackage(string amgPath)
    {
        VehiclePackageDefinition amg = VehicleConfigLoader.LoadPackage(amgPath);
        DashboardDisplayConfiguration display = amg.DashboardDisplay ?? throw new InvalidOperationException("L'AMG doit déclarer dashboardDisplay.");
        Require(display.Node == "Asset/Cockpit/Display" && display.Layout == DashboardLayout.Amg &&
                display.EffectivePages.SequenceEqual([DashboardPage.Drive, DashboardPage.Tyres, DashboardPage.Timing]) && display.FirstPage == DashboardPage.Drive,
            "L'écran de l'AMG est Asset/Cockpit/Display, gabarit amg, pages drive, tyres, timing.");
        Require(display.UvSize[1] < 0f && display.UvSize[0] > 0f && display.UvOrigin[0] + display.UvSize[0] <= 1f && display.UvOrigin[1] <= 1f &&
                display.UvOrigin[1] + display.UvSize[1] >= 0f && MathF.Abs(display.WidthPixels / (float)display.HeightPixels - MathF.Abs(display.UvSize[0] / display.UvSize[1])) < 0.02f,
            "Les UV de l'écran de l'AMG restent dans [0, 1] et gardent le rapport d'aspect de l'image.");
        Require(new DashboardDisplayConfiguration { Node = "A", Layout = DashboardLayout.Amg }.EffectivePages.Count == 3,
            "Sans liste de pages, le gabarit amg offre ses trois pages.");
        Require(DashboardLayout.PagesOf(DashboardLayout.Amg)!.All(page => page is "drive" or "tyres" or "timing"), "Pages du gabarit amg : drive, tyres, timing.");
        new DashboardDisplayConfiguration { Node = "A", Layout = DashboardLayout.Amg, Pages = ["tyres", "drive"], FirstPage = "tyres" }.Validate();
        bool refused = false;
        try { new DashboardDisplayConfiguration { Node = "A", Layout = DashboardLayout.Amg, Pages = ["race1"] }.Validate(); }
        catch (InvalidDataException) { refused = true; }
        Require(refused, "Une page d'un autre gabarit est refusée pour amg.");
        DashboardDisplayConfiguration timer = amg.LapTimerDisplay ?? throw new InvalidOperationException("L'AMG doit déclarer lapTimerDisplay.");
        Require(timer.Node == "Asset/Cockpit/LapTimer" && timer.Layout == DashboardLayout.LapTimer && !timer.UvTransposed,
            "Le chrono de l'AMG est le quad Asset/Cockpit/LapTimer, gabarit lapTimer.");

        DashboardLightsConfiguration lightsConfig = amg.DashboardLights ?? throw new InvalidOperationException("L'AMG doit déclarer dashboardLights.");
        LightsHarness engine = new(lightsConfig);
        Require(engine.Nodes.SequenceEqual(Enumerable.Range(0, 10).Select(i => $"Asset/Cockpit/Led_{i:00}")),
            "L'AMG pilote ses 10 LED Led_00 à Led_09, de gauche à droite.");

        VehicleSpecs specs = amg.Physics.ToVehicleSpecs();
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleFrame frame = sim.Step(Dt, new DriverInputs { RequestedGear = 1 });
        Require(frame.Presentation.Dashboard.TryGet(DashboardSignal.UpshiftRpm, out float upshift) && upshift > specs.EngineIdleRpm + 2500f &&
                upshift <= specs.EngineRedlineRpm,
            $"Le point de passage de l'AMG ({upshift:F0} tr/min) doit être au-dessus du ralenti + 2 500 et sous le rupteur ({specs.EngineRedlineRpm:F0}).");
        DashboardSignals first = frame.Presentation.Dashboard;
        engine.Update(in first, 0d);
        // After the startup test: nothing lit at idle, one more LED per threshold, all ten at the upshift point, bar blinking from there on.
        Require(Lit(engine, Running(specs.EngineIdleRpm, upshift), 2d) == 0, "Au ralenti, aucune LED de la barre n'est allumée.");
        int previous = 0;
        for (float rpm = upshift - 2200f; rpm <= upshift + 1f; rpm += 20f)
        {
            int lit = Lit(engine, Running(rpm, upshift), 10d + (rpm - upshift) * 0.001d);
            Require(lit >= previous, $"La barre ne se vide pas en montant en régime ({rpm:F0} tr/min : {lit} LED).");
            previous = lit;
        }
        Require(previous == 10, "Au point de passage, les 10 LED sont allumées.");
        DashboardSignals top = Running(upshift, upshift);
        LedState[] colors = new LedState[10];
        int blinkOn = 0, blinkOff = 0;
        for (double t = 20d; t < 20.5d; t += 0.005d)
        {
            ReadOnlySpan<LedState> now = engine.Update(in top, t);
            if (now[0].Lit && now[9].Lit) { blinkOn++; now.CopyTo(colors); } else blinkOff++;
        }
        Require(blinkOn > 10 && blinkOff > 10, "Au point de passage, la barre clignote (allumée et éteinte).");
        Require(colors[0].G > colors[0].R && colors[5].R > colors[5].G && colors[9].B > colors[9].R,
            "Les LED sont vertes, puis rouges, puis bleues (de gauche à droite).");
        Console.WriteLine($"  AMG : écran amg 3 pages, chrono, 10 LED (point de passage {upshift:F0} tr/min en 1re)");
    }

    /// <summary>Porsche 992 GT3 Cup: the GT3 R screen layout on the mod's Display mesh, and the eight rev LEDs of digital_instruments.ini.</summary>
    public static void CupPackage(string cupPath)
    {
        VehiclePackageDefinition cup = VehicleConfigLoader.LoadPackage(cupPath);
        DashboardDisplayConfiguration display = cup.DashboardDisplay ?? throw new InvalidOperationException("La Cup doit déclarer dashboardDisplay.");
        Require(display.Node == "Asset/COCKPIT_HR/DISPLAY_DATA/Display" && display.Layout == DashboardLayout.Gt3 && !display.UvTransposed,
            "L'écran de la Cup est Asset/COCKPIT_HR/DISPLAY_DATA/Display, gabarit gt3.");
        Require(display.UvOrigin[0] >= 0f && display.UvOrigin[0] + display.UvSize[0] <= 1f &&
                display.UvOrigin[1] + MathF.Min(0f, display.UvSize[1]) >= -1f && display.UvOrigin[1] + MathF.Max(0f, display.UvSize[1]) <= 1f &&
                MathF.Abs(display.WidthPixels / (float)display.HeightPixels - 0.2458f / 0.0935f) < 0.05f,
            "Les UV de l'écran de la Cup couvrent la boîte du maillage et gardent son rapport d'aspect (0,246 x 0,0935 m).");
        Require(cup.DashboardLights is not null, "La Cup doit déclarer dashboardLights.");
        LightsHarness engine = new(cup.DashboardLights!);
        // vehicle.json déclare 16 LED (RPM_LED_0 à RPM_LED_16, sans RPM_LED_6) et 16 seuils de 7 000 à 8 100 tr/min.
        string[] cupLeds = [.. Enumerable.Range(0, 17).Where(i => i != 6).Select(i => $"Asset/COCKPIT_HR/RPM_LED_{i}")];
        Require(engine.Nodes.SequenceEqual(cupLeds),
            "La Cup pilote ses 16 LED RPM_LED_0 à RPM_LED_16 (sans RPM_LED_6) déclarées dans vehicle.json.");
        DashboardSignals first = Running(3000f, 8100f);
        engine.Update(in first, 0d);
        for (double t = 0.01d; t < 1.5d; t += 0.01d) engine.Update(in first, t);
        Require(Lit(engine, Running(3000f, 8100f), 1.6d) == 0, "Au ralenti, aucune LED de la Cup n'est allumée après le test de démarrage.");
        int previous = 0;
        for (float rpm = 6500f; rpm <= 8100f; rpm += 10f)
        {
            int lit = Lit(engine, Running(rpm, 8100f), 2d + (rpm - 6500f) * 0.001d);
            Require(lit >= previous, $"La barre de la Cup ne se vide pas en montant en régime ({rpm:F0} tr/min : {lit} LED).");
            previous = lit;
        }
        Require(Lit(engine, Running(6500f, 8100f), 20d) == 0 && previous == 16, "La barre de la Cup est éteinte sous 7 000 tr/min et allume ses 16 LED à 8 100.");
        Console.WriteLine("  Cup : écran gt3, 16 LED de 7 000 à 8 100 tr/min");
    }

    public static void SignalPath(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleFrame frame = sim.Step(Dt, new DriverInputs { RequestedGear = 1 });
        DashboardSignals signals = frame.Presentation.Dashboard;
        Require(signals.TryGet(DashboardSignal.EngineRunning, out float running) && running > 0.5f &&
                signals.TryGet(DashboardSignal.Rpm, out _) && signals.TryGet(DashboardSignal.UpshiftRpm, out _) &&
                signals.TryGet(DashboardSignal.FuelFraction, out float fraction) && fraction is > 0.49f and < 0.51f &&
                signals.TryGet(DashboardSignal.WaterTempC, out _) && !signals.IsAvailable(DashboardSignal.LapDeltaSeconds),
            "La frame du solveur doit porter ses signaux, et seulement les siens.");
        VehiclePresentationInterpolator interpolator = new();
        PublishedStep step = new(1, 1, Dt, frame, default);
        Require(interpolator.TrySample(1, step, 0.01, out InterpolatedPresentation sampled) &&
                sampled.Vehicle.Presentation.Dashboard.IsAvailable(DashboardSignal.UpshiftRpm),
            "L'interpolateur doit transmettre les signaux du tableau de bord.");
        VehicleSpecs without = specs;
        without.PitLimiter = null; without.Fuel = null; without.EngineThermal = null;
        DashboardSignals bare = Create(without, new FlatTrack(SurfaceType.TarmacDry), 1)
            .Step(Dt, new DriverInputs { RequestedGear = 1 }).Presentation.Dashboard;
        Require(!bare.IsAvailable(DashboardSignal.PitLimiter) && !bare.IsAvailable(DashboardSignal.FuelFraction) &&
                !bare.IsAvailable(DashboardSignal.WaterTempC) && !bare.IsAvailable(DashboardSignal.LowFuel),
            "Sans sections pitLimiter, fuel et engineThermal, ces signaux sont indisponibles.");

        // ABS and TC events outlast the step that produced them.
        VehicleSimulator braking = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs go = new() { RequestedGear = 1, Throttle = 1f };
        for (int i = 0; i < 400 * 6 && braking.ReadSnapshot().LinearVelocityMps.Length() < 24f; i++) braking.Step(Dt, in go);
        DriverInputs stop = new() { RequestedGear = 1, Brake = 1f };
        bool absSeen = false, heldAfterRelease = false;
        for (int i = 0; i < 400 * 3; i++)
        {
            VehicleFrame f = braking.Step(Dt, in stop);
            bool pressureDrop = braking.ReadTelemetry().AbsBrakePressure.X < 0.97f || braking.ReadTelemetry().AbsBrakePressure.Z < 0.97f ||
                braking.ReadTelemetry().AbsBrakePressure.Y < 0.97f || braking.ReadTelemetry().AbsBrakePressure.W < 0.97f;
            f.Presentation.Dashboard.TryGet(DashboardSignal.AbsActive, out float active);
            absSeen |= active > 0.5f;
            heldAfterRelease |= !pressureDrop && active > 0.5f;
        }
        Require(absSeen && heldAfterRelease, "L'ABS doit être signalé et mémorisé au-delà du pas où il intervient.");

        VehicleSimulator launch = Create(specs, new FlatTrack(SurfaceType.TarmacWet), 1);
        bool tcSeen = false;
        for (int i = 0; i < 400 * 3; i++)
        {
            launch.Step(Dt, in go).Presentation.Dashboard.TryGet(DashboardSignal.TcActive, out float tc);
            tcSeen |= tc > 0.5f;
        }
        Require(tcSeen, "Le départ sur sol mouillé doit déclencher le voyant TC.");
        Console.WriteLine("  signaux : chemin solveur → présentation, indisponibilité, mémorisation ABS/TC");
    }

    public static void UpshiftPoint(VehicleSpecs specs)
    {
        float[] points = UpshiftRpmCalculator.Compute(specs.EngineTorqueCurveNm, specs.ForwardGearRatios, specs.EngineIdleRpm,
            specs.EngineLimiter!.Value.SoftRpm);
        float[] ratios = specs.ForwardGearRatios!;
        // A curve that falls early gives a real crossing before the limiter: thrust of both gears must match there.
        EngineTorquePoint[] falling = [new(1000f, 200f), new(4000f, 400f), new(6000f, 400f), new(8000f, 250f), new(9000f, 200f)];
        float[] crossing = UpshiftRpmCalculator.Compute(falling, [3f, 2f, 1.5f], 1000f, 9000f);
        float f1 = EngineTorqueMap.Sample(falling, crossing[0]) * 3f;
        float f2 = EngineTorqueMap.Sample(falling, crossing[0] * 2f / 3f) * 2f;
        Require(crossing[0] is > 6000f and < 8500f && MathF.Abs(f1 - f2) / f1 < 0.02f && crossing[2] == 9000f,
            $"Point de passage d'une courbe décroissante : {crossing[0]:F0} tr/min, poussées {f1:F0}/{f2:F0}.");
        for (int gear = 0; gear < ratios.Length - 1; gear++)
        {
            float rpm = points[gear];
            Require(rpm > specs.EngineIdleRpm && rpm <= specs.EngineLimiter!.Value.SoftRpm,
                $"Point de passage du rapport {gear + 1} hors de la plage du moteur : {rpm:F0} tr/min.");
            float here = EngineTorqueMap.Sample(specs.EngineTorqueCurveNm, rpm) * ratios[gear];
            float next = EngineTorqueMap.Sample(specs.EngineTorqueCurveNm, rpm * ratios[gear + 1] / ratios[gear]) * ratios[gear + 1];
            Require(MathF.Abs(here - next) / here < 0.03f || rpm >= specs.EngineLimiter!.Value.SoftRpm - 1f,
                $"Rapport {gear + 1} : poussées {here:F0} et {next:F0} doivent s'égaler au point de passage {rpm:F0} tr/min.");
            if (gear > 0) Require(points[gear] >= points[gear - 1] - 600f, "Les points de passage ne doivent pas chuter d'un rapport au suivant.");
        }
        Require(points[^1] == specs.EngineLimiter!.Value.SoftRpm, "Le dernier rapport n'a pas de suivant : le point est le rupteur.");
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        sim.Step(Dt, new DriverInputs { RequestedGear = 1 }).Presentation.Dashboard.TryGet(DashboardSignal.UpshiftRpm, out float published);
        Require(MathF.Abs(published - points[0]) < 1f, $"upshiftRpm publié {published:F0} ≠ calculé {points[0]:F0} au rapport 1.");

        VehicleSpecs tuned = specs;
        tuned.Upshift = new UpshiftSpecs { Overrides = new() { ["1"] = 8123f }, MarginRpm = 0f };
        Create(tuned, new FlatTrack(SurfaceType.TarmacDry), 1).Step(Dt, new DriverInputs { RequestedGear = 1 })
            .Presentation.Dashboard.TryGet(DashboardSignal.UpshiftRpm, out float overridden);
        Require(MathF.Abs(overridden - 8123f) < 1f, "La surcharge par rapport doit remplacer le point calculé.");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  points de passage : {string.Join(", ", points.Select(point => point.ToString("F0", CultureInfo.InvariantCulture)))} tr/min"));
    }

    /// <summary>Le signal rainLight suit la commande du feu de pluie, allumé comme éteint.</summary>
    public static void RainLightSignal(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs on = new() { RequestedGear = 1, RainLight = true };
        sim.Step(Dt, in on);
        Require(sim.ReadSnapshot().Dashboard.TryGet(DashboardSignal.RainLight, out float lit) && lit > 0.5f,
            "Le signal rainLight doit être actif quand le feu de pluie est allumé.");
        DriverInputs off = on with { RainLight = false };
        sim.Step(Dt, in off);
        Require(sim.ReadSnapshot().Dashboard.TryGet(DashboardSignal.RainLight, out float dark) && dark < 0.5f,
            "Le signal rainLight doit être éteint quand le feu de pluie est éteint.");
    }

    /// <summary>Seuils de l'état de piste du HUD (Sec w &lt; 0,1 ; Humide w &lt; 0,6 ; Mouillé h &lt; 1 mm ; Détrempé) et tendance sur 2 min.</summary>
    public static void RainHudThresholds()
    {
        const float h0 = 0.00015f;
        RacingGame.Physics.Weather.TrackWaterLevel Level(float h) => RacingGame.Physics.Weather.RainHudStatus.Classify(h, h0);
        Require(Level(0f) == RacingGame.Physics.Weather.TrackWaterLevel.Dry, "0 mm doit être Sec.");
        Require(Level(0.00001f) == RacingGame.Physics.Weather.TrackWaterLevel.Dry, "0,01 mm (w < 0,1) doit être Sec.");
        Require(Level(0.00005f) == RacingGame.Physics.Weather.TrackWaterLevel.Damp, "0,05 mm doit être Humide.");
        Require(Level(0.0003f) == RacingGame.Physics.Weather.TrackWaterLevel.Wet, "0,3 mm (w = 0,86) doit être Mouillé.");
        Require(Level(0.0005f) == RacingGame.Physics.Weather.TrackWaterLevel.Wet, "0,5 mm doit être Mouillé.");
        Require(Level(0.002f) == RacingGame.Physics.Weather.TrackWaterLevel.Soaked, "2 mm doit être Détrempé.");
        Require(Level(float.NaN) == RacingGame.Physics.Weather.TrackWaterLevel.Dry, "Une profondeur non finie doit être Sec.");
        Require(RacingGame.Physics.Weather.RainHudStatus.DepthFromR8(255) is > 0.00499f and < 0.00501f
            && RacingGame.Physics.Weather.RainHudStatus.DepthFromR8(0) == 0f, "R8 : 255 = 5 mm, 0 = sec.");
        var timeline = new RacingGame.Physics.Weather.WeatherTimeline(new RacingGame.Physics.Weather.WeatherKey[] { new(0, 0f, 0f, 15f), new(600, 100f, 1f, 15f) });
        
        Require(RacingGame.Physics.Weather.RainHudStatus.Trend(timeline, 120) == RacingGame.Physics.Weather.RainTrend.Rising, "Intensité croissante : ↗.");
        Require(RacingGame.Physics.Weather.RainHudStatus.Trend(timeline, 900) == RacingGame.Physics.Weather.RainTrend.Steady, "Après la dernière clé : →.");
    }

    public static void PitLimiter(VehicleSpecs specs)
    {
        float limit = specs.PitLimiter!.SpeedLimitKph / 3.6f;
        VehicleSimulator free = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator limited = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs open = new() { RequestedGear = 1, Throttle = 1f };
        DriverInputs held = open with { PitLimiter = true };
        float minLate = float.MaxValue, maxLate = 0f, maxSpeed = 0f;
        for (int i = 0; i < 400 * 18; i++)
        {
            free.Step(Dt, in open);
            limited.Step(Dt, in held);
            float speed = limited.ReadTelemetry().SpeedMps;
            maxSpeed = MathF.Max(maxSpeed, speed);
            if (i > 400 * 10) { minLate = MathF.Min(minLate, speed); maxLate = MathF.Max(maxLate, speed); }
        }
        float freeSpeed = free.ReadTelemetry().SpeedMps;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  limiteur de stand : consigne {limit * 3.6f:F0} km/h, pic {maxSpeed * 3.6f:F1}, stabilisé {minLate * 3.6f:F1}–{maxLate * 3.6f:F1} km/h ; libre {freeSpeed * 3.6f:F0} km/h"));
        Require(freeSpeed > limit + 5f, "Sans limiteur, la voiture doit dépasser nettement la consigne (essai probant).");
        Require(maxSpeed < limit, $"À pleine charge la vitesse doit rester sous la consigne ({maxSpeed * 3.6f:F1} km/h).");
        Require(minLate > limit - 1.2f && maxLate - minLate < 0.25f, "La vitesse doit se stabiliser près de la consigne sans oscillation.");
        Require(limited.ReadSnapshot().Dashboard.TryGet(DashboardSignal.PitLimiter, out float flag) && flag > 0.5f,
            "Le signal pitLimiter doit être actif.");

        // Releasing the limiter hands the power back progressively, with no torque spike.
        float peak = 0f, maxJump = 0f, last = limited.ReadTelemetry().Engine.AppliedCombustionTorqueNm;
        for (int i = 0; i < 400 * 2 && limited.ReadTelemetry().EngineRpm < specs.EngineLimiter!.Value.SoftRpm - 450f; i++)
        {
            limited.Step(Dt, in open);
            float torque = limited.ReadTelemetry().Engine.AppliedCombustionTorqueNm;
            peak = MathF.Max(peak, torque);
            maxJump = MathF.Max(maxJump, MathF.Abs(torque - last));
            last = torque;
        }
        Require(maxJump < 25f && peak <= specs.EngineTorqueCurveNm.Max(point => point.TorqueNm) * (665f / 490f), $"Retour de puissance trop brutal : saut {maxJump:F1} N·m, pic {peak:F0} N·m.");
        Require(limited.ReadTelemetry().PitLimiterThrottleCap > 0.99f, "Le plafond de papillon doit revenir à 1 après la désactivation.");

        // Neutral for a car that does not configure it, or that does not engage it.
        VehicleSpecs bare = specs;
        bare.PitLimiter = null;
        VehicleSimulator a = Create(bare, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator b = Create(bare, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator c = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 6; i++)
        {
            a.Step(Dt, in open);
            b.Step(Dt, in held);
            c.Step(Dt, in open);
        }
        Require(a.ReadSnapshot().PositionMeters == b.ReadSnapshot().PositionMeters &&
                a.ReadSnapshot().PositionMeters == c.ReadSnapshot().PositionMeters,
            "Le limiteur doit être sans effet sans section de config ou sans action du pilote.");

        VehicleSimulator overridden = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        overridden.PitLimitKphOverride = 40f;
        for (int i = 0; i < 400 * 12; i++) overridden.Step(Dt, in held);
        Require(overridden.ReadTelemetry().SpeedMps is > 9.5f and < 40f / 3.6f, "La consigne d'un circuit doit remplacer celle du véhicule.");
    }

    public static void Fuel(VehicleSpecs specs, VehicleConfiguration configuration)
    {
        VehicleSimulator sim = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        DriverInputs full = new() { RequestedGear = 1, Throttle = 1f };
        float start = sim.ReadTelemetry().FuelLevelKg;
        Require(MathF.Abs(start - specs.FuelLoadKg) < 0.001f && MathF.Abs(specs.FuelLoadKg - specs.FuelCapacityKg / 2f) < 0.01f,
            "Le réservoir est à moitié plein par défaut.");
        float previous = start;
        bool monotonic = true;
        for (int i = 0; i < 400 * 20; i++)
        {
            sim.Step(Dt, in full);
            float level = sim.ReadTelemetry().FuelLevelKg;
            monotonic &= level <= previous;
            previous = level;
        }
        float burned = start - previous;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  carburant : {burned * 1000f:F0} g en 20 s à pleine charge"));
        Require(monotonic && burned is > 0.15f and < 1.2f, $"Consommation à pleine charge invraisemblable : {burned:F3} kg en 20 s.");

        VehicleSimulator idle = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 0);
        DriverInputs neutral = new() { RequestedGear = 0 };
        for (int i = 0; i < 400 * 30; i++) idle.Step(Dt, in neutral);
        float idleBurn = specs.FuelLoadKg - idle.ReadTelemetry().FuelLevelKg;
        Require(idleBurn > 30f * specs.Fuel!.IdleFlowGramsPerSecond * 0.001f * 0.9f && idleBurn < burned / 4f,
            $"Au ralenti la consommation doit rester faible mais non nulle : {idleBurn * 1000f:F0} g en 30 s.");

        // No fuel is burned while the throttle is closed above idle, and none once the engine is stopped.
        VehicleSimulator coast = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 5; i++) coast.Step(Dt, in full);
        DriverInputs lift = new() { RequestedGear = 1 };
        float before = coast.ReadTelemetry().FuelLevelKg;
        for (int i = 0; i < 400; i++) coast.Step(Dt, in lift);
        Require(coast.ReadTelemetry().EngineRpm > specs.EngineIdleRpm * 1.25f && before - coast.ReadTelemetry().FuelLevelKg < 1e-6f,
            "Coupure d'injection en décélération : aucune consommation pied levé au-dessus du ralenti.");

        VehicleSpecs low = configuration.ToVehicleSpecs(fuelLoadKg: 5.5f);
        low.Fuel = specs.Fuel with { LowFuelLiters = null, LowFuelKg = 6f };
        VehicleSimulator reserve = Create(low, new FlatTrack(SurfaceType.TarmacDry), 0);
        reserve.Step(Dt, in neutral);
        DashboardSignals signals = reserve.ReadSnapshot().Dashboard;
        Require(signals.TryGet(DashboardSignal.LowFuel, out float lowFlag) && lowFlag > 0.5f &&
                signals.TryGet(DashboardSignal.FuelFraction, out float fraction) && fraction is > 0.05f and < 0.08f,
            "Sous le seuil, lowFuel doit être actif et fuelFraction cohérent.");

        // The mass follows the level: burning fuel lightens the car, while the same car without a fuel section keeps its mass.
        VehicleSpecs without = specs;
        without.Fuel = null;
        VehicleSimulator withFuel = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator withoutFuel = Create(without, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 8; i++)
        {
            withFuel.Step(Dt, in full);
            withoutFuel.Step(Dt, in full);
        }
        float burnedKg = specs.FuelLoadKg - withFuel.ReadTelemetry().FuelLevelKg;
        float expectedMass = specs.MassKg - burnedKg;
        Require(burnedKg > 0.05f && MathF.Abs(withFuel.ReadTelemetry().VehicleMassKg - expectedMass) <= VehicleSimulator.FuelMassUpdateStepKg + 1e-3f &&
                withoutFuel.ReadTelemetry().VehicleMassKg == specs.MassKg,
            "La masse doit suivre le carburant consommé (à un palier près) et rester constante sans section fuel.");
    }

    public static void EngineThermal(VehicleSpecs specs)
    {
        EngineThermalSpecs thermal = specs.EngineThermal!;
        VehicleSimulator idle = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 0);
        DriverInputs neutral = new() { RequestedGear = 0 };
        for (int i = 0; i < 400 * 120; i++) idle.Step(Dt, in neutral);
        PhysicsTelemetry warm = idle.ReadTelemetry();
        Require(warm.WaterTempC is > 78f and < 100f && warm.OilTempC is > 70f and < 120f,
            $"Au ralenti, eau/huile doivent rester dans la plage de service : {warm.WaterTempC:F1} / {warm.OilTempC:F1} °C.");

        VehicleSpecs cold = specs;
        cold.EngineThermal = thermal with { InitialWaterC = 20f, InitialOilC = 20f };
        VehicleSimulator warming = Create(cold, new FlatTrack(SurfaceType.TarmacDry), 0);
        float previous = 20f;
        bool rising = true;
        for (int i = 0; i < 400 * 400; i++)
        {
            warming.Step(Dt, in neutral);
            if (i % 400 == 0)
            {
                float water = warming.ReadTelemetry().WaterTempC;
                rising &= water >= previous - 0.001f;
                previous = water;
            }
        }
        Require(rising && previous > 40f && previous < thermal.ThermostatC + 5f, $"Montée en température au ralenti : {previous:F1} °C après 400 s.");

        // A standing engine under load heats the coolant; air flow takes the heat away.
        VehicleSimulator revving = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 0);
        DriverInputs rev = new() { RequestedGear = 0, Throttle = 0.6f };
        for (int i = 0; i < 400 * 40; i++) revving.Step(Dt, in rev);
        float standing = revving.ReadTelemetry().WaterTempC;
        VehicleSpecs noAir = specs;
        noAir.EngineThermal = thermal with { WaterCoolingAirWPerCPerMps = 0f, OilCoolingAirWPerCPerMps = 0f };
        DriverInputs full = new() { RequestedGear = 1, Throttle = 1f };
        VehicleSimulator withAir = Create(specs, new FlatTrack(SurfaceType.TarmacDry), 1);
        VehicleSimulator withoutAir = Create(noAir, new FlatTrack(SurfaceType.TarmacDry), 1);
        for (int i = 0; i < 400 * 20; i++)
        {
            withAir.Step(Dt, in full);
            withoutAir.Step(Dt, in full);
        }
        float cooled = withAir.ReadTelemetry().WaterTempC, uncooled = withoutAir.ReadTelemetry().WaterTempC;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  thermique : ralenti 120 s {warm.WaterTempC:F1} °C eau / {warm.OilTempC:F1} huile, à l'arrêt en charge 40 s {standing:F1}, 20 s pleine charge {cooled:F1} avec air / {uncooled:F1} sans"));
        Require(standing > warm.WaterTempC + 5f, "L'eau doit chauffer à l'arrêt sous charge.");
        Require(uncooled > cooled + 1f, "L'air de refroidissement doit faire baisser la température en roulant.");
        Require(!AlarmOn(idle), "Pas d'alarme moteur au ralenti dans la plage de service.");

        VehicleSpecs hot = specs;
        hot.EngineThermal = thermal with { InitialWaterC = 118f };
        Require(AlarmOn(Create(hot, new FlatTrack(SurfaceType.TarmacDry), 0)), "Au-dessus du seuil, engineAlarm doit être actif.");
        VehicleSpecs hotOil = specs;
        hotOil.EngineThermal = thermal with { InitialOilC = 150f };
        Require(AlarmOn(Create(hotOil, new FlatTrack(SurfaceType.TarmacDry), 0)), "Une huile trop chaude déclenche aussi l'alarme.");
    }

    public static void LapDelta(StageCourse course)
    {
        StageTiming timing = new(course);
        float start = course.StartStation, finish = course.FinishStation;
        double? Run(float speed, Action<StageStatus>? probe = null)
        {
            Vector3 spawn = course.Road.At(course.SpawnStation).Center;
            timing.Reset(new StageSample(spawn, 0d));
            StageStatus status = default;
            double t = 0d;
            float station = course.SpawnStation;
            while (station < finish + 5f)
            {
                station += speed * 0.01f;
                t += 0.01;
                status = timing.Advance(new StageSample(course.Road.At(station).Center, t));
                if (status.IsRunning) probe?.Invoke(status);
            }
            return status.IsFinished ? status.ElapsedSeconds : null;
        }

        int deltas = 0;
        double? first = Run(20f, status => deltas += status.DeltaSeconds.HasValue ? 1 : 0);
        Require(first.HasValue && deltas == 0, "Sans référence, le delta est indisponible.");
        double midDelta = double.NaN, lastDelta = double.NaN, midProgress = 0d;
        double? slower = Run(18f, status =>
        {
            if (status.DeltaSeconds is { } d && status.Progress is > 0.49f and < 0.52f) { midDelta = d; midProgress = status.Progress; }
            if (status.DeltaSeconds is { } e) lastDelta = e;
        });
        double length = finish - start;
        double expectedMid = length * midProgress * (1d / 18 - 1d / 20);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  delta chrono : {first:F2} s de référence, mi-parcours {midDelta:F2} s (attendu {expectedMid:F2}), fin {lastDelta:F2} s"));
        Require(slower > first && MathF.Abs((float)(midDelta - expectedMid)) < 0.25f && lastDelta > midDelta,
            "Plus lent que la référence : le delta doit être positif et croître comme prévu.");
        double faster = -1;
        double earlyDelta = double.NaN;
        faster = Run(25f, status => { if (status.DeltaSeconds is { } d && status.Progress is > 0.2f and < 0.23f) earlyDelta = d; }) ?? -1;
        Require(faster > 0 && faster < first && earlyDelta < -0.2,
            "Une course plus rapide que la meilleure doit donner un delta négatif (la référence reste la meilleure de la session, pas la précédente).");
        double slowerThanBest = double.NaN;
        Run(22f, status => { if (status.DeltaSeconds is { } d && status.Progress is > 0.79f and < 0.82f) slowerThanBest = d; });
        Require(slowerThanBest > 0.2, "Après une meilleure course, la référence passe à celle-ci.");
    }

    // Helpers -----------------------------------------------------------------------------------------------

    private static bool AlarmOn(VehicleSimulator sim)
    {
        sim.Step(Dt, new DriverInputs());
        return sim.ReadSnapshot().Dashboard.TryGet(DashboardSignal.EngineAlarm, out float flag) && flag > 0.5f;
    }

    private static DashboardLightsConfiguration SegmentBarConfig() => VehicleConfigLoader.ParseDashboardLights("""
    { "elements": [ { "type": "segmentBar", "signal": "rpm", "relativeTo": "upshiftRpm",
        "nodes": ["N0","N1","N2","N3"], "thresholds": [-2000,-1500,-1000,-500],
        "hysteresis": 75, "blinkSignal": "revLimiter", "frequencyHz": 8 } ] }
    """);

    private static DashboardLightsConfiguration IndicatorConfig() => VehicleConfigLoader.ParseDashboardLights("""
    { "elements": [ { "type": "indicator", "signal": "absActive", "nodes": ["abs"], "minHoldSeconds": 0.2 },
                    { "type": "indicator", "signal": "tcActive", "nodes": ["tc"], "minHoldSeconds": 0.2 } ] }
    """);

    private static DashboardLightsConfiguration StartupConfig() => VehicleConfigLoader.ParseDashboardLights("""
    { "elements": [ { "type": "startupTest", "durationSeconds": 0.8 },
                    { "type": "indicator", "signal": "absActive", "nodes": ["a"] },
                    { "type": "indicator", "signal": "tcActive", "nodes": ["b"] },
                    { "type": "indicator", "signal": "lowFuel", "nodes": ["c"] } ] }
    """);

    private static DashboardSignals Running(float rpm, float upshift)
    {
        DashboardSignals signals = default;
        signals.Set(DashboardSignal.EngineRunning, true);
        signals.Set(DashboardSignal.Rpm, rpm);
        signals.Set(DashboardSignal.UpshiftRpm, upshift);
        return signals;
    }

    private static int Lit(LightsHarness engine, DashboardSignals signals, double time)
    {
        ReadOnlySpan<LedState> states = engine.Update(in signals, time);
        int count = 0;
        foreach (LedState state in states) count += state.Lit ? 1 : 0;
        return count;
    }

    private static bool AnyLit(ReadOnlySpan<LedState> states)
    {
        foreach (LedState state in states)
            if (state.Lit) return true;
        return false;
    }

    private static int IndexOf(LightsHarness engine, string node)
    {
        for (int i = 0; i < engine.Nodes.Count; i++)
            if (engine.Nodes[i] == node) return i;
        throw new InvalidOperationException($"LED {node} absente.");
    }

    private static void ExpectInvalid(string json, string fragment)
    {
        try
        {
            VehicleConfigLoader.ParseDashboardLights(json);
        }
        catch (Exception exception) when (exception is InvalidDataException or System.Text.Json.JsonException)
        {
            Require(exception.Message.Contains(fragment, StringComparison.Ordinal),
                $"Message de config invalide peu clair : « {exception.Message} » (attendu : {fragment}).");
            return;
        }
        throw new InvalidOperationException($"La config invalide aurait dû être refusée ({fragment}).");
    }

    private static VehicleSimulator Create(VehicleSpecs specs, ITrackQuery track, int gear)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, track));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, gear));
        return sim;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Moteur des voyants de l'hôte (plan 22, prompt 16) alimenté par les signaux de <c>Physics</c> et la configuration lue du manifeste.</summary>
    private sealed class LightsHarness
    {
        private readonly RacingGame.Host.Presentation.DashboardLightsEngine _engine;
        private readonly float[] _values = new float[DashboardSignal.Count];

        public LightsHarness(DashboardLightsConfiguration configuration) =>
            _engine = new(RacingGame.Host.Presentation.DashboardLightsConversion.From(configuration)!);

        public IReadOnlyList<string> Nodes => _engine.Nodes;

        public ReadOnlySpan<LedState> Update(scoped in DashboardSignals signals, double timeSeconds)
        {
            ulong mask = 0;
            for (int i = 0; i < DashboardSignal.Count; i++)
                if (signals.TryGet(i, out float value)) { _values[i] = value; mask |= 1UL << i; }
            return _engine.Update(_values, mask, timeSeconds);
        }
    }
}
