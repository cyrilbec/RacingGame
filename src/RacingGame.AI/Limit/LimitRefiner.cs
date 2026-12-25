using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.AI.Limit;

/// <summary>How <see cref="LimitRefiner"/> searches.</summary>
public sealed record LimitRefineOptions
{
    /// <summary>Distance between the control points of the three learnt functions, in metres.</summary>
    public float ZoneMeters { get; init; } = 60f;
    public int Generations { get; init; } = 40;
    public int Population { get; init; } = 15;
    public int Elites { get; init; } = 5;
    /// <summary>Laps driven per candidate, the first one from the grid (not counted).</summary>
    public int Laps { get; init; } = 3;
    /// <summary>Grip cold tyres tend to (<see cref="ColdTirePlateau"/>) in runs that start them cold.</summary>
    public float TirePlateau { get; init; } = 1f;
    /// <summary>Spread of the first draws: line (m), cornering speed and braking (ratios). It shrinks to <see cref="FinalSpread"/> of itself.</summary>
    public float LineSpreadMeters { get; init; } = .2f;
    public float SpeedSpread { get; init; } = .015f;
    public float BrakeSpread { get; init; } = .06f;
    public float FinalSpread { get; init; } = .3f;
    /// <summary>Share of the move towards the elites taken at each generation.</summary>
    public float Rate { get; init; } = .7f;
    /// <summary>Extent of the effect of a control point, in metres before and after it: the time and the faults of that stretch judge its draws.</summary>
    public float BeforeMeters { get; init; } = 150f;
    public float AfterMeters { get; init; } = 300f;
    /// <summary>Gap to the best candidate past which the centre goes back towards it, in seconds.</summary>
    public double StrayedSeconds { get; init; } = .6;
    public ulong Seed { get; init; } = 1;
    public int Threads { get; init; } = Environment.ProcessorCount - 1;
    public LapRunOptions Run { get; init; } = new();
    /// <summary>
    /// Generations of stagnation after which the search reacts (0: never, the default). It reacts when the best score gained less than <see cref="MinGainSeconds"/> over that many generations:
    /// with the draws still wide, the tightening towards <see cref="FinalSpread"/> is brought forward by as many generations; with the draws already fine, the search stops.
    /// </summary>
    public int PatienceGenerations { get; init; }
    /// <summary>Gain of the best score, in seconds, over <see cref="PatienceGenerations"/> generations, below which the search stagnates.</summary>
    public double MinGainSeconds { get; init; } = .02;
    /// <summary>Scheduler of the parallel draws; null for the default one. Searches that share one lend it the same budget of threads.</summary>
    public TaskScheduler? Scheduler { get; init; }
    /// <summary>Called after each generation with everything it tried (visualisation tool); null: nothing is recorded. It changes nothing to the search.</summary>
    public Action<LimitRefineGeneration>? Observer { get; init; }
    /// <summary>Follows the trials while they drive, from their own threads (visualisation tool); null: nothing. It changes nothing to the search.</summary>
    public Action<LimitLiveSample>? Live { get; init; }
}

/// <summary>State of the search after a generation.</summary>
public readonly record struct LimitRefineProgress(int Generation, double MeanSeconds, double BestSeconds, int Lost, LimitTuning Mean, LimitTuning Best);

/// <summary>
/// What a search needs to go on from a generation: the centre of the draws, the best point and its score, the best tuning, and the number of the next generation.
/// Read after each generation, given back to <see cref="LimitRefiner.Run"/> to resume: the draws depend on the seed and the generation only, so the result is the same as in one go.
/// <paramref name="History"/>, <paramref name="Shift"/> and <paramref name="Stopped"/> belong to the stagnation rule (<see cref="LimitRefineOptions.PatienceGenerations"/>): best scores of the last generations,
/// generations by which the tightening was brought forward, search ended on stagnation. Their defaults read a state saved without them.
/// </summary>
public sealed record LimitRefineState(int Generation, float[] Mean, float[] BestPoint, double BestScore, LimitTuning Best, double[]? History = null, int Shift = 0, bool Stopped = false);

