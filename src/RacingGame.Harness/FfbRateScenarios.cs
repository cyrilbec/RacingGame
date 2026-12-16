using RacingGame.Physics;
using System.Diagnostics;
using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Fréquence FFB : <see cref="ForceFeedbackRate"/>, file de lots et lecture décimée du couple.</summary>
public static class FfbRateScenarios
{
    private const int ToneHz = 19;
    private const double ToneAmplitudeNm = 1.5, OffsetNm = 2d;

    public static void Rate()
    {
        Check(ForceFeedbackRate.DefaultFrequencyHz == 360 && default(ForceFeedbackRate).FrequencyHz == 360
            && new ForceFeedbackRate(500).FrequencyHz == 500, "défaut à 360 Hz, y compris default(ForceFeedbackRate)");
        Check(ForceFeedbackRate.SupportedFrequenciesHz.SequenceEqual([360, 500, 1000]), "choix 360, 500 et 1 000 Hz");
        foreach (int invalid in new[] { 0, -1, 250, 400, 720, 2000, 4000 })
        {
            bool refused = false;
            try { _ = new ForceFeedbackRate(invalid); }
            catch (ArgumentOutOfRangeException) { refused = true; }
            Check(refused, $"{invalid} Hz hors liste doit être refusé");
        }

        foreach (int physicsHz in new[] { 400, 800, 1000, 2000 })
            foreach (int ffbHz in new[] { 360, 500, 1000 })
            {
                SimulationRate physics = new(physicsHz);
                ForceFeedbackRate ffb = new(ffbHz);
                int expected = Math.Min(ffbHz, physics.BatchFrequencyHz);
                Check(ffb.EffectiveFrequencyHz(physics) == expected, $"fréquence effective physique {physicsHz} Hz, FFB {ffbHz} Hz : {ffb.EffectiveFrequencyHz(physics)} au lieu de {expected}");
                Check(ffb.FollowsBatches(physics) == (expected == physics.BatchFrequencyHz),
                    $"FollowsBatches physique {physicsHz} Hz, FFB {ffbHz} Hz");
            }
        Check(new ForceFeedbackRate(1000).FollowsBatches(new SimulationRate(2000)) && !new ForceFeedbackRate(360).FollowsBatches(new SimulationRate(1000))
            && !new ForceFeedbackRate(360).FollowsBatches(new SimulationRate(400)) && new ForceFeedbackRate(1000).FollowsBatches(new SimulationRate(400)),
            "suit les lots à 1 000 Hz FFB, pas à 360 Hz (physique 400 ou 1 000 Hz)");
    }

