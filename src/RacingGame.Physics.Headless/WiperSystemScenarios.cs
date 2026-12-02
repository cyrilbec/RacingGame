using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Wiper system: motor, linkage, friction and the motor data for the sound. The glass frame of the test blades is the body
/// frame (identity rotation): glass +Y is the body's left. Everything is stepped at a fixed rate with reproducible inputs.
/// </summary>
internal static class WiperSystemScenarios
{
    private static readonly Vector3 Level = new(0f, 8.7f, 0f);
    private static readonly Vector3 NoAir = Vector3.Zero;

    private static WiperSpecs OneBlade(float preload = 9f) => new() { Blades = [new WiperBladeSpecs { PreloadNewtons = preload }] };

    private static WiperSpecs TwoBlades(float phase2) => new()
    {
        Blades = [new WiperBladeSpecs(), new WiperBladeSpecs { PhaseRad = phase2 }]
    };

    /// <summary>Runs a steady mode and returns the duration of the second full cycle (between wraps of the crank).</summary>
    private static double CycleSeconds(WiperSystem system, int hz, WiperMode mode, Vector3 air)
    {
        float dt = 1f / hz;
        int wraps = 0;
        double first = 0d, last = 0d, time = 0d;
        float previous = 0f;
        for (int i = 0; i < hz * 8 && wraps < 3; i++)
        {
            system.Step(dt, mode, false, air, Level);
            time += dt;
            if (system.CrankAngleRad < previous)
            {
                wraps++;
                if (wraps == 2) first = time;
                if (wraps == 3) last = time;
            }
            previous = system.CrankAngleRad;
        }
        Require(wraps == 3, "le moteur doit accomplir trois cycles en 8 s");
        return last - first;
    }