/// <summary>
/// Learns a course in the real simulation, offline: line, cornering speed and braking are drawn around the current ones at every control point at
/// once, several laps are driven in parallel, and each control point moves towards the draws that made its own stretch of road fastest without a
/// fault. One lap thus judges every corner. Deterministic: seeded draws, results independent of the thread count.
/// </summary>
public sealed class LimitRefiner
{
    /// <summary>Time between two samples of <see cref="LimitRefineTrial.Path"/>, in seconds.</summary>
    public const double TraceSeconds = .2;
    private const int Kinds = 3;
    /// <summary>Lap time over the one of the profile past which a car that no longer moves forward is given up.</summary>
    private const float LostPace = 1.6f;
    private readonly StageSetup _stage;
    private readonly VehicleSpecs _specs;
    private readonly DrivableCorridor _corridor;
    private readonly LimitEnvelope _envelope;
    private readonly LimitUse _use;
    private readonly LimitGains? _gains;
    private readonly LimitRefineOptions _options;
    private readonly Func<LimitControl, AiDriver> _driver;
    private readonly int _zones;

    private sealed record Outcome(double[] Cost, bool[] Known, double Score, bool Lost, LimitRefineTrial? Trial);

    public LimitRefiner(StageSetup stage, in VehicleSpecs specs, DrivableCorridor corridor, LimitEnvelope envelope, LimitUse use, LimitGains? gains, LimitRefineOptions options, Func<LimitControl, AiDriver> driver)
    {
        (_stage, _specs, _corridor, _envelope, _use, _gains, _options, _driver) = (stage, specs, corridor, envelope, use, gains, options, driver);
        _zones = Math.Max(8, (int)MathF.Round(corridor.LengthMeters / options.ZoneMeters));
    }

    /// <summary>Number of control points of the learnt functions: the size of <see cref="LimitRefineState.Mean"/>.</summary>
    public int StateLength => Kinds * _zones;

    /// <param name="resume">State read after a generation of an earlier run on the same start and options: the search goes on from it.</param>
    /// <param name="checkpoint">Called with the state after each generation.</param>
    public LimitTuning Run(LimitTuning start, Action<LimitRefineProgress>? report = null, LimitRefineState? resume = null, Action<LimitRefineState>? checkpoint = null)
    {
        int population = _options.Population;
        float[] mean = new float[Kinds * _zones];
        LimitTuning best = start, current = start;
        float[] bestPoint = (float[])mean.Clone();
        double bestScore = double.PositiveInfinity;
        int first = 0, shift = 0;
        double[] history = [];
        if (resume is not null)
        {
            if (resume.Mean.Length != mean.Length || resume.BestPoint.Length != mean.Length) throw new ArgumentException("The state does not fit this search.", nameof(resume));
            (first, best, bestScore) = (resume.Generation, resume.Best, resume.BestScore);
            resume.Mean.CopyTo(mean, 0);
            resume.BestPoint.CopyTo(bestPoint, 0);
            current = best;
            history = resume.History ?? [];
            shift = resume.Shift;
            if (resume.Stopped) return best;
        }
        ParallelOptions parallel = new() { MaxDegreeOfParallelism = _options.Threads };
        if (_options.Scheduler is { } scheduler) parallel.TaskScheduler = scheduler;
        for (int generation = first; generation < _options.Generations; generation++)
        {
            float progress = LimitStagnation.Progress(generation, shift, _options.Generations), shrink = MathF.Pow(_options.FinalSpread, progress);
            float[][] draws = new float[population][];
            LimitTuning[] candidates = new LimitTuning[population];
            for (int c = 0; c < population; c++)
            {
                // The first candidate is the centre itself: it says where the search stands.
                AiRandom random = AiRandom.For(_options.Seed, c, (ulong)generation + 1);
                float[] draw = new float[mean.Length];
                for (int j = 0; j < draw.Length; j++) draw[j] = c == 0 ? 0f : random.NextNormalClamped() * shrink * Spread(j / _zones);
                draws[c] = draw;
                candidates[c] = Apply(start, [.. mean.Zip(draw, (m, d) => m + d)]);
            }
            current = candidates[0];
            Outcome[] outcomes = new Outcome[population];
            Parallel.For(0, population, parallel, c => outcomes[c] = Evaluate(c, candidates[c]));
            for (int c = 0; c < population; c++)
                if (!outcomes[c].Lost && outcomes[c].Score < bestScore)
                {
                    (bestScore, best) = (outcomes[c].Score, candidates[c]);
                    for (int j = 0; j < mean.Length; j++) bestPoint[j] = mean[j] + draws[c][j];
                }
            // A centre that drifted over the edge comes back halfway to the best lap driven.
            bool astray = outcomes[0].Lost || outcomes[0].Score > bestScore + _options.StrayedSeconds;
            int[] winners = Move(mean, draws, outcomes);
            if (astray) for (int j = 0; j < mean.Length; j++) mean[j] = .5f * (mean[j] + bestPoint[j]);
            report?.Invoke(new LimitRefineProgress(generation, outcomes[0].Lost ? double.NaN : outcomes[0].Score, bestScore, outcomes.Count(o => o.Lost), current, best));
            _options.Observer?.Invoke(new LimitRefineGeneration(generation, shrink, bestScore, current, best, winners, [.. outcomes.Select(o => o.Trial!)]));
            // With draws still wide a stagnation brings the tightening forward rather than stopping: stopping there would lose the fine gain the narrow draws find.
            LimitStagnation.Verdict verdict = LimitStagnation.After(history, shift, bestScore, generation, _options.Generations, _options.PatienceGenerations, _options.MinGainSeconds);
            (history, shift) = (verdict.History, verdict.Shift);
            checkpoint?.Invoke(new LimitRefineState(generation + 1, (float[])mean.Clone(), (float[])bestPoint.Clone(), bestScore, best, _options.PatienceGenerations > 0 ? history : null, shift, verdict.Stop));
            if (verdict.Stop) break;
        }
        return best;
    }

