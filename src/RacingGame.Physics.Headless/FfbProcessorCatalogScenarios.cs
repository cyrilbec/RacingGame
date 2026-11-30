using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class FfbProcessorCatalogScenarios
{
    private static readonly long Step = Stopwatch.Frequency / PhysicsSession.ReferenceFrequencyHz;

    public static void Verify()
    {
        ForceFeedbackProcessorCatalog catalog = ForceFeedbackProcessorCatalog.CreateDefault();
        ForceFeedbackProcessorDescriptor physical = ForceFeedbackProcessorCatalog.Physical;
        Check(ReferenceEquals(catalog.Resolve("inconnu"), physical), "identifiant inconnu : repli sur Physical");
        Check(ReferenceEquals(catalog.Resolve(null), physical) && ReferenceEquals(catalog.Resolve(""), physical),
            "identifiant nul ou vide : repli sur Physical");
        Check(catalog.Entries.Count == 1 && ReferenceEquals(catalog.Entries[0], physical), "catalogue par défaut : Physical seul, en premier");
        Check(ForceFeedbackProcessorCatalog.DefaultId == "physique" && physical.Id == "physique" && physical.UsesMixSettings,
            "identifiant par défaut « physique », réglages de mélange utilisés");
        ThrowsArgument(() => catalog.Register(new("physique", "Doublon", false, physical.Create)), "enregistrement d’un identifiant déjà présent");
        ThrowsArgument(() => catalog.Register(new(" ", "Vide", false, physical.Create)), "enregistrement d’un identifiant blanc");
        Check(ReferenceEquals(ForceFeedbackProcessorCatalog.Physical, physical), "Physical est une instance unique");

        ForceFeedbackSettings settings = new(GainRampSeconds: 0f);
        SimulationRate rate = default;
        Check(EquivalentTrace(settings, rate), "Physical.Create rejoue une trace identique au bit à new ForceFeedbackProcessor");

        RecordingProcessor recorder = null!;
        ForceFeedbackProcessorDescriptor custom = new("enregistreur", "Enregistreur", false,
            (s, g, r, sys) => recorder = new RecordingProcessor());
        catalog.Register(custom);
        Check(ReferenceEquals(catalog.Resolve("enregistreur"), custom), "identifiant enregistré résolu vers son descripteur");
        Check(catalog.Entries.Count == 2 && ReferenceEquals(catalog.Entries[1], custom), "ordre d’enregistrement conservé");
        Check(ReferenceEquals(catalog.Resolve("ENREGISTREUR"), physical), "comparaison d’identifiant ordinale (sensible à la casse)");

        IForceFeedbackProcessor processor = catalog.Resolve("enregistreur").Create(settings, 100, rate, null);
        SimulatedForceFeedbackOutput output = new();
        processor.Update(Sample(1, 1, Step, 2f), 1, true, Step, output);
        processor.Update(null, 1, true, 2 * Step, output, focused: true, permitSend: _ => true);
        processor.Update(Sample(1, 3, 3 * Step, 2f), 1, true, 3 * Step, output);
        ForceFeedbackTelemetry stopped = processor.Stop(4 * Step, output);
        Check(recorder.Updates == 3 && recorder.Stops == 1, $"appels par l’interface : {recorder.Updates} Update et {recorder.Stops} Stop (3 et 1 attendus)");
        Check(stopped.Status == ForceFeedbackStatus.Disabled && stopped.Timestamp == 4 * Step, "télémétrie du processeur enregistré renvoyée par l’interface");
    }

    /// <summary>Same trace through the catalog entry and through the constructor: telemetry and output command equal bit for bit.</summary>
    private static bool EquivalentTrace(ForceFeedbackSettings settings, SimulationRate rate)
    {
        ForceFeedbackProcessor direct = new(settings, 100, rate, null);
        IForceFeedbackProcessor viaCatalog = ForceFeedbackProcessorCatalog.Physical.Create(settings, 100, rate, null);
        SimulatedForceFeedbackOutput outputDirect = new(), outputCatalog = new();
        for (int tick = 1; tick <= 400; tick++)
        {
            float torque = 6f * MathF.Sin(tick * 0.07f) + 0.5f * MathF.Sin(tick * 0.9f);
            SteeringTorqueSample? candidate = tick % 5 == 0 ? null : Sample(1, tick, tick * Step, torque);
            long now = tick * Step;
            ForceFeedbackTelemetry a = direct.Update(candidate, 1, true, now, outputDirect);
            ForceFeedbackTelemetry b = viaCatalog.Update(candidate, 1, true, now, outputCatalog);
            if (!a.Equals(b) || BitsOf(outputDirect.Command) != BitsOf(outputCatalog.Command) || outputDirect.SendCount != outputCatalog.SendCount)
                return false;
        }
        return direct.Stop(401 * Step, outputDirect).Equals(viaCatalog.Stop(401 * Step, outputCatalog));
    }

    private static int BitsOf(float value) => BitConverter.SingleToInt32Bits(value);

    private static SteeringTorqueSample Sample(long attempt, long tick, long timestamp, float torque) =>
        new(attempt, tick, timestamp, true, torque);

    private static void ThrowsArgument(Action action, string what)
    {
        try
        {
            action();
        }
        catch (ArgumentException)
        {
            return;
        }
        throw new InvalidOperationException($"{what} : ArgumentException attendue");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Counts the calls received through <see cref="IForceFeedbackProcessor"/>.</summary>
    private sealed class RecordingProcessor : IForceFeedbackProcessor
    {
        public int GlobalGainPercent { get; set; } = 100;
        public int Updates { get; private set; }
        public int Stops { get; private set; }

        public ForceFeedbackTelemetry Update(SteeringTorqueSample? candidate, long attempt, bool running, long now,
            IForceFeedbackOutput output, bool focused = true, Func<long, bool>? permitSend = null)
        {
            Updates++;
            return new(now, attempt, 0, null, null, null, null, null, false, 0f, ForceFeedbackStatus.Ready, 0, null);
        }

        public ForceFeedbackTelemetry Stop(long now, IForceFeedbackOutput output)
        {
            Stops++;
            return new(now, 0, 0, null, null, null, null, null, false, 0f, ForceFeedbackStatus.Disabled, 0, null);
        }
    }
}