    public static void MotorAndLinkage()
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            double low = CycleSeconds(new WiperSystem(OneBlade()), hz, WiperMode.Low, NoAir);
            double high = CycleSeconds(new WiperSystem(OneBlade()), hz, WiperMode.High, NoAir);
            Require(Math.Abs(low - 60d / 45d) / (60d / 45d) <= .02, $"cycle Low à {hz} Hz : {low:F4} s au lieu de {60d / 45d:F4} s");
            Require(Math.Abs(high - 60d / 65d) / (60d / 65d) <= .02, $"cycle High à {hz} Hz : {high:F4} s au lieu de {60d / 65d:F4} s");
        }

        // A heavier load (1.6 times the preload on a motor calibrated for the nominal one) slows the cycle.
        WiperSpecs nominal = OneBlade();
        double heavy = CycleSeconds(new WiperSystem(OneBlade(14.4f), nominal), 400, WiperMode.Low, NoAir);
        Require(heavy > 60d / 45d * 1.05, $"un frottement ×1,6 doit ralentir le cycle ({heavy:F3} s)");
        // A blade lifted off the glass carries no friction: the motor runs at its no-load speed, faster than the nominal one.
        WiperSystem lifted = new(Unsprung(), OneBlade());
        double fast = CycleSeconds(lifted, 400, WiperMode.Low, new Vector3(0f, 0f, 60f));
        Require(fast < 60d / 45d * .95, $"un balai qui décolle doit accélérer le cycle ({fast:F3} s)");

        // Amplitude reached and not exceeded; park angle exactly zero.
        WiperSystem amplitude = new(OneBlade());
        float peak = 0f, low0 = 1f;
        for (int i = 0; i < 400 * 5; i++)
        {
            amplitude.Step(1f / 400f, WiperMode.High, false, NoAir, Level);
            peak = MathF.Max(peak, amplitude.Blade(0).DriveAngleRad);
            low0 = MathF.Min(low0, amplitude.Blade(0).DriveAngleRad);
        }
        float sweep = OneBlade().Blades[0].SweepAngleRad;
        Require(peak <= sweep + 1e-5f && peak >= sweep * .999f && low0 >= -1e-5f, $"amplitude {peak:F4} rad pour {sweep:F4}");

        // Intermittent: one cycle, then a pause at rest of the configured length.
        WiperSystem intermittent = new(OneBlade());
        double parkedAt = -1d, restartedAt = -1d;
        int starts = 0, parks = 0;
        for (int i = 0; i < 400 * 12; i++)
        {
            intermittent.Step(1f / 400f, WiperMode.Intermittent, false, NoAir, Level);
            double t = (i + 1) / 400d;
            if ((intermittent.Events & WiperEvents.Park) != 0) { parks++; if (parkedAt < 0d) parkedAt = t; }
            if ((intermittent.Events & WiperEvents.Start) != 0) { starts++; if (starts == 2) restartedAt = t; }
        }
        Require(parks >= 2 && starts >= 2, $"l’intermittent doit enchaîner les cycles (démarrages {starts}, arrêts {parks})");
        Require(Math.Abs(restartedAt - parkedAt - 4d) < .02, $"pause intermittente {restartedAt - parkedAt:F3} s au lieu de 4 s");

        // A single sweep from Off: one cycle, then rest; a second pulse while running does nothing.
        WiperSystem single = new(OneBlade());
        starts = parks = 0;
        for (int i = 0; i < 400 * 6; i++)
        {
            single.Step(1f / 400f, WiperMode.Off, i == 0 || i == 100, NoAir, Level);
            if ((single.Events & WiperEvents.Start) != 0) starts++;
            if ((single.Events & WiperEvents.Park) != 0) parks++;
        }
        Require(starts == 1 && parks == 1 && single.IsParked && single.Blade(0).DriveAngleRad == 0f,
            $"un balayage depuis Off : démarrages {starts}, arrêts {parks}, repos {single.IsParked}");

        // Off in the middle of a cycle: the motor runs on to the park position, brakes, stops; no jump of the angle.
        WiperSystem parking = new(OneBlade());
        float maxJump = 0f, lastAngle = 0f;
        int parkEvents = 0;
        for (int i = 0; i < 400 * 6; i++)
        {
            WiperMode mode = i < 200 ? WiperMode.High : WiperMode.Off;
            parking.Step(1f / 400f, mode, false, NoAir, Level);
            maxJump = MathF.Max(maxJump, MathF.Abs(parking.Blade(0).DriveAngleRad - lastAngle));
            lastAngle = parking.Blade(0).DriveAngleRad;
            if ((parking.Events & WiperEvents.Park) != 0) parkEvents++;
        }
        float maxStep = sweep * .5f * parking.NoLoadCrankSpeed(true) / 400f;
        Require(maxJump <= maxStep * 1.05f, $"saut d’angle par pas {maxJump:F5} rad (borne {maxStep:F5})");
        Require(parkEvents == 1 && parking.IsParked && parking.CrankSpeedRadPerSec == 0f && parking.Blade(0).DriveAngleRad == 0f,
            "Off en cours de cycle : retour au parking puis arrêt");

        // Speed change mid-cycle: the angle stays continuous.
        WiperSystem shifting = new(OneBlade());
        maxJump = 0f; lastAngle = 0f;
        for (int i = 0; i < 400 * 4; i++)
        {
            shifting.Step(1f / 400f, i < 700 ? WiperMode.Low : WiperMode.High, false, NoAir, Level);
            maxJump = MathF.Max(maxJump, MathF.Abs(shifting.Blade(0).DriveAngleRad - lastAngle));
            lastAngle = shifting.Blade(0).DriveAngleRad;
        }
        Require(maxJump <= maxStep * 1.05f, $"changement de vitesse : saut d’angle {maxJump:F5} rad");

        // Two blades in opposition: angles add up to the sweep, the crank carries the sum of their torques.
        WiperSystem pair = new(TwoBlades(MathF.PI));
        float worstSum = 0f, worstTorque = 0f, torquePeak = 0f;
        for (int i = 0; i < 400 * 4; i++)
        {
            pair.Step(1f / 400f, WiperMode.Low, false, NoAir, Level);
            worstSum = MathF.Max(worstSum, MathF.Abs(pair.Blade(0).DriveAngleRad + pair.Blade(1).DriveAngleRad - sweep));
            worstTorque = MathF.Max(worstTorque, MathF.Abs(pair.LoadTorqueNm - pair.Blade(0).CrankTorqueNm - pair.Blade(1).CrankTorqueNm));
            torquePeak = MathF.Max(torquePeak, pair.LoadTorqueNm);
        }
        Require(worstSum < 1e-4f, $"deux balais opposés : somme des angles {worstSum:E2} d’écart");
        Require(worstTorque < 1e-5f && torquePeak > 0f, "les couples des balais doivent être sommés au vilebrequin");
        WiperSystem tandem = new(TwoBlades(0f));
        for (int i = 0; i < 400 * 4; i++) tandem.Step(1f / 400f, WiperMode.Low, false, NoAir, Level);
        Require(MathF.Abs(tandem.Blade(0).DriveAngleRad - tandem.Blade(1).DriveAngleRad) < 1e-5f, "deux balais en tandem : mêmes angles");
        Require(new WiperSystem(WithBlades(4)).BladeCount == 4, "quatre balais admis");
        try { _ = new WiperSystem(WithBlades(5)); throw new InvalidOperationException("cinq balais doivent être refusés"); }
        catch (ArgumentException) { }

        // Mode Off at rest is the passive wiper: same yaw and lift as WiperDynamics fed with the same inputs.
        WiperSystem passive = new(OneBlade());
        WiperDynamics reference = new(new WiperSettings());
        Vector3 air = new(-4f, 0f, 70f);
        for (int i = 0; i < 400 * 3; i++)
        {
            passive.Step(1f / 400f, WiperMode.Off, false, air, Level);
            reference.Step(1f / 400f, air, Level);
        }
        Require(passive.IsParked && passive.Blade(0).DriveAngleRad == 0f && passive.Blade(0).YawRad == reference.YawRad &&
                passive.Blade(0).LiftRad == reference.LiftRad, "Off au repos : mouvement passif inchangé");
    }

    /// <summary>One blade whose spring is too weak to hold it at 216 km/h: the way to run the motor without any friction.</summary>
    private static WiperSpecs Unsprung() => OneBlade() with { Dynamics = new WiperSettings { SpringPreloadRadPerSec2 = 20f } };

    private static WiperSpecs WithBlades(int count) => new() { Blades = [.. Enumerable.Range(0, count).Select(_ => new WiperBladeSpecs())] };

    public static void Friction()
    {
        // At rest: no excitation.
        WiperSystem rest = new(OneBlade());
        float excitation = 0f;
        for (int i = 0; i < 400 * 3; i++)
        {
            rest.Step(1f / 400f, WiperMode.Off, false, NoAir, Level);
            excitation += rest.Blade(0).SlipSpeedMps + rest.Blade(0).StickSlip01 + rest.Blade(0).CrankTorqueNm;
        }
        Require(excitation == 0f && rest.Events == WiperEvents.None, "à l’arrêt au repos : aucune excitation");

        // Sliding speed grows with the speed of the motor; stick-slip peaks at the reversals, not mid-stroke.
        float lowPeak = PeakSlip(WiperMode.Low), highPeak = PeakSlip(WiperMode.High);
        Require(highPeak > lowPeak * 1.2f && lowPeak > 0.1f, $"vitesse de glissement : Low {lowPeak:F3}, High {highPeak:F3} m/s");
        WiperSystem cycle = new(OneBlade());
        float atReversal = 0f, midStroke = 1f;
        for (int i = 0; i < 400 * 6; i++)
        {
            cycle.Step(1f / 400f, WiperMode.Low, false, NoAir, Level);
            float phi = cycle.CrankAngleRad;
            if (MathF.Abs(phi - MathF.PI) < .02f) atReversal = MathF.Max(atReversal, cycle.Blade(0).StickSlip01);
            if (MathF.Abs(phi - MathF.PI / 2f) < .1f || MathF.Abs(phi - 3f * MathF.PI / 2f) < .1f) midStroke = MathF.Min(midStroke, cycle.Blade(0).StickSlip01);
        }
        Require(atReversal > .5f && midStroke == 0f, $"adhérence-glissement : {atReversal:F2} aux inversions, {midStroke:F2} à mi-course");

        // The blade stays on the glass at any speed: the aerodynamic lift only lightens its friction.
        WiperSystem slow = new(OneBlade()), fast = new(OneBlade());
        float slowForce = 0f, fastForce = float.MaxValue, fastLift = 0f;
        for (int i = 0; i < 400 * 4; i++)
        {
            slow.Step(1f / 400f, WiperMode.Low, false, new Vector3(0f, 0f, 10f), Level);
            fast.Step(1f / 400f, WiperMode.Low, false, new Vector3(0f, 0f, 70f), Level);
            slowForce = MathF.Max(slowForce, slow.Blade(0).NormalForceNewtons);
            if (i > 400) fastForce = MathF.Min(fastForce, fast.Blade(0).NormalForceNewtons);
            fastLift = MathF.Max(fastLift, fast.Blade(0).LiftRad);
        }
        Require(slowForce > 8f, $"à 36 km/h le balai doit appuyer sur la vitre ({slowForce:F2} N)");
        Require(fastLift == 0f && fastForce > 5f && fastForce < slowForce,
            $"à 252 km/h le balai reste sur la vitre, allégé : levée {fastLift:F3} rad, force {fastForce:F2} N");

        // Independent blades: the second one sits upside down in the same acceleration and is pressed less.
        WiperSpecs mixed = new()
        {
            Blades = [new WiperBladeSpecs(), new WiperBladeSpecs { GlassFromBody = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) }]
        };
        WiperSystem pair = new(mixed);
        for (int i = 0; i < 400; i++) pair.Step(1f / 400f, WiperMode.Low, false, NoAir, Level);
        Require(pair.Blade(0).NormalForceNewtons == 9f && pair.Blade(1).NormalForceNewtons is > 1f and < 8.9f,
            $"frottement indépendant par balai : {pair.Blade(0).NormalForceNewtons:F2} N et {pair.Blade(1).NormalForceNewtons:F2} N");

        // No allocation per step, with several blades.
        WiperSystem four = new(WithBlades(4));
        for (int i = 0; i < 2000; i++) four.Step(1f / 400f, WiperMode.High, false, new Vector3(1f, 0f, 30f), Level);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20000; i++)
        {
            four.Step(1f / 400f, (i / 3000) % 2 == 0 ? WiperMode.High : WiperMode.Off, i % 5000 == 0, new Vector3(1f, 0f, 30f), Level);
            _ = four.Presentation();
        }
        Require(GC.GetAllocatedBytesForCurrentThread() - before == 0, "aucune allocation par pas");
    }

    private static float PeakSlip(WiperMode mode)
    {
        WiperSystem system = new(OneBlade());
        float peak = 0f;
        for (int i = 0; i < 400 * 4; i++)
        {
            system.Step(1f / 400f, mode, false, NoAir, Level);
            peak = MathF.Max(peak, system.Blade(0).SlipSpeedMps);
        }
        return peak;
    }

    public static void MotorData()
    {
        // Rotor speed and current follow the load; the unloaded high speed is the declared rotor speed.
        WiperSystem loaded = new(OneBlade()), free = new(Unsprung(), OneBlade()), heavy = new(OneBlade(14.4f), OneBlade());
        float rpmLoaded = 0f, rpmFree = 0f, rpmHeavy = 0f, ampsLoaded = 0f, ampsHeavy = 0f, ampsFree = float.MaxValue;
        for (int i = 0; i < 400 * 4; i++)
        {
            loaded.Step(1f / 400f, WiperMode.High, false, NoAir, Level);
            free.Step(1f / 400f, WiperMode.High, false, new Vector3(0f, 0f, 70f), Level);
            heavy.Step(1f / 400f, WiperMode.High, false, NoAir, Level);
            if (i > 400)
            {
                rpmLoaded = MathF.Max(rpmLoaded, loaded.RotorRpm); rpmFree = MathF.Max(rpmFree, free.RotorRpm); rpmHeavy = MathF.Max(rpmHeavy, heavy.RotorRpm);
                ampsLoaded = MathF.Max(ampsLoaded, loaded.CurrentAmps); ampsHeavy = MathF.Max(ampsHeavy, heavy.CurrentAmps);
                ampsFree = MathF.Min(ampsFree, free.CurrentAmps);
            }
        }
        Require(MathF.Abs(rpmFree - 3000f) < 30f, $"rotor à vide en High : {rpmFree:F0} tr/min au lieu de 3000");
        Require(rpmLoaded < rpmFree && ampsLoaded > ampsFree, $"sous charge le rotor ralentit ({rpmLoaded:F0} < {rpmFree:F0}) et le courant monte ({ampsLoaded:F1} > {ampsFree:F1} A)");
        Require(ampsHeavy > ampsLoaded, $"un frottement ×1,6 tire plus de courant ({ampsHeavy:F1} > {ampsLoaded:F1} A)");

        // One park event per stop; nothing in Off at rest.
        WiperSystem system = new(OneBlade());
        int parks = 0, starts = 0, reversals = 0;
        float idleRpm = 0f;
        for (int i = 0; i < 400 * 14; i++)
        {
            WiperMode mode = i is >= 400 and < 400 * 4 ? WiperMode.Low : WiperMode.Off;
            system.Step(1f / 400f, mode, i == 400 * 9, NoAir, Level);
            if ((system.Events & WiperEvents.Park) != 0) parks++;
            if ((system.Events & WiperEvents.Start) != 0) starts++;
            if ((system.Events & WiperEvents.Reversal) != 0) reversals++;
            if (i < 400 || i is > 400 * 6 and < 400 * 9) idleRpm = MathF.Max(idleRpm, system.RotorRpm + system.CurrentAmps);
        }
        Require(parks == 2 && starts == 2 && reversals >= 4 && idleRpm == 0f, $"événements : arrêts {parks}, démarrages {starts}, inversions {reversals}, repos {idleRpm}");
    }

    private sealed class RestSolver : IVehicleSimulation
    {
        public VehicleFrame Reset(in VehicleSpawn spawn) => Frame();
        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) => Frame();
        private static VehicleFrame Frame() => new(new VehicleState(Vector3.Zero, Quaternion.Identity, Vector3.Zero, Vector3.Zero, 900f, 1));
    }

    /// <summary>Off for 0.5 s, Low for 3 s, Off again; a pulse at 5 s.</summary>
    private sealed class StalkSource(int hz) : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            double t = (step.StepNumber - 1) / (double)hz;
            return new DriverInputs
            {
                Wipers = t is >= .5 and < 3.5 ? WiperMode.Low : WiperMode.Off,
                WiperSweep = step.StepNumber == 5 * hz
            };
        }
    }

    /// <summary>The wipers of the physics session: mode from the command, published blades, audio queue, determinism at several rates.</summary>
    public static void Session()
    {
        float sweep = OneBlade().Blades[0].SweepAngleRad;
        foreach (int hz in new[] { 400, 2000 })
        {
            (double hash, float peak, int parks, int starts, long samples, long lastStep, bool continuous, bool parkedAtEnd, bool silentBefore) Run()
            {
                PhysicsSession session = new(new RestSolver(), new StalkSource(hz), null, null, new SimulationRate(hz));
                session.ConfigureWipers(OneBlade(), audio: true);
                PublishedStep first = session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
                Require(first.Vehicle.Presentation.Wipers is { BladeCount: 1 } rest && rest.DriveAnglesRad.X == 0f, "balais au repos après Reset");
                double sum = 0d; float peak = 0f, previous = 0f;
                int parks = 0, starts = 0;
                long samples = 0, lastStep = 0;
                bool continuous = true, silentBefore = true;
                for (int i = 1; i <= hz * 9; i++)
                {
                    PublishedStep step = session.Advance();
                    WiperPresentation wipers = step.Vehicle.Presentation.Wipers ?? throw new InvalidOperationException("balais non publiés");
                    float angle = wipers.DriveAnglesRad.X;
                    peak = MathF.Max(peak, angle);
                    continuous &= MathF.Abs(angle - previous) < sweep * .5f * 8f / hz;
                    previous = angle;
                    sum += angle * (1 + i % 7);
                    while (session.WiperAudio!.TryRead(out WiperAudioSample sample))
                    {
                        samples++;
                        continuous &= sample.Step == ++lastStep && sample.Attempt == step.Attempt;
                        if ((sample.Events & WiperEvents.Park) != 0) parks++;
                        if ((sample.Events & WiperEvents.Start) != 0) starts++;
                        if (i < hz / 2 && (sample.RotorRpm != 0f || sample.Blade0.SlipSpeedMps != 0f || sample.Events != WiperEvents.None)) silentBefore = false;
                    }
                }
                return (sum, peak, parks, starts, samples, lastStep, continuous, previous == 0f, silentBefore);
            }
            var a = Run();
            Require(a.peak is > 0f && a.peak <= sweep + 1e-4f && a.peak >= sweep * .99f, $"{hz} Hz : amplitude publiée {a.peak:F3} rad");
            Require(a.parks == 2 && a.starts == 2 && a.parkedAtEnd, $"{hz} Hz : mode Low puis Off, puis un balayage : démarrages {a.starts}, arrêts {a.parks}");
            Require(a.samples == hz * 9L && a.lastStep == a.samples && a.continuous, $"{hz} Hz : un échantillon audio par pas ({a.samples}), angle continu");
            Require(a.silentBefore, $"{hz} Hz : rien tant que le mode est Off au repos");
            Require(Run().hash == a.hash, $"{hz} Hz : le même flux de commandes doit redonner le même mouvement (replay)");
        }

        PhysicsSession plain = new(new RestSolver(), new StalkSource(400));
        PublishedStep step0 = plain.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        Require(plain.WiperAudio is null && plain.Advance().Vehicle.Presentation.Wipers is null && step0.Vehicle.Presentation.Wipers is null,
            "sans ConfigureWipers : ni balais publiés ni file audio");
        PhysicsSession silent = new(new RestSolver(), new StalkSource(400));
        silent.ConfigureWipers(OneBlade(), audio: false);
        silent.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        Require(silent.WiperAudio is null && silent.Advance().Vehicle.Presentation.Wipers is not null, "sans son : balais publiés, file non alimentée");
    }

    /// <summary>Wiper blades a vehicle must declare in <c>visual.wipers</c>: node, pivot marker, sweep magnitude (degrees), rest and phase angles.</summary>
    public readonly record struct ExpectedBlade(string Node, string PivotMarker, float SweepDeg, float RestDeg, float PhaseDeg);

    public static readonly ExpectedBlade[] PorscheBlades = [new("Asset/WIPER_329", "WiperPivot", 160f, 80f, 90f)];
    public static readonly ExpectedBlade[] AmgBlades =
        [new("Asset/Body/WiperLeft", "WiperPivot", 75f, 0f, 0f), new("Asset/Body/WiperRight", "WiperPivot2", 55f, 0f, 0f)];

    public static void Manifest(string manifest, ExpectedBlade[] expected)
    {
        string text = File.ReadAllText(manifest);
        VehiclePackageDefinition porsche = Load(text);
        VehicleWipersConfiguration wipers = porsche.Visual.Wipers ?? throw new InvalidOperationException("le véhicule doit déclarer visual.wipers");
        Require(wipers.Blades.Count == expected.Length && wipers.Motor.CyclesPerMinuteLow == 45f && wipers.Motor.CyclesPerMinuteHigh == 65f &&
                wipers.Motor.IntermittentPauseSeconds == 4f && wipers.Motor.NoLoadRotorRpmHigh == 3000f &&
                wipers.Friction.StaticCoefficient == 1f && wipers.Friction.DynamicCoefficient == .7f, "moteur et frottement de visual.wipers");
        for (int i = 0; i < expected.Length; i++)
            Require(wipers.Blades[i].Node == expected[i].Node && wipers.Blades[i].PivotMarker == expected[i].PivotMarker &&
                    MathF.Abs(MathF.Abs(wipers.Blades[i].SweepAngleDeg) - expected[i].SweepDeg) < 1f && wipers.Blades[i].RestAngleDeg == expected[i].RestDeg &&
                    wipers.Blades[i].PhaseDeg == expected[i].PhaseDeg, $"balai {i} de visual.wipers : nœud, pivot, balayage, repos et phase");
        WiperSpecs specs = wipers.ToSpecs();
        Require(specs.Blades.Count == expected.Length && MathF.Abs(specs.Blades[0].SweepAngleRad - wipers.Blades[0].SweepAngleDeg * MathF.PI / 180f) < 1e-6f, "ToSpecs : angle en radians");

        JsonNode removed = JsonNode.Parse(text)!;
        removed["visual"]!.AsObject().Remove("wipers");
        Require(Load(removed.ToJsonString()).Visual.Wipers is null, "section absente : balais fixes, sans erreur");

        // Old form: visual.nodes.wiper is no longer part of the manifest.
        JsonNode old = JsonNode.Parse(text)!;
        old["visual"]!["nodes"]!["wiper"] = "Asset/WIPER_329";
        Rejects(old.ToJsonString(), "wiper");

        Rejects(With(text, blades => blades.Clear()), "visual.wipers.blades");
        Rejects(With(text, blades => { while (blades.Count < 5) blades.Add(JsonNode.Parse(blades[0]!.ToJsonString())); }), "visual.wipers.blades");
        Require(Load(With(text, blades => { while (blades.Count < 4) blades.Add(JsonNode.Parse(blades[0]!.ToJsonString())); })).Visual.Wipers!.Blades.Count == 4, "quatre balais admis");
        Rejects(With(text, blades => blades[0]!["sweepAngleDeg"] = 3), "sweepAngleDeg");
        Rejects(With(text, blades => blades[0]!["radiusMeters"] = 0), "radiusMeters");
        Rejects(With(text, blades => blades[0]!["preloadNewtons"] = 100), "preloadNewtons");
        Rejects(With(text, blades => blades[0]!["node"] = "Asset/../X"), "visual.wipers.blades[].node");
        Rejects(With(text, blades => blades[0]!["bogus"] = 1), "bogus");
        Rejects(WithWipers(text, w => w["bogus"] = 1), "bogus");
        Rejects(WithWipers(text, w => w["motor"]!["bogus"] = 1), "bogus");
        Rejects(WithWipers(text, w => w["motor"]!["cyclesPerMinuteHigh"] = 20), "cyclesPerMinuteHigh");
        Rejects(WithWipers(text, w => w["friction"]!["staticCoefficient"] = .3), "staticCoefficient");
        Rejects(WithWipers(text, w => w["motor"]!.AsObject().Remove("cyclesPerMinuteLow")), "cyclesPerMinuteLow");
    }

    private static string With(string text, Action<JsonArray> change) => WithWipers(text, w => change(w["blades"]!.AsArray()));

    private static string WithWipers(string text, Action<JsonObject> change)
    {
        JsonNode root = JsonNode.Parse(text)!;
        change(root["visual"]!["wipers"]!.AsObject());
        return root.ToJsonString();
    }

    private static VehiclePackageDefinition Load(string json)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(json));
        return VehicleConfigLoader.LoadPackage(stream);
    }

    private static void Rejects(string json, string field)
    {
        try { Load(json); }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            Require(exception.Message.Contains(field, StringComparison.OrdinalIgnoreCase), $"message peu clair pour {field} : {exception.Message}");
            return;
        }
        throw new InvalidOperationException($"{field} invalide doit être rejeté");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