    private float Spread(int kind) => kind switch { 0 => _options.LineSpreadMeters, 1 => _options.SpeedSpread, _ => _options.BrakeSpread };

    /// <summary>Moves the centre, zone by zone, towards the elites; gives the best trial of each zone (-1: too few known).</summary>
    private int[] Move(float[] mean, float[][] draws, Outcome[] outcomes)
    {
        int[] winners = new int[_zones];
        Array.Fill(winners, -1);
        int population = draws.Length;
        float spacing = _corridor.LengthMeters / _zones;
        int before = (int)MathF.Ceiling(_options.BeforeMeters / spacing), after = (int)MathF.Ceiling(_options.AfterMeters / spacing);
        double[] cost = new double[population];
        int[] order = new int[population];
        for (int z = 0; z < _zones; z++)
        {
            int known = 0;
            for (int c = 0; c < population; c++)
            {
                double sum = 0;
                bool complete = true;
                for (int k = -before; k <= after; k++)
                {
                    int at = ((z + k) % _zones + _zones) % _zones;
                    sum += outcomes[c].Cost[at];
                    complete &= outcomes[c].Known[at];
                }
                if (!complete) continue;
                cost[c] = sum;
                order[known++] = c;
            }
            int elites = Math.Min(_options.Elites, known / 2);
            if (elites == 0) continue;
            Array.Sort(order, 0, known, Comparer<int>.Create((a, b) => cost[a] != cost[b] ? cost[a].CompareTo(cost[b]) : a.CompareTo(b)));
            winners[z] = order[0];
            float total = 0f;
            for (int e = 0; e < elites; e++) total += MathF.Log(elites + .5f) - MathF.Log(e + 1f);
            for (int kind = 0; kind < Kinds; kind++)
            {
                int j = kind * _zones + z;
                float move = 0f;
                for (int e = 0; e < elites; e++) move += (MathF.Log(elites + .5f) - MathF.Log(e + 1f)) / total * draws[order[e]][j];
                mean[j] += _options.Rate * move;
            }
        }
        return winners;
    }

