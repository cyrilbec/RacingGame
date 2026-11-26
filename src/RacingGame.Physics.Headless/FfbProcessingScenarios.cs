using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class FfbProcessingScenarios
{
    private static readonly long Step = Stopwatch.Frequency / PhysicsSession.DefaultFrequencyHz;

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
        SoftLock();
        RateConvergence();
        SafetyLifecycle();
        DiagnosticsHistory();
        DirectDriveProcessing();
    }

    /// <summary>Two bands, true N·m without compression, speed dependent damping, rear release and soft-lock damping.</summary>
    private static void DirectDriveProcessing()
    {
        ForceFeedbackSettings defaults = new();
        Check(defaults.FilterHertz == 0f && defaults.ReferenceTorqueNm == 12f && defaults.OutputLimit == 1f &&
              defaults.FrictionNm == 0f, "défauts DD : pas de filtre global, 12 N·m, plafond à 100 %, frottement nul");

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

        // Bands: each has its own gain; the road and slip vibration are in the high band.
        SteeringTorqueSample Components(long tick, float alignment = 0f, float road = 0f, float saturation = 0f,
            float rear = 0f, float longitudinal = 0f, float angle = 0f, float speed = 30f, float rearActivation = 0f) =>
            new SteeringTorqueSample(1, tick, Step * tick, true, alignment + road) with
            {
                HasComponents = true, AlignmentNm = alignment, RoadNm = road, FrontSaturationNm = saturation,
                RearSlipNm = rear, LongitudinalSlipNm = longitudinal, SteeringWheelAngleRad = angle, SpeedMps = speed,
                RearSlipActivation01 = rearActivation
            };
        float Mix(ForceFeedbackSettings settings, SteeringTorqueSample sample)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(settings with { NominalGain = 1f, GainRampSeconds = 0f, LowBandLeadSeconds = 0f }, 100);
            processor.Update(sample with { Tick = 1, Timestamp = Step }, 1, true, Step, output);
            return output.Command * settings.ReferenceTorqueNm;
        }
        SteeringTorqueSample cues = Components(1, alignment: 4f, road: 1f, saturation: -2f, rear: -1f, longitudinal: 0.5f);
        Close(Mix(new(), cues), 4f + 1f - 2f * .6f - 1f + .5f, "mélange par défaut des cinq composantes");
        Close(Mix(new(HighBandGain: 0f), cues), 4f - 2f * .6f - 1f, "la bande haute à zéro retire la route et la vibration");
        Close(Mix(new(LowBandGain: 0f), cues), 1f + .5f, "la bande basse à zéro retire l’alignement et les anticipations");
        Close(Mix(new(FrontSaturationGain: 0f, RearSlipGain: 0f), cues), 4f + 1f + .5f, "gains de saturation et de décrochage à zéro");
        Close(Mix(new(AlignmentGain: 2f, RoadGain: 0f, LongitudinalSlipGain: 0f), cues), 8f - 2f * .6f - 1f, "gains par composante");

        // ABS pulses: true N·m at the wheel (not scaled by the nominal gain), own gain, bounded by the ceiling.
        float AbsMix(ForceFeedbackSettings settings, float absNm)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(settings with { GainRampSeconds = 0f, LowBandLeadSeconds = 0f }, 100);
            processor.Update(Components(1) with { AbsNm = absNm, Tick = 1, Timestamp = Step }, 1, true, Step, output);
            return output.Command * settings.ReferenceTorqueNm;
        }
        Close(AbsMix(new(), 2f), 2f, "la composante ABS n’est pas multipliée par le gain nominal (0,19)");
        Close(AbsMix(new(AbsGain: 0f), 2f), 0f, "AbsGain à zéro annule la composante ABS");
        Close(AbsMix(new(AbsGain: 2f), 2f), 4f, "AbsGain à 2 double la composante ABS");
        Close(AbsMix(new(AbsGain: 1f, HighBandGain: 0f), 2f), 2f, "la bande haute à zéro ne retire pas l’ABS (gain propre)");
        Close(AbsMix(new(AbsGain: 5f), 20f), 12f, "le plafond s’applique à la composante ABS");
        foreach (float invalid in new[] { -0.1f, 5.1f, float.NaN })
        {
            bool refused = false;
            try { (new ForceFeedbackSettings() with { AbsGain = invalid }).Validate(); }
            catch (ArgumentOutOfRangeException) { refused = true; }
            Check(refused, $"AbsGain {invalid} hors bornes refusé");
        }

        // Damping from the wheel speed: stronger when slow, weaker when fast, released when the rear steps out.
        float Damping(float speed, float rearActivation, float omega)
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f, InertiaKgM2: 0f, FilterHertz: 0f), 100);
            ForceFeedbackTelemetry point = default;
            for (int tick = 1; tick <= 200; tick++)
                point = processor.Update(Components(tick, angle: omega * tick / PhysicsSession.DefaultFrequencyHz, speed: speed,
                    rearActivation: rearActivation), 1, true, Step * tick, output);
            return point.EffectsNm.GetValueOrDefault();
        }
        float slow = Damping(0f, 0f, 5f), fast = Damping(70f, 0f, 5f), released = Damping(0f, 1f, 5f);
        Console.WriteLine($"  amortissement simulé à 5 rad/s : {slow:F2} N·m à l’arrêt, {fast:F2} N·m à 250 km/h, {released:F2} N·m arrière décroché");
        Check(slow < -3.5f && fast > slow * .45f && fast < -.5f, "l’amortissement doit être plus fort à l’arrêt qu’à grande vitesse");
        Check(MathF.Abs(released) < .25f * MathF.Abs(slow), "l’amortissement doit baisser fortement quand l’arrière décroche");
        Check(Damping(0f, 0f, -5f) > 3.5f, "l’amortissement s’oppose au mouvement dans les deux sens");
        Close(Damping(0f, 0f, 0f), 0f, "aucun effet simulé sans mouvement du volant");

        // Soft lock: damping against the rebound, independent of the global gain and bounded by the ceiling.
        {
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(NominalGain: 1f, GainRampSeconds: 0f, SoftLockRampRadians: .06f, FilterHertz: 0f), 100);
            float into = 0f, away = 0f;
            for (int tick = 1; tick <= 100; tick++)
            {
                SteeringTorqueSample sample = Components(tick, angle: 3f + .01f * tick) with { SteeringLockExcessRad = .02f };
                processor.Update(sample, 1, true, Step * tick, output);
                into = output.Command;
            }
            ForceFeedbackProcessor second = new(new(NominalGain: 1f, GainRampSeconds: 0f, SoftLockRampRadians: .06f, FilterHertz: 0f), 100);
            for (int tick = 1; tick <= 100; tick++)
            {
                SteeringTorqueSample sample = Components(tick, angle: 3f - .01f * tick) with { SteeringLockExcessRad = .02f };
                second.Update(sample, 1, true, Step * tick, output);
                away = output.Command;
            }
            Check(into < away && into < 0f, "la butée freine le volant qui y entre et retient moins celui qui s’en éloigne");
        }
    }

    private static void RateConvergence()
    {
        float baseline = float.NaN;
        foreach (int hz in new[] { 400, 800, 1000, 4000 })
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
                $"filtre et rampe doivent converger à 400/800/1000/4000 Hz (échec à {hz} Hz)");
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
            float Send(float torque, float excess)
            {
                tick++;
                processor.Update(new SteeringTorqueSample(1, tick, Step * tick, true, torque, SteeringLockExcessRad: excess),
                    1, true, Step * tick, output);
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
