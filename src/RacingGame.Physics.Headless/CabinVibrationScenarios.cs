using System.Numerics;
using System.Text.Json;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Cabin wheel-vibration layer: physics-side filter and queue, resampling, resonances, stereo, view fade, robustness,
/// configuration, and the real Porsche response to a 30 mm strip.
/// </summary>
internal static class CabinVibrationScenarios
{
    private const int OutputRate = 48000;
    private const int BlockFrames = 480; // 10 ms audio blocks, a typical FMOD callback is 5-21 ms
    private const float SineAmplitudeNewtons = 1000f; // keeps the soft limiter linear (< -60 dB distortion)

    /// <summary>Filter and queue checks (vehicle-independent, <paramref name="shared"/>), then the vehicle's <c>cabinVibration</c> block and its response to the 30 mm strip.</summary>
    public static void Verify(string porscheManifestPath, VehicleSpecs porscheSpecs, bool shared = true, float delayToleranceSteps = 1f)
    {
        _porsche = porscheSpecs;
        _delayToleranceSteps = delayToleranceSteps;
        if (shared)
        {
            Resampling();
            SlowContentIsRemoved();
            PhysicsQueueAndLiftOff();
            Stereo();
            ViewFade();
            ExteriorAndLowPass();
            Robustness();
            Allocations();
        }
        Configuration(porscheManifestPath);
        PorscheResponse();
    }

    private static CabinVibrationSpec Spec(float width = .6f, float latencyMs = 6f, float fade = .15f) => new(
        2e-5f /* small gain: keeps the limiter linear for the spectral tests */, CabinVibrationFilter.DefaultHighPassHz,
        CabinVibrationSpec.DefaultResonances, width, latencyMs, fade);