    /// <summary>The start plus the learnt functions, periodic cubic B-splines over the zones.</summary>
    private LimitTuning Apply(LimitTuning start, float[] p)
    {
        int n = _corridor.Count;
        float[] offsets = new float[n], speed = new float[n], brake = new float[n];
        Span<float> value = stackalloc float[Kinds];
        for (int i = 0; i < n; i++)
        {
            float u = i * _zones / (float)n;
            int k = (int)u;
            float t = u - k, r = 1f - t;
            ReadOnlySpan<float> w = [r * r * r / 6f, (3 * t * t * t - 6 * t * t + 4) / 6f, (-3 * t * t * t + 3 * t * t + 3 * t + 1) / 6f, t * t * t / 6f];
            value.Clear();
            for (int q = 0; q < 4; q++)
                for (int kind = 0; kind < Kinds; kind++) value[kind] += w[q] * p[kind * _zones + (k - 1 + q + _zones) % _zones];
            offsets[i] = Math.Clamp(start.OffsetsMeters[i] + value[0], _corridor.LowerOffset(i), _corridor.UpperOffset(i));
            speed[i] = Math.Clamp(start.SpeedScale[i] + value[1], .8f, 1.25f);
            brake[i] = Math.Clamp(start.BrakeScale[i] + value[2], .5f, 1.6f);
        }
        return new LimitTuning { OffsetsMeters = offsets, SpeedScale = speed, BrakeScale = brake };
    }

    private LimitRefineTrial Trial(StintRun run, LimitLapWatch watch, LimitPathRecorder recorder, double[] cost, bool[] known, double score)
    {
        // The warm-up lap is not in LapSeconds: timed lap i is lap i + 1.
        int lap = run.Lost ? run.LostAtLap : 1 + run.LapSeconds.Select((seconds, i) => (seconds, i)).Min().i;
        return new LimitRefineTrial(score, run.Lost, run.LossReason, run.Lost ? watch.Zone : -1, watch.Contacts, watch.Offences, [.. cost.Select((c, z) => known[z] ? c : double.NaN)], lap, recorder.Lap(lap));
    }

    private Outcome Evaluate(int trial, LimitTuning tuning)
    {
        LimitControl control = tuning.CreateControl(in _specs, _corridor, _envelope, _use, _gains);
        // The tyres start as the run says: cold in the conditions of the game, in their window with blankets.
        control.StartTires(_options.Run.TireStart, _options.TirePlateau);
        AiDriver driver = _driver(control);
        LimitLapWatch watch = new(_specs, _stage, control, driver, _zones);
        Action<LimitLiveSample>? live = _options.Live;
        LimitPathRecorder? recorder = _options.Observer is null && live is null ? null : new(watch, driver, live is null ? null : (lap, at) => live(new LimitLiveSample(trial, LimitLiveState.Running, lap, at)));
        StintRun run = LapSimulation.RunStint(_stage, in _specs, driver, 1, _options.Laps - 1, _options.Run with { StepObserver = recorder is null ? watch.See : recorder.See, MaxSimulatedSeconds = MathF.Min(_options.Run.MaxSimulatedSeconds, LostPace * control.ProfileSeconds) });
        double[] cost = new double[_zones];
        bool[] known = new bool[_zones];
        int lostZone = run.Lost ? watch.Zone : _zones, lostLap = run.Lost ? run.LostAtLap : int.MaxValue;
        for (int z = 0; z < _zones; z++)
        {
            int laps = 0;
            for (int lap = 1; lap < Math.Min(_options.Laps, watch.Times.Count); lap++)
            {
                if (lap > lostLap || (lap == lostLap && z > lostZone)) break;
                cost[z] += watch.Times[lap][z] + watch.Faults[lap][z];
                laps++;
            }
            known[z] = laps > 0;
            if (laps > 0) cost[z] /= laps;
        }
        if (run.Lost && lostLap > 0) { cost[lostZone] += 10; known[lostZone] = true; for (int k = 1; k < 12 && lostLap == 1; k++) known[(lostZone + k) % _zones] = true; }
        double score = run.Lost ? double.PositiveInfinity : run.LapSeconds.Average() + watch.Faults.Skip(1).Take(_options.Laps - 1).Sum(f => f.Sum()) / (_options.Laps - 1);
        live?.Invoke(new LimitLiveSample(trial, run.Lost ? LimitLiveState.Lost : LimitLiveState.Done, 0, default, score));
        return new Outcome(cost, known, score, run.Lost, recorder is null ? null : Trial(run, watch, recorder, cost, known, score));
    }
}