    /// <summary>Lecture à 360 Hz sur 2 s : tous les lots comptés une fois, aucun sauté, moyenne et composante à 19 Hz conservées.</summary>
    public static void Decimation()
    {
        foreach (int hz in new[] { 400, 2000 })
        {
            SimulationRate rate = new(hz);
            KnownSolver solver = new(rate, t => OffsetNm + ToneAmplitudeNm * Math.Sin(2d * Math.PI * ToneHz * t));
            VirtualClock clock = new();
            PhysicsSession session = new(solver, solver, rate: rate) { Clock = clock };
            session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
            session.TryReadSteeringTorqueMean(1, out _); // le lot du reset

            int batchHz = rate.BatchFrequencyHz, batches = batchHz * 2;
            SimulatedForceFeedbackOutput output = new();
            ForceFeedbackProcessor processor = new(new(GainRampSeconds: 0f, FilterHertz: 0f), 100, rate);
            List<(double Time, double Torque, int Batches)> reads = [];
            double publishedSum = 0d;
            long readBatches = 0, previousTick = 0, tickSum = 0;
            ForceFeedbackTelemetry point = default;
            int next = 1;
            for (int b = 1; b <= batches; b++)
            {
                Advance(session, clock);
                Check(session.TryReadSteeringTorque(out SteeringTorqueSample published), "lot publié");
                publishedSum += published.SteeringWheelTorqueNm;
                bool last = b == batches;
                if (!last && (long)b * 360 < (long)next * batchHz) continue;
                if (!session.TryReadSteeringTorqueMean(1, out SteeringTorqueSample mean)) { Check(last, "lecture sans lot"); continue; }
                next++;
                readBatches += mean.Batches;
                tickSum += mean.Tick - previousTick;
                previousTick = mean.Tick;
                reads.Add(((mean.Tick / (double)rate.FrequencyHz) - (mean.Batches - 1) * .5d / batchHz, mean.SteeringWheelTorqueNm, mean.Batches));
                point = processor.Update(mean, 1, true, clock.GetTimestamp(), output);
            }
            Check(readBatches == batches, $"{hz} Hz : somme des Batches lus {readBatches}, lots publiés {batches}");
            Check(tickSum == (long)batches * rate.SubStepsPerBatch, $"{hz} Hz : le dernier tick lu couvre tous les lots");
            Check(point.MissedSamples == 0, $"{hz} Hz : {point.MissedSamples} lot(s) sauté(s), 0 attendu");
            Check(session.SteeringBatches.OverwrittenCount == 0, $"{hz} Hz : aucun lot écrasé");

            double weighted = 0d;
            foreach (var read in reads) weighted += read.Torque * read.Batches;
            double meanWindow = weighted / readBatches, meanBatches = publishedSum / batches;
            Check(Math.Abs(meanWindow - meanBatches) < 1e-5, $"{hz} Hz : moyenne du couple {meanWindow:F7} au lieu de {meanBatches:F7}");
            double amplitude = ToneAmplitude(reads);
            Check(Math.Abs(amplitude / ToneAmplitudeNm - 1d) <= .03, $"{hz} Hz : amplitude à {ToneHz} Hz {amplitude:F4} N·m au lieu de {ToneAmplitudeNm} (3 % tolérés)");
            Console.WriteLine($"  décimation {hz} Hz -> 360 Hz : {reads.Count} lectures, {readBatches} lots, moyenne {meanWindow:F6} N·m, composante {ToneHz} Hz {amplitude:F4} N·m");
        }
    }

    /// <summary>Consommateur arrêté pendant 100 lots : 36 lots écrasés et comptés comme sautés, puis reprise propre.</summary>
    public static void Overflow()
    {
        SimulationRate rate = new(1000);
        KnownSolver solver = new(rate, t => OffsetNm + t);
        VirtualClock clock = new();
        PhysicsSession session = new(solver, solver, rate: rate) { Clock = clock };
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        SimulatedForceFeedbackOutput output = new();
        ForceFeedbackProcessor processor = new(new(GainRampSeconds: 0f, FilterHertz: 0f), 100, rate);

        session.TryReadSteeringTorqueMean(1, out _);
        Advance(session, clock);
        Check(session.TryReadSteeringTorqueMean(1, out SteeringTorqueSample first) && first.Batches == 1, "premier lot lu");
        processor.Update(first, 1, true, clock.GetTimestamp(), output);

        for (int i = 0; i < 100; i++) Advance(session, clock);
        Check(session.TryReadSteeringTorqueMean(1, out SteeringTorqueSample burst) && burst.Batches == SteeringBatchQueue.DefaultCapacity,
            $"64 lots conservés sur 100 ({burst.Batches})");
        Check(burst.Tick == 101, "le lot le plus récent est conservé");
        ForceFeedbackTelemetry point = processor.Update(burst, 1, true, clock.GetTimestamp(), output);
        Check(point.MissedSamples == 36, $"36 lots sautés attendus ({point.MissedSamples})");
        Check(session.SteeringBatches.OverwrittenCount == 36, $"36 lots écrasés attendus ({session.SteeringBatches.OverwrittenCount})");

        for (int i = 0; i < 5; i++) Advance(session, clock);
        Check(session.TryReadSteeringTorqueMean(1, out SteeringTorqueSample resumed) && resumed.Batches == 5 && resumed.Tick == 106,
            "la lecture reprend avec les 5 lots suivants");
        point = processor.Update(resumed, 1, true, clock.GetTimestamp(), output);
        Check(point.MissedSamples == 36, $"aucun lot sauté de plus après la reprise ({point.MissedSamples})");
        Check(!session.TryReadSteeringTorqueMean(1, out _), "file vide après lecture");
    }