    // ---------------------------------------------------------------------------------------------------------------
    // Resampling: physics-rate sine to output rate.
    // ---------------------------------------------------------------------------------------------------------------
    private static void Resampling()
    {
        foreach ((int rate, float hz) in new[] { (1000, 100f), (400, 60f), (2000, 100f) })
        {
            Rig rig = new(rate, Spec());
            rig.Run(2.5, step => (SineAmplitudeNewtons * MathF.Sin(MathF.Tau * hz * step / rate), 0f, 0f, 0f));
            double[] window = rig.Last(65536, left: true);
            (double peakHz, double spurDb) = Spectrum(window, OutputRate);
            Console.WriteLine($"  rééchantillonnage {rate} Hz → {OutputRate} Hz : sinus {hz:F0} Hz ressort à {peakHz:F2} Hz, pic parasite {spurDb:F1} dB");
            Require(MathF.Abs((float)peakHz - hz) <= hz * .02f, $"{rate} Hz : le sinus {hz} Hz ressort à {peakHz:F2} Hz (±2 % attendu)");
            Require(spurDb <= -40d, $"{rate} Hz : pic parasite à {spurDb:F1} dB (max -40 dB)");
            Require(rig.Synth.Underruns == 0, $"{rate} Hz : sous-alimentation inattendue avec des lots de 1 ms");
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Slow part of the load: the high-pass removes weight and load transfer.
    // ---------------------------------------------------------------------------------------------------------------
    private static void SlowContentIsRemoved()
    {
        foreach (int rate in new[] { 400, 1000, 2000 })
        {
            CabinVibrationFilter filter = new(rate);
            PhysicsTelemetry t = default;
            float constantPeak = 0f, rampPeak = 0f, slowSinePeak = 0f, fastPeak = 0f, fastIn = 0f;
            for (int i = 0; i < 6 * rate; i++)
            {
                float time = i / (float)rate;
                float constant = Run(filter, in t, 3000f);
                if (time > 2f && time < 3f) constantPeak = MathF.Max(constantPeak, MathF.Abs(constant));
            }
            filter.Reset();
            for (int i = 0; i < 6 * rate; i++)
            {
                float time = i / (float)rate;
                float ramp = Run(filter, in t, 3000f + 750f * time); // 750 N/s: a long load transfer
                if (time > 2f) rampPeak = MathF.Max(rampPeak, MathF.Abs(ramp));
            }
            filter.Reset();
            for (int i = 0; i < 6 * rate; i++)
            {
                float time = i / (float)rate;
                float slow = Run(filter, in t, 3000f + 1000f * MathF.Sin(MathF.Tau * 1f * time)); // 1 Hz, 1 kN
                if (time > 2f) slowSinePeak = MathF.Max(slowSinePeak, MathF.Abs(slow));
            }
            filter.Reset();
            for (int i = 0; i < 6 * rate; i++)
            {
                float time = i / (float)rate;
                float fast = Run(filter, in t, 3000f + 1000f * MathF.Sin(MathF.Tau * 100f * time));
                if (time > 2f) { fastPeak = MathF.Max(fastPeak, MathF.Abs(fast)); fastIn = 1000f; }
            }
            Console.WriteLine($"  filtre passe-haut {rate} Hz : constante {constantPeak:E1} N, rampe {rampPeak:F1} N, 1 Hz {slowSinePeak:F1} N, 100 Hz {fastPeak:F0}/{fastIn:F0} N");
            // Constant: only numerical noise. Ramp 750 N/s: slope / (2 pi fc) = 6.6 N. 1 Hz sine: 1 kN x (1/18)^2 = 3 N.
            Require(constantPeak < .01f, $"{rate} Hz : une force constante doit sortir à ~0 ({constantPeak} N)");
            Require(rampPeak < 10f, $"{rate} Hz : une rampe lente de 750 N/s doit sortir sous 10 N ({rampPeak} N)");
            Require(slowSinePeak < 10f, $"{rate} Hz : un transfert de charge à 1 Hz doit sortir sous 10 N ({slowSinePeak} N)");
            Require(fastPeak > 950f && fastPeak < 1050f, $"{rate} Hz : 100 Hz doit passer quasi sans atténuation ({fastPeak} N)");
        }
    }

    private static float Run(CabinVibrationFilter filter, in PhysicsTelemetry template, float force)
    {
        PhysicsTelemetry t = template;
        t.FrontLeft = default(WheelTelemetry) with { HasContact = true, SuspensionForceNewtons = force };
        return filter.Process(1, 0, in t).FrontLeft;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Queue written at every step (also in batches), reset handling, lift-off.
    // ---------------------------------------------------------------------------------------------------------------
    private static void PhysicsQueueAndLiftOff()
    {
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            SimulationRate rate = new(hz);
            VehicleSimulator solver = new(new SimulationSetup(PorscheSpecs, new FlatAsphalt()));
            PhysicsSession session = new(solver, new Cruise(), rate: rate);
            VehicleSpawn spawn = new(new(0f, 0f, PorscheSpecs.CenterOfMassHeightMeters - .05f), Quaternion.Identity);
            session.Reset(in spawn);
            for (int i = 0; i < 10; i++) session.Advance();
            Require(session.CabinVibration.Count == 0, "Sans ConfigureCabinVibration, la file doit rester vide (autres véhicules inchangés)");

            session.ConfigureCabinVibration();
            // Temps virtuel pas à pas : 0,6 s d'échéances, la file est lue à chaque milliseconde simulée.
            VirtualClock clock = new();
            RealtimePhysicsLoop loop = new(session, spawn, new(Clock: clock));
            loop.Start();
            long expected = -1, read = 0;
            bool contiguous = true;
            for (int ms = 1; ms <= 600; ms++)
            {
                clock.RunUntil(VirtualClock.Origin + clock.Ticks(ms * .001));
                while (loop.CabinVibration.TryRead(out CabinVibrationSample s))
                {
                    if (s.Attempt != loop.RequestedAttempt) { expected = -1; continue; }
                    if (expected >= 0 && s.Step != expected) contiguous = false;
                    expected = s.Step + 1; read++;
                }
            }
            // Pause avant de lever la limite : aucun lot de plus, le compte d'échantillons ne dépend pas de la machine.
            loop.SetPaused(true);
            clock.Release();
            HeadlessEnvironment.Until(() => loop.IsParked, "la boucle doit attendre la reprise");
            Require(loop.Stop(HeadlessEnvironment.Guard), "arrêt de la boucle");
            while (loop.CabinVibration.TryRead(out CabinVibrationSample s)) { if (expected >= 0 && s.Step != expected) contiguous = false; expected = s.Step + 1; read++; }
            Console.WriteLine($"  file physique {hz} Hz : {read} échantillons, abandonnés {loop.CabinVibration.DroppedCount}");
            Require(contiguous && loop.CabinVibration.DroppedCount == 0,
                $"{hz} Hz : un échantillon par pas physique, sans trou (sous-pas de lot compris)");
            Require(read > hz * .3, $"{hz} Hz : trop peu d'échantillons ({read})");
        }

        // Lift-off: the static load fades at a bounded slew instead of releasing as a step.
        CabinVibrationFilter filter = new(1000);
        PhysicsTelemetry t = default;
        float peak = 0f, stepPeak = 0f;
        for (int i = 0; i < 3000; i++) Run(filter, in t, 3000f);
        for (int i = 0; i < 1000; i++)
        {
            t.FrontLeft = default(WheelTelemetry) with { HasContact = false, SuspensionForceNewtons = 0f };
            peak = MathF.Max(peak, MathF.Abs(filter.Process(1, i, in t).FrontLeft));
        }
        CabinVibrationFilter hard = new(1000);
        for (int i = 0; i < 3000; i++) Run(hard, in t, 3000f);
        for (int i = 0; i < 100; i++) stepPeak = MathF.Max(stepPeak, MathF.Abs(Run(hard, in t, 0f)));
        Console.WriteLine($"  décollage d'une roue chargée à 3 kN : pic {peak:F0} N contre {stepPeak:F0} N sans adoucissement");
        Require(peak < .15f * stepPeak, "le décollage doit être adouci (pic < 15 % du saut brut)");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Stereo
    // ---------------------------------------------------------------------------------------------------------------
    private static void Stereo()
    {
        foreach ((int wheel, bool leftLouder) in new[] { (0, true), (2, true), (1, false), (3, false) })
        {
            Rig rig = new(1000, Spec());
            rig.Run(1.5, step =>
            {
                float v = SineAmplitudeNewtons * MathF.Sin(MathF.Tau * 110f * step / 1000f);
                return (wheel == 0 ? v : 0f, wheel == 1 ? v : 0f, wheel == 2 ? v : 0f, wheel == 3 ? v : 0f);
            });
            (double l, double r) = (Rms(rig.Last(24000, true)), Rms(rig.Last(24000, false)));
            Console.WriteLine($"  stéréo, roue {wheel} : gauche {l:E2}, droite {r:E2}");
            Require(leftLouder ? l > 2d * r : r > 2d * l, $"roue {wheel} : le canal {(leftLouder ? "gauche" : "droit")} doit dominer (>2×)");
            Require(l > 1e-4 || r > 1e-4, "signal inaudible");
        }
        Rig mono = new(1000, Spec(width: 0f));
        mono.Run(1.5, step => (SineAmplitudeNewtons * MathF.Sin(MathF.Tau * 110f * step / 1000f), 0f, 0f, 0f));
        double ml = Rms(mono.Last(24000, true)), mr = Rms(mono.Last(24000, false));
        Require(MathF.Abs((float)(ml / mr) - 1f) < .02f, "largeur stéréo 0 : canaux égaux");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // View gain and fade
    // ---------------------------------------------------------------------------------------------------------------
    private static void ViewFade()
    {
        Func<long, (float, float, float, float)> tone = step =>
        {
            float v = 3000f * MathF.Sin(MathF.Tau * 60f * step / 1000f);
            return (v, v, v, v);
        };
        Rig rig = new(1000, Spec()) { ViewGain = 0f };
        rig.Run(1.0, tone);
        Require(rig.AbsMax(OutputRate / 2) == 0f, "gain de vue 0 : la sortie doit être exactement nulle après le fondu");

        int start = rig.Output.Count;
        rig.ViewGain = 1f;
        rig.Run(1.0, tone);
        float steadyStep = rig.MaxStep(start + OutputRate / 2, rig.Output.Count);
        Require(steadyStep > 1e-4f, "le signal d'essai est inaudible");
        float fadeStep = rig.MaxStep(start, start + OutputRate / 2);
        Console.WriteLine($"  fondu 0→1 : saut max {fadeStep:E2} contre {steadyStep:E2} en régime établi");
        Require(fadeStep <= steadyStep * 1.1f, "le fondu 0→1 ne doit pas créer de saut supérieur à 110 % du saut établi");
        float halfWay = 0f;
        for (int i = start; i < start + (int)(.075f * OutputRate); i++) halfWay = MathF.Max(halfWay, MathF.Abs(rig.Output[i].L));
        Require(halfWay < .75f * rig.AbsMaxRange(start + OutputRate / 2, rig.Output.Count), "le fondu doit durer ~0,15 s");

        start = rig.Output.Count;
        rig.ViewGain = 0f;
        rig.Run(1.0, tone);
        Require(rig.AbsMaxRange(start + OutputRate / 2, rig.Output.Count) == 0f, "retour à 0 : sortie nulle après le fondu");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Exterior view and low-pass
    // ---------------------------------------------------------------------------------------------------------------
    private static void ExteriorAndLowPass()
    {
        CabinVibrationSpec exteriorSpec = Spec() with { ExteriorGain = 1f };
        Func<long, (float, float, float, float)> tone = step =>
        {
            float v = 1000f * MathF.Sin(MathF.Tau * 90f * step / 1000f);
            return (v, v, v, v);
        };
        // Without an exterior gain the exterior view stays silent (default).
        Rig silent = new(1000, Spec()) { ViewGain = 0f };
        silent.Run(1.0, tone);
        Require(silent.AbsMax(OutputRate / 2) == 0f, "sans exteriorGain la vue extérieure reste muette");

        Rig rig = new(1000, exteriorSpec) { ViewGain = 0f };
        rig.Synth.SetWheelSpatial(0, -1f, 1f); rig.Synth.SetWheelSpatial(1, -1f, 0f);
        rig.Synth.SetWheelSpatial(2, -1f, 0f); rig.Synth.SetWheelSpatial(3, -1f, 0f);
        rig.Run(1.0, tone);
        double near = Rms(rig.Last(24000, true)), farRight = Rms(rig.Last(24000, false));
        Console.WriteLine($"  vue extérieure : roue proche à gauche, gauche {near:E2}, droite {farRight:E2}");
        Require(near > 1e-4 && near > 20d * farRight, "vue extérieure : seule la roue proche (à gauche) s'entend, la droite est quasi muette");
        rig.Synth.SetWheelSpatial(0, 1f, 1f);
        rig.Run(.5, tone, continueTime: true);
        Require(Rms(rig.Last(12000, false)) > 20d * Rms(rig.Last(12000, true)), "vue extérieure : la roue passée à droite s'entend à droite");
        rig.Synth.SetWheelSpatial(0, -1f, 0f);
        rig.Run(.5, tone, continueTime: true);
        Require(rig.AbsMax(6000) < 1e-5f, "vue extérieure : une roue lointaine (gain 0) ne s'entend plus");

        // Low-pass: duller sound, a 400 Hz component loses at least 10 dB relative to 60 Hz.
        double Level(CabinVibrationSpec spec, float hz)
        {
            Rig r = new(1000, spec);
            r.Run(1.5, step => (SineAmplitudeNewtons * MathF.Sin(MathF.Tau * hz * step / 1000f), 0f, 0f, 0f));
            return Rms(r.Last(24000, true));
        }
        CabinVibrationSpec flat = Spec(), dull = Spec() with { LowPassHz = 150f };
        double ratioFlat = Level(flat, 400f) / Level(flat, 60f), ratioDull = Level(dull, 400f) / Level(dull, 60f);
        Console.WriteLine($"  passe-bas : rapport 400/60 Hz {ratioFlat:E2} sans, {ratioDull:E2} avec");
        Require(ratioDull < ratioFlat * .3d, "le passe-bas doit assourdir les hautes fréquences (> 10 dB à 400 Hz)");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Robustness
    // ---------------------------------------------------------------------------------------------------------------
    private static void Robustness()
    {
        Func<long, (float, float, float, float)> tone = step =>
        {
            float v = 3000f * MathF.Sin(MathF.Tau * 80f * step / 1000f);
            return (v, v * .5f, v, v * .5f);
        };

        // Empty queue: hold then fade to zero without a click, then resume cleanly.
        Rig rig = new(1000, Spec());
        rig.Run(1.0, tone);
        float steady = rig.MaxStep(OutputRate / 2, rig.Output.Count);
        int start = rig.Output.Count;
        rig.Starve(.5);
        float dryStep = rig.MaxStep(start, rig.Output.Count);
        float tail = rig.AbsMaxRange(rig.Output.Count - OutputRate / 10, rig.Output.Count);
        Console.WriteLine($"  file vide : saut max {dryStep:E2} (établi {steady:E2}), résidu après 0,4 s {tail:E1}, sous-alimentations {rig.Synth.Underruns}");
        Require(rig.Synth.Underruns >= 1, "la file vide doit être comptée");
        Require(dryStep <= steady * 1.1f, "file vide : aucun clic (saut max ≤ 110 % du régime établi)");
        Require(tail < 1e-5f, "file vide : retour vers 0");
        start = rig.Output.Count;
        rig.Run(.5, tone, continueTime: true);
        Require(rig.MaxStep(start, rig.Output.Count) <= steady * 1.5f, "reprise après file vide sans clic (≤ 150 % du saut établi)");
        Require(rig.AbsMaxRange(rig.Output.Count - OutputRate / 4, rig.Output.Count) > 1e-3f, "le signal doit reprendre");

        // Overflow: newest dropped, counter incremented, no exception.
        CabinVibrationQueue small = new(8, 1000);
        int accepted = 0;
        for (int i = 0; i < 20; i++) if (small.TryWrite(new CabinVibrationSample(1, i, 1f, 1f, 1f, 1f))) accepted++;
        Require(accepted == 8 && small.DroppedCount == 12, "débordement : 12 abandons comptés");
        small.TryRead(out CabinVibrationSample oldest);
        Require(oldest.Step == 0, "débordement : les plus anciens sont conservés, les plus récents abandonnés");
        CabinVibrationSynth overflowed = new(Spec(), OutputRate);
        overflowed.Reset(1); overflowed.Attach(small);
        Span<float> l = stackalloc float[BlockFrames], r = stackalloc float[BlockFrames];
        overflowed.Render(l, r);

        // Attempt change: stale samples are ignored and the state restarts.
        Rig attempts = new(1000, Spec());
        attempts.Run(1.0, tone);
        Require(attempts.AbsMaxRange(OutputRate / 2, attempts.Output.Count) > 1e-3f, "signal avant le reset");
        attempts.Synth.Reset(2);
        start = attempts.Output.Count;
        attempts.Attempt = 1; // the physics thread still writes the old attempt for a few steps
        attempts.Run(.05, tone, continueTime: true);
        attempts.Attempt = 2;
        attempts.Run(.5, step => (0f, 0f, 0f, 0f), continueTime: true);
        float residual = attempts.AbsMaxRange(start + OutputRate / 10, attempts.Output.Count);
        Console.WriteLine($"  changement de tentative : résidu {residual:E1}, échantillons ignorés {attempts.Synth.DiscardedSamples}");
        Require(attempts.Synth.DiscardedSamples > 0 && residual < 1e-6f, "les éléments d'une ancienne tentative doivent être ignorés");
    }

    private static void Allocations()
    {
        CabinVibrationQueue queue = new(4096, 1000);
        CabinVibrationSynth synth = new(Spec(), OutputRate);
        CabinVibrationFilter filter = new(1000);
        PhysicsTelemetry telemetry = default;
        telemetry.FrontLeft = default(WheelTelemetry) with { HasContact = true, SuspensionForceNewtons = 4000f };
        synth.Reset(1); synth.Attach(queue); synth.SetViewGain(1f);
        float[] l = new float[BlockFrames], r = new float[BlockFrames];
        long step = 0;
        void Cycle()
        {
            for (int i = 0; i < 10; i++) { CabinVibrationSample s = filter.Process(1, ++step, in telemetry); queue.TryWrite(in s); }
            synth.Render(l, r);
        }
        for (int i = 0; i < 400; i++) Cycle();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) Cycle();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"  allocations sur 20 s de traitement : {allocated} octets");
        Require(allocated == 0, $"aucune allocation attendue dans la boucle de calcul ({allocated} octets)");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Configuration
    // ---------------------------------------------------------------------------------------------------------------
    private static void Configuration(string porscheManifestPath)
    {
        AudioProfile porsche = LoadPorscheProfile(porscheManifestPath);
        Require(porsche.CabinVibration is { Resonances.Count: 3 } shipped && shipped.HighPassHz == 70f && shipped.LatencyMilliseconds == 6f &&
            shipped.LowPassHz > 0f && shipped.ExteriorGain > 0f,
            "la Porsche doit livrer cabinVibration (3 résonances, 70 Hz, 6 ms, passe-bas, gain extérieur)");

        Require(TempProfile(null).CabinVibration is null, "section absente : fonction désactivée");
        Require(TempProfile("""{ "enabled": false }""").CabinVibration is null, "enabled:false : fonction désactivée");
        Require(TempProfile("{}").CabinVibration is { Resonances.Count: 3 }, "section vide : valeurs par défaut");
        string[] invalid =
        [
            """{ "gainPerNewton": -1 }""", """{ "gainPerNewton": 1 }""", """{ "highPassHz": 500 }""", """{ "highPassHz": 0 }""",
            """{ "resonances": [] }""", """{ "resonances": [{"hz":50,"q":1,"level":1},{"hz":60,"q":1,"level":1},{"hz":70,"q":1,"level":1},{"hz":80,"q":1,"level":1}] }""",
            """{ "resonances": [{"hz":5,"q":1,"level":1}] }""", """{ "resonances": [{"hz":50,"q":0,"level":1}] }""",
            """{ "resonances": [{"hz":50,"q":1,"level":9}] }""", """{ "stereoWidth": 2 }""", """{ "latencyMs": 0 }""",
            """{ "latencyMs": 500 }""", """{ "fadeSeconds": 0 }""", """{ "fadeSeconds": 30 }""", """{ "lowPassHz": 5 }""", """{ "lowPassHz": 5000 }""", """{ "exteriorGain": 9 }"""
        ];
        foreach (string json in invalid)
        {
            try { TempProfile(json); }
            catch (InvalidDataException exception) when (exception.Message.Contains("cabinVibration", StringComparison.Ordinal)) { continue; }
            throw new InvalidOperationException($"valeur hors plage acceptée : {json}");
        }

        // Wiring through the runtime: the backend receives the queue and the view gain.
        RecordingAudioBackend recording = new();
        AudioRuntime runtime = new(recording);
        CabinVibrationQueue queue = new(16, 1000);
        AudioListener listener = new(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, Vector3.Zero);
        runtime.Update(new PublishedStep(1, 0, 0, default, default), 1, new SimulationAudioEventQueue(8), in listener, 1f / 60f, queue, 1f);
        Require(ReferenceEquals(recording.CabinQueue, queue) && recording.CabinViewGain == 1f, "AudioRuntime doit transmettre la file et le gain de vue");
        runtime.Update(null, 1, new SimulationAudioEventQueue(8), in listener, 1f / 60f);
        Require(recording.CabinQueue is null && recording.CabinViewGain == 0f, "sans file, le backend est déconnecté et muet");
        new NullAudioBackend().SetCabinVibration(queue, 1f);
    }

    /// <summary>The <c>audio</c> block of the Porsche <c>vehicle.json</c>, as the game reads it.</summary>
    private static AudioProfile LoadPorscheProfile(string porscheManifestPath)
    {
        using JsonDocument vehicle = JsonDocument.Parse(File.ReadAllBytes(porscheManifestPath));
        VehicleAudioConfiguration audio = JsonSerializer.Deserialize<VehicleAudioConfiguration>(
            vehicle.RootElement.GetProperty("audio").GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return AudioProfile.FromVehicle(audio);
    }

    /// <summary>Profile built from an <c>audio</c> block holding only the given <c>cabinVibration</c> section (null = section absent).</summary>
    private static AudioProfile TempProfile(string? cabinVibrationJson)
    {
        string section = cabinVibrationJson is null ? "" : $"\"cabinVibration\": {cabinVibrationJson}";
        VehicleAudioConfiguration audio = JsonSerializer.Deserialize<VehicleAudioConfiguration>("{" + section + "}",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return AudioProfile.FromVehicle(audio);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Real physics: Porsche crossing the 30 mm strip of BumpScenarios at 150 km/h.
    // ---------------------------------------------------------------------------------------------------------------
    private static VehicleSpecs PorscheSpecs => _porsche ?? throw new InvalidOperationException();
    private static VehicleSpecs? _porsche;
    private static float _delayToleranceSteps = 1f;

    private static void PorscheResponse()
    {
        VehicleSpecs specs = PorscheSpecs;
        const int rate = 400;
        const float speed = 150f / 3.6f;

        CabinVibrationSample[] flat = Drive(specs, rate, speed, bump: false);
        CabinVibrationSample[] bump = Drive(specs, rate, speed, bump: true);
        double flatEnergy = Energy(flat, rate), bumpEnergy = Energy(bump, rate);
        float flatPeak = flat.Max(s => MathF.Max(MathF.Max(MathF.Abs(s.FrontLeft), MathF.Abs(s.FrontRight)), MathF.Max(MathF.Abs(s.RearLeft), MathF.Abs(s.RearRight))));
        float bumpPeak = bump.Max(s => MathF.Max(MathF.Max(MathF.Abs(s.FrontLeft), MathF.Abs(s.FrontRight)), MathF.Max(MathF.Abs(s.RearLeft), MathF.Abs(s.RearRight))));
        Console.WriteLine($"  Porsche 150 km/h : asphalte lisse pic {flatPeak:F0} N, énergie sonore {flatEnergy:E2} ; bosse 30 mm pic {bumpPeak:F0} N, énergie {bumpEnergy:E2}");
        Require(bumpEnergy > 20d * flatEnergy, "la bosse de 30 mm doit faire monter nettement l'énergie sonore (> 20× l'asphalte lisse)");
        Require(flatPeak < .1f * bumpPeak, "asphalte lisse : force rapide négligeable devant celle de la bosse");

        // Front-to-rear delay of the impact onset on the left wheels.
        // Onsets: first sample above 20 % of the overall peak. The rear peak itself is not used: the rear impact also
        // shakes the front axle through the body, and the front peak can follow the rear hit.
        float threshold = .2f * bumpPeak;
        int front = Array.FindIndex(bump, s => MathF.Abs(s.FrontLeft) > threshold);
        Require(front >= 0, "aucune réponse avant à la bosse");
        float expectedSteps = specs.WheelbaseMeters / speed * rate;
        int rear = Array.FindIndex(bump, front, s => MathF.Abs(s.RearLeft) > threshold);
        Require(rear >= 0, "aucune réponse arrière à la bosse");
        int delay = rear - front;
        Console.WriteLine($"  retard avant→arrière {delay} pas, attendu {expectedSteps:F1} pas (empattement {specs.WheelbaseMeters:F2} m ÷ {speed:F1} m/s)");
        Require(MathF.Abs(delay - expectedSteps) <= _delayToleranceSteps, $"l'impact arrière doit suivre l'impact avant de empattement÷vitesse ± {_delayToleranceSteps:F0} pas ({delay} contre {expectedSteps:F1})");
    }

    /// <summary>Plays recorded samples through the synth the way the realtime loop would (1 ms batches) and returns the output energy.</summary>
    private static double Energy(CabinVibrationSample[] samples, int rate)
    {
        Rig rig = new(rate, Spec());
        rig.RunRecorded(samples);
        double sum = 0;
        foreach ((float l, float r) in rig.Output) sum += l * (double)l + r * (double)r;
        return sum / OutputRate;
    }

    private static CabinVibrationSample[] Drive(VehicleSpecs specs, int hz, float speed, bool bump)
    {
        BumpScenarios.BumpTrack track = new() { Height = .030f, Length = .25f, BothSides = true, Start = float.PositiveInfinity };
        if (!bump) track.Height = 0f;
        VehicleSimulator solver = new(new SimulationSetup(specs, track));
        SpeedHold commands = new(speed);
        PhysicsSession session = new(solver, commands, rate: new SimulationRate(hz));
        session.ConfigureCabinVibration();
        session.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity));
        PublishedStep step = default;
        for (int i = 0; i < hz; i++) step = session.Advance();
        for (int i = 0; i < 40 * hz; i++)
        {
            step = session.Advance();
            if (i > 5 * hz && MathF.Abs(step.Vehicle.State.LinearVelocityMps.X - speed) < .3f) break;
        }
        for (int i = 0; i < 2 * hz; i++) step = session.Advance();
        track.Start = step.Vehicle.State.PositionMeters.X + 12f;
        while (session.CabinVibration.TryRead(out _)) { }
        List<CabinVibrationSample> recorded = [];
        int ticks = (int)((24f / speed + 1.5f) * hz);
        for (int i = 0; i < ticks; i++)
        {
            session.Advance();
            while (session.CabinVibration.TryRead(out CabinVibrationSample s)) recorded.Add(s);
        }
        return recorded.ToArray();
    }

    private sealed class SpeedHold(float target) : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            BumpScenarios.Drive(observation.ForwardSpeedMps, target);
    }

    private sealed class Cruise : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            new() { RequestedGear = 1, Throttle = .2f };
    }

    private sealed class FlatAsphalt : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
            return true;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Offline rig: a producer clocked like the realtime loop (1 ms batches) and a consumer clocked by audio blocks.
    // ---------------------------------------------------------------------------------------------------------------
    private sealed class Rig
    {
        private readonly int _rate;
        private readonly CabinVibrationQueue _queue;
        private long _nextStep = 1;
        private long _blocks;
        public readonly CabinVibrationSynth Synth;
        public readonly List<(float L, float R)> Output = [];
        public long Attempt = 1;
        public float ViewGain { set => Synth.SetViewGain(value); }

        public Rig(int rate, CabinVibrationSpec spec)
        {
            _rate = rate;
            _queue = new CabinVibrationQueue(8192, rate);
            Synth = new CabinVibrationSynth(spec, OutputRate);
            Synth.Reset(1);
            Synth.Attach(_queue);
            Synth.SetViewGain(1f);
        }

        public void Run(double seconds, Func<long, (float, float, float, float)> source, bool continueTime = false)
        {
            long blocks = (long)Math.Round(seconds * OutputRate / BlockFrames);
            for (long b = 0; b < blocks; b++)
            {
                _blocks++;
                double time = _blocks * (double)BlockFrames / OutputRate;
                // The producer delivers whole milliseconds: a step of time t becomes visible at ceil(t, 1 ms).
                while (Math.Ceiling(_nextStep / (double)_rate * 1000d - 1e-9) / 1000d <= time + 1e-12)
                {
                    (float a, float bb, float c, float d) = source(_nextStep);
                    _queue.TryWrite(new CabinVibrationSample(Attempt, _nextStep, a, bb, c, d));
                    _nextStep++;
                }
                RenderBlock();
            }
        }

        public void RunRecorded(CabinVibrationSample[] samples)
        {
            int index = 0;
            Synth.Reset(samples.Length > 0 ? samples[0].Attempt : 1);
            while (index < samples.Length)
            {
                _blocks++;
                double time = _blocks * (double)BlockFrames / OutputRate;
                while (index < samples.Length && Math.Ceiling((index + 1) / (double)_rate * 1000d - 1e-9) / 1000d <= time + 1e-12)
                    _queue.TryWrite(samples[index++]);
                RenderBlock();
            }
            for (int i = 0; i < 20; i++) RenderBlock();
        }

        /// <summary>Audio keeps running while the producer is silent for <paramref name="seconds"/>; step numbering skips that gap.</summary>
        public void Starve(double seconds)
        {
            long blocks = (long)Math.Round(seconds * OutputRate / BlockFrames);
            for (long b = 0; b < blocks; b++) { _blocks++; RenderBlock(); }
            _nextStep += (long)(seconds * _rate);
        }

        private readonly float[] _l = new float[BlockFrames], _r = new float[BlockFrames];
        private void RenderBlock()
        {
            Synth.Render(_l, _r);
            for (int i = 0; i < BlockFrames; i++) Output.Add((_l[i], _r[i]));
        }

        public double[] Last(int count, bool left)
        {
            double[] result = new double[count];
            for (int i = 0; i < count; i++) result[i] = left ? Output[Output.Count - count + i].L : Output[Output.Count - count + i].R;
            return result;
        }

        public float AbsMax(int lastFrames) => AbsMaxRange(Output.Count - lastFrames, Output.Count);

        public float AbsMaxRange(int from, int to)
        {
            float max = 0f;
            for (int i = Math.Max(0, from); i < to; i++) max = MathF.Max(max, MathF.Max(MathF.Abs(Output[i].L), MathF.Abs(Output[i].R)));
            return max;
        }

        public float MaxStep(int from, int to)
        {
            float max = 0f;
            for (int i = Math.Max(1, from); i < to; i++)
                max = MathF.Max(max, MathF.Max(MathF.Abs(Output[i].L - Output[i - 1].L), MathF.Abs(Output[i].R - Output[i - 1].R)));
            return max;
        }
    }

    private static double Rms(double[] x)
    {
        double sum = 0;
        foreach (double v in x) sum += v * v;
        return Math.Sqrt(sum / x.Length);
    }

    /// <summary>Hann-windowed spectrum: returns the peak frequency (parabolic interpolation) and the largest spur outside the main lobe, in dB below the peak.</summary>
    private static (double PeakHz, double SpurDb) Spectrum(double[] x, double sampleRate)
    {
        int n = x.Length;
        double[] re = new double[n], im = new double[n];
        for (int i = 0; i < n; i++) re[i] = x[i] * (.5 - .5 * Math.Cos(2d * Math.PI * i / n));
        Fft(re, im);
        double[] mag = new double[n / 2];
        for (int i = 1; i < mag.Length; i++) mag[i] = Math.Sqrt(re[i] * re[i] + im[i] * im[i]);
        int peak = 1;
        for (int i = 1; i < mag.Length; i++) if (mag[i] > mag[peak]) peak = i;
        double a = Math.Log(mag[peak - 1] + 1e-30), b = Math.Log(mag[peak] + 1e-30), c = Math.Log(mag[peak + 1] + 1e-30);
        double offset = .5 * (a - c) / (a - 2d * b + c);
        double spur = 0;
        for (int i = 1; i < mag.Length; i++) if (Math.Abs(i - peak) > 6) spur = Math.Max(spur, mag[i]);
        return ((peak + offset) * sampleRate / n, 20d * Math.Log10(spur / mag[peak] + 1e-30));
    }

    private static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double angle = -2d * Math.PI / len;
            double wr = Math.Cos(angle), wi = Math.Sin(angle);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int u = i + k, v = i + k + len / 2;
                    double tr = re[v] * cr - im[v] * ci, ti = re[v] * ci + im[v] * cr;
                    re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti;
                    double next = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = next;
                }
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Porsche crossing the fast Imola kerb of <see cref="ChassisContactScenarios"/>: reports what the wheels transmit.</summary>
    public static void ImolaCurb(VehicleSpecs specs, ImportedTrack terrain, string porscheManifestPath)
    {
        CabinVibrationSpec shipped = LoadPorscheProfile(porscheManifestPath).CabinVibration!;
        _porsche = specs;
        Vector3 start = new(-395.51599f, 285.48383f, 0f);
        Vector3 heading = Vector3.Normalize(new Vector3(-.922112f, .386923f, 0f));
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(heading.Y, heading.X));
        terrain.TryQuery(in start, out TrackSurfaceSample road);
        foreach (float speed in new[] { 22f, 45f })
        {
            VehicleSimulator solver = new(new SimulationSetup(specs, terrain, terrain));
            PhysicsSession session = new(solver, new Coast(), rate: new SimulationRate(1000));
            session.ConfigureCabinVibration(shipped.HighPassHz);
            session.Reset(new VehicleSpawn(start with { Z = road.HeightMeters + specs.CenterOfMassHeightMeters }, orientation, 0));
            for (int i = 0; i < 300; i++) session.Advance();
            ChassisContactScenarios.LinearVelocity.SetValue(solver, heading * speed);
            while (session.CabinVibration.TryRead(out _)) { }
            List<CabinVibrationSample> recorded = [];
            float peak = 0f, reached = speed;
            for (int i = 0; i < 400; i++)
            {
                PublishedStep step = session.Advance();
                reached = step.Vehicle.State.LinearVelocityMps.Length();
                while (session.CabinVibration.TryRead(out CabinVibrationSample s))
                {
                    recorded.Add(s);
                    peak = MathF.Max(peak, MathF.Max(MathF.Max(MathF.Abs(s.FrontLeft), MathF.Abs(s.FrontRight)), MathF.Max(MathF.Abs(s.RearLeft), MathF.Abs(s.RearRight))));
                }
            }
            Rig rig = new(1000, shipped with { LowPassHz = shipped.LowPassHz });
            rig.Starve(.3); // let the view fade finish so the level is the steady interior one
            rig.RunRecorded(recorded.ToArray());
            Console.WriteLine($"  Imola, vibreur ({speed:F0} m/s, fin {reached:F1} m/s) : pic de force rapide {peak:F0} N, pic de sortie {rig.AbsMaxRange(0, rig.Output.Count):F4} (réglage livré)");
            if (speed == 22f && rig.AbsMaxRange(0, rig.Output.Count) < .1f)
                throw new InvalidOperationException("le vibreur d'Imola doit produire un son d'habitacle audible (pic ≥ 0,1)");
        }
    }

    /// <summary>
    /// The same Porsche crossing the same Imola kerb with the default hood camera support at the heuristic hood
    /// position (1.5 m ahead of and 0.5 m above the reference point). The pitch crest must stay within [0.05 deg, 2 deg] at 22 and 45 m/s
    /// and the roll must not vanish.
    /// </summary>
    public static void HoodMountImolaCurb(VehicleSpecs specs, ImportedTrack terrain)
    {
        Vector3 start = new(-395.51599f, 285.48383f, 0f);
        Vector3 heading = Vector3.Normalize(new Vector3(-.922112f, .386923f, 0f));
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(heading.Y, heading.X));
        terrain.TryQuery(in start, out TrackSurfaceSample road);
        const float ToDegrees = 180f / MathF.PI;
        foreach (float speed in new[] { 22f, 45f })
        {
            VehicleSimulator solver = new(new SimulationSetup(specs, terrain, terrain));
            PhysicsSession session = new(solver, new Coast(), rate: new SimulationRate(1000));
            session.ConfigureHoodMount(new RacingGame.Physics.Presentation.HoodMountSettings(), new Vector3(1.5f, 0f, .5f));
            session.Reset(new VehicleSpawn(start with { Z = road.HeightMeters + specs.CenterOfMassHeightMeters }, orientation, 0));
            for (int i = 0; i < 300; i++) session.Advance();
            ChassisContactScenarios.LinearVelocity.SetValue(solver, heading * speed);
            float pitchCrest = 0f, rollCrest = 0f;
            double pitchSquares = 0d;
            for (int i = 0; i < 400; i++)
            {
                RacingGame.Physics.Presentation.HoodMountPresentation mount = session.Advance().Vehicle.Presentation.HoodMount
                    ?? throw new InvalidOperationException("le support de caméra capot n'est pas publié");
                pitchCrest = MathF.Max(pitchCrest, MathF.Abs(mount.PitchRad));
                rollCrest = MathF.Max(rollCrest, MathF.Abs(mount.RollRad));
                pitchSquares += (double)mount.PitchRad * mount.PitchRad;
            }
            float pitchDeg = pitchCrest * ToDegrees;
            Console.WriteLine($"  Imola, vibreur, support capot ({speed:F0} m/s) : crête de tangage {pitchDeg:F3} deg, RMS {Math.Sqrt(pitchSquares / 400d) * ToDegrees:F3} deg, crête de roulis {rollCrest * ToDegrees:F3} deg");
            Require(pitchDeg >= .05f && pitchDeg <= 2.0001f, $"{speed:F0} m/s : crête de tangage {pitchDeg:F3} deg hors de [0,05 ; 2]");
            Require(rollCrest > 0f, $"{speed:F0} m/s : roulis nul au vibreur");
        }
    }

    private sealed class Coast : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => default;
    }
}
