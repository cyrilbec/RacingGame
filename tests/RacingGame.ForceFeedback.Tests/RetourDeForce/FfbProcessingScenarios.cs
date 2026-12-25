using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.ForceFeedback.Tests;

internal static class FfbProcessingScenarios
{
    private static readonly long Step = Stopwatch.Frequency / PhysicsSession.ReferenceFrequencyHz;

    public static void Verify()
    {
        foreach (int gain in new[] { 0, 25, 50, 100 })
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, ReferenceTorqueNm: 10f, OutputLimit: 0.5f,
                FilterHertz: 0f, GainRampSeconds: 0f), gain);
            ForceFeedbackTelemetry point = processor.Update(Sample(1, 1, Step, 8f), 1, true, Step, output);
            Close(output.Command, Math.Min(0.5f, 0.008f * gain), $"amplitude au gain {gain} %");
            Check(point.Saturated == (gain == 100), $"saturation au gain {gain} %");
            Check(point.MeasuredTorqueNm is null, "le mode simulé garde la mesure mécanique indisponible");
            if (gain == 0) Check(output.SendCount == 0, "0 % ne démarre pas d’effet");
        }
        FilterAndRamp();
        FilterIgnoresWallClock();
        SoftLock();
        RateConvergence();
        SafetyLifecycle();
        DiagnosticsHistory();
        DirectDriveProcessing();
    }

    /// <summary>
    /// True N·m without compression, one linear gain per physical component, no telemetry indicator read by the processor, steering
    /// mechanics of the vehicle only, and soft-lock damping.
    /// </summary>
    private static void DirectDriveProcessing()
    {
        ForceFeedbackSettings defaults = new();
        Check(defaults.FilterHertz == 0f && defaults.ReferenceTorqueNm == 12f && defaults.OutputLimit == 1f &&
              defaults.LateralGain == 1f && defaults.VerticalGain == 1f && defaults.LongitudinalGain == 1f && defaults.SteeringSystemGain == 1f && defaults.DetailGain == 1f && defaults.DirectDriveRevision == 2,
            "défauts DD : pas de lissage, 12 N·m, plafond à 100 %, tous les gains de composantes à 1");

        // True N·m: the command is linear in the torque up to the ceiling, then clamped.
        foreach (float torque in new[] { 1f, 3f, 6f, 9f, 11.9f })
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f), 100);
            processor.Update(Sample(1, 1, Step, torque), 1, true, Step, output);
            Close(output.Command, torque / 12f, $"consigne linéaire à {torque} N·m (aucune compression)");
        }
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f), 100);
            ForceFeedbackTelemetry clipped = processor.Update(Sample(1, 1, Step, 20f), 1, true, Step, output);
            Close(output.Command, 1f, "le plafond de sécurité écrête");
            Check(clipped.Saturated, "la saturation est signalée");
        }

        // Components: LateralNm, VerticalNm and LongitudinalNm each have one linear gain. The former synthetic components
        // (front saturation, rear slip, slip vibration, ABS pulses), their gains and the two bands were removed with their assertions.
        SteeringTorqueSample Components(long tick, float lateral = 0f, float vertical = 0f, float longitudinal = 0f,
            float angle = 0f, float speed = 30f) =>
            new SteeringTorqueSample(1, tick, Step * tick, true, lateral + vertical + longitudinal) with
            {
                HasComponents = true, LateralNm = lateral, VerticalNm = vertical, LongitudinalNm = longitudinal,
                SteeringWheelAngleRad = angle, SpeedMps = speed
            };
        float Mix(ForceFeedbackSettings settings, SteeringTorqueSample sample)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(settings with { NominalGain = 1f, GainRampSeconds = 0f }, 100);
            processor.Update(sample with { Tick = 1, Timestamp = Step }, 1, true, Step, output);
            return output.Command * settings.ReferenceTorqueNm;
        }
        SteeringTorqueSample parts = Components(1, lateral: 4f, vertical: 1f, longitudinal: 0.5f);
        Close(Mix(new(), parts), 4f + 1f + .5f, "à 1 partout, la consigne vaut exactement la somme des composantes (NominalGain x T)");
        Close(Mix(new(LateralGain: 0f), parts), 1f + .5f, "le gain latéral à zéro retire les efforts latéraux");
        Close(Mix(new(VerticalGain: 0f), parts), 4f + .5f, "le gain vertical à zéro retire la charge et la route");
        Close(Mix(new(LongitudinalGain: 0f), parts), 4f + 1f, "le gain longitudinal à zéro retire le freinage et la motricité");
        Close(Mix(new(LateralGain: 2f, VerticalGain: 3f, LongitudinalGain: .5f), parts), 8f + 3f + .25f, "gains linéaires par composante");
        Close(Mix(new(), new SteeringTorqueSample(1, 1, Step, true, 5f)), 5f, "un échantillon sans composantes compte comme latéral");
        foreach (float speed in new[] { 0f, 70f })
            Close(Mix(new(), parts with { SpeedMps = speed }), 4f + 1f + .5f, $"la vitesse publiée n’est jamais lue par le processeur ({speed} m/s)");
        foreach ((string name, ForceFeedbackSettings invalid) in new (string, ForceFeedbackSettings)[]
        {
            ("LateralGain", new() { LateralGain = 2.1f }), ("VerticalGain", new() { VerticalGain = 3.1f }),
            ("LongitudinalGain", new() { LongitudinalGain = float.NaN }), ("LateralGain négatif", new() { LateralGain = -.1f })
        })
        {
            bool refused = false;
            try { invalid.Validate(); }
            catch (ArgumentOutOfRangeException) { refused = true; }
            Check(refused, $"{name} hors bornes refusé");
        }

        // Steering mechanics: only the vehicle's own (physics.steering.system), opposed to the wheel motion, independent of the speed.
        float Mechanics(SteeringSystemSpecs? system, float speed, float omega)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f, FilterHertz: 0f), 100, system: system);
            ForceFeedbackTelemetry point = default;
            for (int tick = 1; tick <= 200; tick++)
                point = processor.Update(Components(tick, angle: omega * tick / PhysicsSession.ReferenceFrequencyHz, speed: speed),
                    1, true, Step * tick, output);
            return point.SteeringSystemNm.GetValueOrDefault();
        }
        SteeringSystemSpecs damper = new() { DampingNmsPerRad = .8f };
        float still = Mechanics(damper, 0f, 5f), fast = Mechanics(damper, 70f, 5f), reverse = Mechanics(damper, 30f, -5f);
        Console.WriteLine($"  mécanique de direction (amortissement 0,8 N·m·s/rad) à 5 rad/s : {still:F2} N·m à l’arrêt, {fast:F2} N·m à 250 km/h");
        Check(MathF.Abs(still + 4f) < .1f && MathF.Abs(fast - still) < 1e-4f, "l’amortissement du véhicule est visqueux et ne dépend pas de la vitesse du véhicule");
        Check(reverse > 3.9f, "la mécanique s’oppose au mouvement dans les deux sens");
        Close(Mechanics(null, 0f, 5f), 0f, "aucune mécanique de direction sans bloc physics.steering.system");
        Close(Mechanics(damper, 0f, 0f), 0f, "aucun effet sans mouvement du volant");

        // Soft lock: damping against the rebound, independent of the global gain and bounded by the ceiling.
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f, SoftLockRampRadians: .06f, FilterHertz: 0f), 100);
            // The published angle stays at the vehicle lock (3 rad here): only the excess moves.
            float into = 0f, away = 0f;
            for (int tick = 1; tick <= 100; tick++)
            {
                SteeringTorqueSample sample = Components(tick, angle: 3f) with { SteeringLockExcessRad = .0002f * tick };
                processor.Update(sample, 1, true, Step * tick, output);
                into = output.Command;
            }
            ForceFeedbackProcessor second = new(new(NominalGain: 1f, GainRampSeconds: 0f, SoftLockRampRadians: .06f, FilterHertz: 0f), 100);
            for (int tick = 1; tick <= 100; tick++)
            {
                SteeringTorqueSample sample = Components(tick, angle: 3f) with { SteeringLockExcessRad = .02f + .0002f * (100 - tick) };
                second.Update(sample, 1, true, Step * tick, output);
                away = output.Command;
            }
            Check(into < away && into < 0f, "la butée freine le volant qui y entre et retient moins celui qui s’en éloigne");
        }

        // Weight, mechanics gain, detail gain (complementary bands) and optional smoothing.
        float Run(ForceFeedbackSettings settings, SteeringSystemSpecs? system, Func<long, SteeringTorqueSample> sample, int ticks, out float peakAfterStep)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(settings with { GainRampSeconds = 0f }, 100, system: system);
            float last = 0f;
            peakAfterStep = 0f;
            for (int tick = 1; tick <= ticks; tick++)
            {
                processor.Update(sample(tick), 1, true, Step * tick, output);
                last = output.Command * settings.ReferenceTorqueNm;
                if (tick == ticks / 2 + 1) peakAfterStep = MathF.Max(peakAfterStep, MathF.Abs(last));
            }
            return last;
        }
        float rate = PhysicsSession.ReferenceFrequencyHz;
        SteeringTorqueSample Moving(long tick) => Components(tick, lateral: 3f, vertical: 1f, longitudinal: .5f, angle: 5f * tick / rate);
        float weight = .19f;
        float full = Run(new(NominalGain: weight), damper, Moving, 200, out _);
        Close(full, weight * 4.5f - .8f * 5f, "à gains 1 et sans lissage, consigne = NominalGain x T + SteeringSystemNm (mécanique hors poids)");
        Close(Run(new(NominalGain: weight, SteeringSystemGain: 0f), damper, Moving, 200, out _), weight * 4.5f, "le gain de mécanique à zéro retire la mécanique de direction");
        Close(Run(new(NominalGain: weight, SteeringSystemGain: 2f), damper, Moving, 200, out _), weight * 4.5f - 1.6f * 5f, "le gain de mécanique est linéaire");

        // Detail gain: a steady torque (no content above the cut-off) is untouched, a step is amplified at its edge, band sum = T.
        SteeringTorqueSample Step5(long tick) => Components(tick, lateral: tick <= 200 ? 0f : 2f);
        float steady3 = Run(new(NominalGain: 1f, DetailGain: 3f), null, Step5, 400, out float peak3);
        float steady0 = Run(new(NominalGain: 1f, DetailGain: 0f), null, Step5, 400, out float peak0);
        Run(new(NominalGain: 1f, DetailGain: 1f), null, Step5, 400, out float peak1);
        Console.WriteLine($"  détails : valeur au premier pas d’un échelon de 2 N·m = {peak0:F2} (gain 0), {peak1:F2} (1), {peak3:F2} (3) ; régime établi {steady0:F2} / {steady3:F2}");
        Close(steady3, 2f, "le gain de détails ne change pas le régime établi (bande basse seule)");
        Close(steady0, 2f, "le gain de détails à zéro conserve la bande basse");
        Close(peak1, 2f, "à 1 la consigne suit l’échelon exactement (somme des bandes = T)");
        Check(peak0 < 1f && MathF.Abs(peak3 - (2f + 2f * (2f - peak0))) < .01f && peak3 > peak1 && peak1 > peak0, "le gain de détails amplifie linéairement le front (bande haute) seulement");
        Close(Run(new(NominalGain: 1f, DetailGain: 3f), null, t => Components(t, lateral: 5f), 100, out _), 5f, "un couple constant n’a pas de bande haute");

        // Optional smoothing: off by default, a low-pass when set, still unity gain at steady state.
        float smoothed = Run(new(NominalGain: 1f, FilterHertz: 10f), null, Step5, 400, out float peakSmooth);
        Check(peakSmooth < 1f && MathF.Abs(smoothed - 2f) < .05f, "le lissage facultatif retarde le front sans changer le régime établi");
        foreach ((string name, ForceFeedbackSettings invalid) in new (string, ForceFeedbackSettings)[]
        {
            ("DetailGain", new() { DetailGain = 3.1f }), ("SteeringSystemGain", new() { SteeringSystemGain = 2.1f }),
            ("Lissage au-delà de 100 Hz", new() { FilterHertz = 101f })
        })
        {
            bool refused = false;
            try { invalid.Validate(); }
            catch (ArgumentOutOfRangeException) { refused = true; }
            Check(refused, $"{name} hors bornes refusé");
        }
    }

    private static void RateConvergence()
    {
        float baseline = float.NaN;
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            SimulationRate rate = new(hz);
            int sub = rate.SubStepsPerBatch;
            long step = (long)Math.Round(Stopwatch.Frequency * rate.StepSeconds * sub);
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, ReferenceTorqueNm: 10f, OutputLimit: .5f,
                FilterHertz: 35f, GainRampSeconds: .1f), 100, rate);
            ForceFeedbackTelemetry point = default;
            for (int tick = 1; tick <= rate.BatchFrequencyHz; tick++)
                point = processor.Update(Sample(1, tick * sub, step * tick, 8f), 1, true, step * tick, output);
            Check(point.FilteredTorqueNm is > 7.99f and < 8.01f && Math.Abs(output.Command - .5f) < .001f,
                $"filtre et rampe doivent converger à 400/800/1000/2000 Hz (échec à {hz} Hz)");
            if (float.IsNaN(baseline)) baseline = output.Command;
            else Check(Math.Abs(output.Command - baseline) < .001f, $"sortie FFB divergente à {hz} Hz");
            Console.WriteLine($"  traitement FFB {hz} Hz : couple filtré {point.FilteredTorqueNm:F4} N·m, consigne {output.Command:P3}");
        }
    }

    /// <summary>Beyond the vehicle lock a restoring torque, independent of the global gain, holds the wheel.</summary>
    private static void SoftLock()
    {
        foreach (int sign in new[] { 1, -1 })
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, ReferenceTorqueNm: 10f, OutputLimit: 0.5f, Sign: sign,
                FilterHertz: 0f, GainRampSeconds: 0f, SoftLockRampRadians: 0.06f), 30);
            long tick = 0;
            // Each value is held until the wheel speed has died out: only the spring remains.
            float Send(float torque, float excess)
            {
                for (int held = 0; held < 100; held++)
                {
                    tick++;
                    processor.Update(new SteeringTorqueSample(1, tick, Step * tick, true, torque, SteeringLockExcessRad: excess),
                        1, true, Step * tick, output);
                }
                return output.Command;
            }

            Close(Send(4f, 0f), sign * 0.12f, $"sans dépassement, seul le couple pondéré par le gain sort (signe {sign})");
            Close(Send(0f, 0.03f), -sign * 0.25f, $"mi-rampe de butée logicielle indépendante du gain (signe {sign})");
            Close(Send(0f, 0.5f), -sign * 0.5f, $"butée logicielle au plafond à droite (signe {sign})");
            Close(Send(0f, -0.5f), sign * 0.5f, $"butée logicielle au plafond à gauche (signe {sign})");
            Close(Send(4f, 0.03f), sign * (0.12f - 0.25f), $"butée logicielle ajoutée au couple du véhicule (signe {sign})");
        }

        SimulatedForceFeedbackOutput disabled = new();
        ForceFeedbackProcessor off = new(new(NominalGain: 1f, ReferenceTorqueNm: 10f, OutputLimit: 0.5f, FilterHertz: 0f,
            GainRampSeconds: 0f, SoftLockRampRadians: 0f));
        off.Update(new SteeringTorqueSample(1, 1, Step, true, 0f, SteeringLockExcessRad: 1f), 1, true, Step, disabled);
        Close(disabled.Command, 0f, "une rampe nulle désactive la butée logicielle");
    }

    /// <summary>
    /// The filters (detail band, smoothing) run on the simulated time between samples: the same samples published with regular wall-clock
    /// timestamps or in catch-up bursts (many samples a few ticks of the clock apart, then a gap) give the same filtered output.
    /// </summary>
    private static void FilterIgnoresWallClock()
    {
        const int samples = 80, burst = 8;
        float[] Run(Func<int, long> stamp)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f, FilterHertz: 35f, DetailGain: 2f), 100);
            float[] filtered = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                long tick = i + 1, now = stamp(i);
                float torque = 6f * MathF.Sin(.37f * i) + (i % 7 == 0 ? 3f : 0f);
                filtered[i] = processor.Update(Sample(1, tick, now, torque), 1, true, now, output).FilteredTorqueNm.GetValueOrDefault();
            }
            return filtered;
        }
        float[] regular = Run(i => Step * (i + 1)), bursts = Run(i => Step * burst * (i / burst + 1) + (i % burst));
        for (int i = 0; i < samples; i++)
            Check(regular[i] == bursts[i], $"filtre sur l'horloge murale : échantillon {i}, {regular[i]} en cadence régulière contre {bursts[i]} en rafales");
    }

    private static void FilterAndRamp()
    {
        SimulatedForceFeedbackOutput output = new();
        ForceFeedbackProcessor filter = new(new(NominalGain: 1f, ReferenceTorqueNm: 12f, OutputLimit: 1f, Sign: -1,
            FilterHertz: 35f, GainRampSeconds: 0f));
        filter.Update(Sample(1, 1, Step, 0f), 1, true, Step, output);
        float alpha = 1f - MathF.Exp(-2f * MathF.PI * 35f * (float)(Step / (double)Stopwatch.Frequency));
        ForceFeedbackTelemetry response = filter.Update(Sample(1, 2, 2 * Step, 4f), 1, true, 2 * Step, output);
        Close(response.FilteredTorqueNm.GetValueOrDefault(), 4f * alpha, "premier pas du filtre à 35 Hz");
        Close(output.Command, -4f * alpha / 12f, "inversion du signe");
        var next = filter.Update(Sample(1, 3, 3 * Step, 4f), 1, true, 3 * Step, output);
        float threshold = 4f * (1f - MathF.Exp(-1f));
        Check(response.FilteredTorqueNm < threshold && next.FilteredTorqueNm >= threshold,
            "le filtre à 35 Hz atteint 63,2 % après deux pas, soit 5 ms sur la grille à 400 Hz");

        ForceFeedbackProcessor gain = new(new(NominalGain: 1f, ReferenceTorqueNm: 10f, OutputLimit: 0.5f, FilterHertz: 0f,
            GainRampSeconds: 0.1f));
        for (int tick = 1; tick <= 50; tick++)
            gain.Update(Sample(1, tick, Step * tick, 4f), 1, true, Step * tick, output);
        Close(output.Command, 0.4f, "gain nominal après la rampe");
        gain.GlobalGainPercent = 50;
        gain.Update(Sample(1, 51, 51 * Step, 4f), 1, true, 51 * Step, output);
        Check(output.Command is > 0.2f and < 0.4f, "gain progressif appliqué en direct");
        gain.GlobalGainPercent = 0;
        ForceFeedbackTelemetry muted = gain.Update(null, 1, true, 52 * Step, output);
        Check(output.Command == 0f && muted.Status == ForceFeedbackStatus.ZeroGain && !muted.SentNormalized.HasValue,
            "zero immédiat même sans nouveau pas physique");
    }

    private static void SafetyLifecycle()
    {
        SimulatedForceFeedbackOutput output = new();
        ForceFeedbackProcessor processor = new(new(FilterHertz: 0f, GainRampSeconds: 0f));
        processor.Update(Sample(1, 1, Step, 5f), 1, true, Step, output);
        Check(output.Command > 0f, "démarrage simulé");
        ForceFeedbackTelemetry focusLost = processor.Update(null, 1, true, 2 * Step, output, focused: false);
        Check(output.Command == 0f && focusLost.Status == ForceFeedbackStatus.Unfocused && !focusLost.SentNormalized.HasValue,
            "perte de focus et invalidation de la consigne");
        processor.Update(null, 1, true, 3 * Step, output);
        Check(output.Command == 0f, "la reprise de focus attend un nouveau pas");
        processor.Update(Sample(1, 4, 4 * Step, 5f), 1, true, 4 * Step, output);
        Check(output.Command > 0f, "reprise avec un échantillon frais");

        ForceFeedbackTelemetry stale = processor.Update(null, 1, true, 40 * Step, output);
        Check(output.Command == 0f && stale.Status == ForceFeedbackStatus.Stale && stale.RawTorqueNm is null,
            "coupure et invalidation du signal périmé");
        processor.Update(Sample(1, 41, 41 * Step, 5f), 1, true, 41 * Step, output);
        Check(output.Command > 0f, "reprise après un flux périmé");
        processor.Update(Sample(1, 42, 42 * Step, 5f), 1, true, 42 * Step, output, permitSend: _ => false);
        Check(output.Command == 0f, "reset concurrent avant l’envoi");
        long sends = output.SendCount;
        processor.Update(Sample(1, 43, 43 * Step, 5f), 2, true, 43 * Step, output);
        Check(output.SendCount == sends, "un échantillon en attente d’un ancien essai ne réarme pas la sortie");
        processor.Update(Sample(2, 1, 44 * Step, -3f), 2, true, 44 * Step, output);
        Check(output.Command < 0f, "le nouvel essai réarme la sortie");

        output.Status = ForceFeedbackStatus.AcquisitionLost;
        var lost = processor.Update(Sample(2, 2, 45 * Step, -3f), 2, true, 45 * Step, output);
        Check(output.Command == 0f && lost.Status == ForceFeedbackStatus.AcquisitionLost,
            "perte d’acquisition avec zéro simulé");
        output.Status = ForceFeedbackStatus.Ready;
        processor.Update(Sample(2, 3, 46 * Step, 2f), 2, true, 46 * Step, output);
        processor.Stop(47 * Step, output);
        Check(output.Command == 0f, "arrêt de session");
        output.Status = ForceFeedbackStatus.Disabled;
        sends = output.SendCount;
        var disabled = processor.Update(Sample(2, 4, 48 * Step, 2f), 2, true, 48 * Step, output);
        Check(disabled.RawTorqueNm == 2f && disabled.Status == ForceFeedbackStatus.Disabled && output.SendCount == sends,
            "diagnostic et gain disponibles lorsque le FFB est désactivé");

        TestOutput faulting = new();
        var failure = new ForceFeedbackProcessor(new(GainRampSeconds: 0f))
            .Update(Sample(1, 1, Step, 2f), 1, true, Step, faulting);
        Check(failure.Status == ForceFeedbackStatus.OutputFault && faulting.Stopped && failure.SentNormalized is null,
            "une écriture échouée tente l’arrêt de l’effet");

        bool authorized = true;
        var interrupted = new TestOutput(() => { authorized = false; return true; });
        var inFlight = new ForceFeedbackProcessor(new(GainRampSeconds: 0f))
            .Update(Sample(1, 1, Step, 2f), 1, true, Step, interrupted, permitSend: _ => authorized);
        Check(inFlight.Status == ForceFeedbackStatus.Resetting && interrupted.Stopped && inFlight.SentNormalized is null,
            "un reset intervenu pendant l’envoi coupe l’effet avant de publier le diagnostic");

        var measured = new TestOutput(() => true, 1.23f);
        var measuring = new ForceFeedbackProcessor(new(GainRampSeconds: 0f));
        var live = measuring.Update(Sample(1, 1, Step, 2f), 1, true, Step, measured);
        var expired = measuring.Update(null, 1, true, 40 * Step, measured);
        Check(live.MeasuredTorqueNm == 1.23f && expired.MeasuredTorqueNm is null,
            "mesure mécanique distincte de la consigne et absente si périmée");
    }

    private static void DiagnosticsHistory()
    {
        ForceFeedbackHistory history = new(2);
        for (int tick = 1; tick <= 3; tick++)
            history.Publish(new(tick, 1, tick, 2f, 2f, 2f, 2f, null, false, 1f, ForceFeedbackStatus.Disabled, 0, 0f));
        Span<ForceFeedbackTelemetry> copy = stackalloc ForceFeedbackTelemetry[3];
        Check(history.CopyLatest(copy) == 2 && copy[0].Tick == 2 && copy[1].Tick == 3, "historique borné et chronologique");
    }

    private static SteeringTorqueSample Sample(long attempt, long tick, long timestamp, float torque) =>
        new(attempt, tick, timestamp, true, torque);

    private static void Close(float actual, float expected, string what) =>
        Check(MathF.Abs(actual - expected) < 1e-5f, $"{what} ({actual} au lieu de {expected})");

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class TestOutput(Func<bool>? send = null, float? measuredTorqueNm = null) : IForceFeedbackOutput
    {
        public ForceFeedbackStatus Status => ForceFeedbackStatus.Ready;
        public float? MeasuredTorqueNm => measuredTorqueNm;
        public bool Stopped { get; private set; }
        public bool TrySend(float normalized) => send?.Invoke() ?? false;
        public void StopForce() => Stopped = true;
    }
}
