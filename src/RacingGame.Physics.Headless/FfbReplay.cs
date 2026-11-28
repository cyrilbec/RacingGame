using System.Diagnostics;
using System.Globalization;
using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class FfbReplay
{
    internal const string Usage = "--ffb-replay trace.csv traitement.csv [--gain 0..100] [--filter-hz 35] "
        + "[--limit-percent 25] [--reference-nm 80] [--nominal-gain 1] [--sign 1] [--gain-ramp-ms 140]";
    private const string TracePrefix = "scenario,attempt,tick,time_seconds,valid,raw_torque_nm,left_pivot_nm,right_pivot_nm";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static int Run(string[] args)
    {
        if (args.Length < 2 || args.Length % 2 != 0)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        try
        {
            ForceFeedbackSettings settings = new();
            int gain = 100;
            for (int i = 2; i < args.Length; i += 2)
            {
                string value = args[i + 1];
                switch (args[i])
                {
                    case "--gain": gain = int.Parse(value, Invariant); break;
                    case "--sign": settings = settings with { Sign = int.Parse(value, Invariant) }; break;
                    case "--filter-hz": settings = settings with { FilterHertz = ParseFloat(value) }; break;
                    case "--limit-percent": settings = settings with { OutputLimit = ParseFloat(value) / 100f }; break;
                    case "--reference-nm": settings = settings with { ReferenceTorqueNm = ParseFloat(value) }; break;
                    case "--nominal-gain": settings = settings with { NominalGain = ParseFloat(value) }; break;
                    case "--gain-ramp-ms": settings = settings with { GainRampSeconds = ParseFloat(value) / 1000f }; break;
                    default: throw new ArgumentException($"Option inconnue {args[i]}.");
                }
            }
            if (gain is < 0 or > 100) throw new ArgumentException("Le gain doit être compris entre 0 et 100.");
            Replay(args[0], args[1], settings, gain);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }

    private static void Replay(string source, string destination, ForceFeedbackSettings settings, int gain)
    {
        ForceFeedbackProcessor processor = new(settings, gain);
        SimulatedForceFeedbackOutput output = new();
        using StreamReader input = File.OpenText(source);
        string? header = input.ReadLine();
        if (header != TracePrefix && !(header?.StartsWith(TracePrefix + ",", StringComparison.Ordinal) ?? false))
            throw new InvalidDataException("En-tête CSV de trace FFB invalide.");
        using StreamWriter writer = new(new FileStream(destination, FileMode.CreateNew));
        writer.WriteLine("scenario,attempt,tick,time_seconds,valid,raw_torque_nm,filtered_torque_nm,before_limit_nm,processed_torque_nm,simulated_percent,saturated,status,missed_samples");

        long previousAttempt = 0;
        long previousTick = -1;
        long origin = 0;
        long now = 0;
        int samples = 0;
        int validSamples = 0;
        int saturated = 0;
        int saturationEpisodes = 0;
        bool previousSaturated = false;
        double saturatedDurationSeconds = 0d, currentSaturationSeconds = 0d, longestSaturationSeconds = 0d;
        long previousTimestamp = -1;
        float peak = 0f;
        for (string? line = input.ReadLine(); line is not null; line = input.ReadLine())
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] row = line.Split(',', 9);
            if (row.Length < 8 || row[4] is not ("0" or "1"))
                throw new InvalidDataException($"Ligne de trace invalide à l’échantillon {samples + 1}.");
            long attempt = long.Parse(row[1], Invariant);
            long tick = long.Parse(row[2], Invariant);
            double time = double.Parse(row[3], Invariant);
            if (attempt < previousAttempt || attempt <= 0 || tick < 0 || !double.IsFinite(time) || time < 0)
                throw new InvalidDataException("Identifiant ou temps de trace invalide.");
            if (attempt != previousAttempt)
            {
                origin = checked(now + Stopwatch.Frequency / PhysicsSession.ReferenceFrequencyHz);
                previousTick = -1;
                previousSaturated = false;
                currentSaturationSeconds = 0d;
                previousTimestamp = -1;
            }
            long timestamp = checked(origin + (long)Math.Round(time * Stopwatch.Frequency));
            if (tick <= previousTick || timestamp < now)
                throw new InvalidDataException("Les pas et temps de trace doivent être ordonnés par essai.");
            previousTick = tick;
            previousAttempt = attempt;
            now = timestamp;
            float raw = ParseFloat(row[5]);
            SteeringTorqueSample sample = new(attempt, tick, now, row[4] == "1", raw, ParseFloat(row[6]), ParseFloat(row[7]));
            var point = processor.Update(sample, attempt, true, now, output);
            if (point.RawTorqueNm.HasValue) validSamples++;
            if (point.Saturated)
            {
                saturated++;
                if (!previousSaturated) saturationEpisodes++;
                double elapsed = previousTimestamp < 0 ? 0d : (timestamp - previousTimestamp) / (double)Stopwatch.Frequency;
                saturatedDurationSeconds += elapsed;
                currentSaturationSeconds += elapsed;
                longestSaturationSeconds = Math.Max(longestSaturationSeconds, currentSaturationSeconds);
            }
            else currentSaturationSeconds = 0d;
            previousSaturated = point.Saturated;
            previousTimestamp = timestamp;
            peak = Math.Max(peak, MathF.Abs(point.SentNormalized.GetValueOrDefault()));
            float? simulatedPercent = point.Status == ForceFeedbackStatus.ZeroGain ? 0f : point.SentNormalized * 100f;
            writer.WriteLine(string.Create(Invariant, $"{row[0]},{attempt},{tick},{time:R},{row[4]},{raw:R},{point.FilteredTorqueNm:R},{point.BeforeLimitNm:R},{point.ProcessedTorqueNm:R},{simulatedPercent:R},{(point.Saturated ? 1 : 0)},{point.Status},{point.MissedSamples}"));
            samples++;
        }
        if (samples == 0) throw new InvalidDataException("Trace FFB vide.");
        processor.Stop(now, output);
        double clipping = validSamples == 0 ? 0d : saturated / (double)validSamples;
        Console.WriteLine(string.Create(Invariant, $"{samples} lignes, saturation {clipping:P2} en {saturationEpisodes} épisode(s), {saturatedDurationSeconds * 1000d:0.0} ms au total (max {longestSaturationSeconds * 1000d:0.0} ms), pic de consigne {peak:P2}, plafond {settings.OutputLimit:P0}, constante du filtre {settings.FilterTimeConstantMs:0.00} ms."));
    }

    private static float ParseFloat(string value) => float.Parse(value, NumberStyles.Float, Invariant);
}