    /// <summary>Un lot par lecture : télémétrie du processeur identique au bit près à celle de la lecture du dernier échantillon.</summary>
    public static void SingleBatchMatchesLatest()
    {
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            SimulationRate rate = new(hz);
            KnownSolver solver = new(rate, t => t < .05d ? 0d : t < .2d ? 8d * (t - .05d) / .15d : 8d + 3d * Math.Sin(40d * t));
            VirtualClock clock = new();
            PhysicsSession session = new(solver, solver, rate: rate) { Clock = clock };
            session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
            session.TryReadSteeringTorque(out _);
            session.TryReadSteeringTorqueMean(1, out _);
            SimulatedForceFeedbackOutput outLatest = new(), outMean = new();
            ForceFeedbackSettings settings = new(NominalGain: 1f, ReferenceTorqueNm: 10f, OutputLimit: .5f, FilterHertz: 35f, GainRampSeconds: .1f);
            ForceFeedbackProcessor latest = new(settings, 100, rate), mean = new(settings, 100, rate);
            for (int b = 0; b < rate.BatchFrequencyHz / 2; b++)
            {
                Advance(session, clock);
                Check(session.TryReadSteeringTorque(out SteeringTorqueSample sample), "échantillon publié");
                Check(session.TryReadSteeringTorqueMean(1, out SteeringTorqueSample averaged) && averaged.Batches == 1 && averaged == sample,
                    $"{hz} Hz : le lot moyen seul égale l'échantillon publié");
                long now = clock.GetTimestamp();
                ForceFeedbackTelemetry a = latest.Update(sample, 1, true, now, outLatest);
                ForceFeedbackTelemetry c = mean.Update(averaged, 1, true, now, outMean);
                Check(a == c && BitConverter.SingleToInt32Bits(outLatest.Command) == BitConverter.SingleToInt32Bits(outMean.Command),
                    $"{hz} Hz : télémétrie différente au lot {b}");
            }
        }
    }

    /// <summary>Un lot, une période de lot plus tard : horodatages synthétiques réguliers, sans horloge murale.</summary>
    private static void Advance(PhysicsSession session, VirtualClock clock)
    {
        clock.Consume(clock.Ticks(1d / session.Rate.BatchFrequencyHz));
        session.AdvanceBatch(out _);
    }

    private static double ToneAmplitude(List<(double Time, double Torque, int Batches)> reads)
    {
        // Least squares of offset + a·sin + b·cos at the tone frequency, on the centre of each read window.
        double[,] m = new double[3, 4];
        double w = 2d * Math.PI * ToneHz;
        Span<double> basis = stackalloc double[3];
        foreach (var read in reads)
        {
            basis[0] = 1d; basis[1] = Math.Sin(w * read.Time); basis[2] = Math.Cos(w * read.Time);
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) m[i, j] += basis[i] * basis[j];
                m[i, 3] += basis[i] * read.Torque;
            }
        }
        for (int i = 0; i < 3; i++)
        {
            double pivot = m[i, i];
            for (int j = i; j < 4; j++) m[i, j] /= pivot;
            for (int k = 0; k < 3; k++)
            {
                if (k == i) continue;
                double factor = m[k, i];
                for (int j = i; j < 4; j++) m[k, j] -= factor * m[i, j];
            }
        }
        return Math.Sqrt(m[1, 3] * m[1, 3] + m[2, 3] * m[2, 3]);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Solver whose steering torque is a known function of the simulated time.</summary>
    private sealed class KnownSolver(SimulationRate rate, Func<double, double> torqueAt) : IVehicleSimulation, IDriverCommandSource
    {
        private VehicleFrame _frame;
        private long _step;

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => default;

        public VehicleFrame Reset(in VehicleSpawn spawn)
        {
            _step = 0;
            _frame = new(new(spawn.PositionMeters, spawn.Orientation, Vector3.Zero, Vector3.Zero, 0f, spawn.InitialGear));
            return _frame;
        }

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
        {
            _step++;
            float torque = (float)torqueAt(_step * rate.StepSeconds);
            return _frame with
            {
                ForceFeedback = new ForceFeedbackOutput { IsValid = true, SteeringWheelTorqueNm = torque, LateralNm = torque }
            };
        }
    }
}
