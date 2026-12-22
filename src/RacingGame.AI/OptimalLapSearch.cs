using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>Options of <see cref="OptimalLapSearch"/>. Everything that shapes the result is here, so the same vehicle, circuit and options give the same lap.</summary>
public sealed record OptimalLapOptions
{
    /// <summary>Track-limits rule: surfaces allowed and margin of the car centre from the edge.</summary>
    public TrackLimits Limits { get; init; } = TrackLimits.Curbs;
    /// <summary>Sampling of the corridor (spacing, reach); its margin and materials come from <see cref="Limits"/>.</summary>
    public CorridorOptions? Corridor { get; init; }
    /// <summary>Search of the line at the limit (slope, inset, evaluation cap).</summary>
    public LineOptimizerOptions? Line { get; init; }
    /// <summary>Laps driven before the timed one on a loop, so the tyres are warm (the timed lap is a flying lap). An open stage has none.</summary>
    public int WarmupLaps { get; init; } = 1;

    /// <summary>Run options with the tyres starting in their window (blankets at the middle of it, 20 °C air) unless the caller set <see cref="LapRunOptions.TireStart"/>.</summary>
    internal static LapRunOptions WithBlankets(LapRunOptions? run, in VehicleSpecs specs)
    {
        LapRunOptions o = run ?? new LapRunOptions();
        return o.TireStart is null ? o with { TireStart = TireStartConditions.Optimal(in specs, 20f) } : o;
    }

    /// <summary>Share of the measured braking capability the drivers of the search ask for, in (0, 1]. One (default) is the historical profile, at the limit of the
    /// brakes: on a circuit with heavy braking zones the front axle then has no grip left to steer and the car leaves its line. Below one it keeps some.</summary>
    public float BrakeFraction { get; init; } = 1f;

    /// <summary>Optional refinements of the controller of every driver of the search and of the one it returns (null: the historical driver, to the bit).</summary>
    public AiDriverTuning? Tuning { get; init; }

    /// <summary>Pace of the regular lap that serves as reference and fallback: a centred line at this fraction of the cornering limit.</summary>
    public float RegularPace { get; init; } = .85f;
    /// <summary>Pace at which the learning starts, in (0, 1]: the per-node coefficients multiply it. By default the regular pace.</summary>
    public float? StartPace { get; init; }
    /// <summary>Fractions of the optimised line tried against the centred one (0 is the centre, 1 the optimiser line), at the starting pace.
    /// The quasi-steady model that finds the line is not the solver: a blend that the car follows may beat the full line.</summary>
    public IReadOnlyList<float> LineBlends { get; init; } = [1f, .6f, .3f];
    /// <summary>How the lap is built. <see cref="OptimalLapMethod.Learning"/> (default) is the historical closed-loop learning, unchanged.</summary>
    public OptimalLapMethod Method { get; init; } = OptimalLapMethod.Learning;
    /// <summary>Ceiling of the speed asked, as a fraction of the cornering limit (pace times coefficient). It was 1.04 in <c>LapDriver</c>.</summary>
    public float SpeedCeiling { get; init; } = 1.04f;
    /// <summary>Relative growth of the coefficient where the car has margin, per iteration. It was 1 % in <c>LapDriver</c>; a simulated lap costs more than the calibration tool lets itself spend, so the step is larger.</summary>
    public float GrowthPerIteration { get; init; } = .03f;
    /// <summary>Relative cut of the coefficient where the car slides, leaves its line or the limits, or where the lap is lost; it doubles at each lost lap in a row. It was 3 % in <c>LapDriver</c>.</summary>
    public float FailureReduction { get; init; } = .03f;
    /// <summary>The search stops after this many iterations without a faster valid lap. It was 3 in <c>LapDriver</c>.</summary>
    public int StaleIterationsToStop { get; init; } = 3;
    /// <summary>A line whose laps are lost or break the track limits this many times in a row is dropped.</summary>
    public int MaxLostLapsInARow { get; init; } = 3;
    /// <summary>A lap counts as faster only if it beats the best by more than this, in seconds. It was 0.05 s in <c>LapDriver</c>.</summary>
    public float MinGainSeconds { get; init; } = .02f;
    /// <summary>Most learning iterations (laps driven or batches of candidates). Zero returns the best of the preparatory laps.</summary>
    public int MaxIterations { get; init; } = 30;
    /// <summary>Real time after which no new iteration starts, in seconds. The regular lap is always driven; the result of a search stopped by the clock depends on the speed of the machine.</summary>
    public double MaxSeconds { get; init; } = 120;
    /// <summary>Clock of <see cref="MaxSeconds"/> and <see cref="OptimalLapResult.ElapsedSeconds"/>; null is the real clock. A check injects a virtual one so the stop never depends on the machine.</summary>
    public TimeProvider? Clock { get; init; }
    /// <summary>Seed of the random choices (variants of the candidates when <see cref="CandidatesPerIteration"/> is above one).</summary>
    public int Seed { get; init; }
    /// <summary>Candidates tried per iteration. The first applies the plain update; the others scale its growth by seeded random factors per stretch of line.
    /// The result depends on this number, never on how many run at once.</summary>
    public int CandidatesPerIteration { get; init; } = 1;
    /// <summary>Simulations run at once (each has its own solver and shares only the read-only terrain). Zero uses every core. It changes the duration, not the result.</summary>
    public int MaxParallelism { get; init; }
    /// <summary>Limits of every simulated run (failure distance, track-limits tolerance...).</summary>
    public LapRunOptions? Run { get; init; }
    /// <summary>Distance from the line above which a node counts as sliding wide, in metres.</summary>
    public float StressOffLineMeters { get; init; } = 2.8f;
    /// <summary>Distance from the line below which a node may still gain speed, in metres.</summary>
    public float HeadroomOffLineMeters { get; init; } = 2f;
    /// <summary>Ratio of actual to target speed below which a node counts as sliding when its tyres are near their peak.</summary>
    public float StressSpeedRatio { get; init; } = .88f;
    /// <summary>Ratio of actual to target speed above which a node may still gain speed.</summary>
    public float HeadroomSpeedRatio { get; init; } = .9f;
    /// <summary>Mean grip utilisation above which the tyres count as near their peak (a slow node on tyres with grip to spare is not sliding).</summary>
    public float NearPeakGrip { get; init; } = .9f;
}

/// <summary>One step of the search, for display and checks.</summary>
public sealed record OptimalLapStep(int Iteration, string Kind, double Seconds, bool Valid, float Pace, float MeanScale);

/// <summary>The best valid lap found, how it compares to the regular lap and to the quasi-steady reference, and what it takes to drive it again.</summary>
public sealed class OptimalLapResult
{
    /// <summary>The retained lap: gates in order and track limits respected. False only if even the regular lap was not valid.</summary>
    public bool Valid { get; init; }
    public bool GatesInOrder { get; init; }
    public bool LimitsRespected { get; init; }
    /// <summary>Time of the retained lap, in seconds.</summary>
    public double LapSeconds { get; init; }
    /// <summary>Time of the regular lap (centred line, <see cref="OptimalLapOptions.RegularPace"/>) driven the same way (same warm-up), in seconds.</summary>
    public double RegularSeconds { get; init; }
    /// <summary>Seconds gained over the regular lap; never negative.</summary>
    public double GainSeconds => RegularSeconds - LapSeconds;
    /// <summary>Quasi-steady lap time of the retained line at the limit (pace one): the reference of the model, not a bound.</summary>
    public float QuasiStaticSeconds { get; init; }
    /// <summary>Quasi-steady lap time of the centred line at the limit.</summary>
    public float CentreQuasiStaticSeconds { get; init; }
    public double GapToQuasiStaticSeconds => LapSeconds - QuasiStaticSeconds;
    /// <summary>Learning iterations run (the preparatory laps are not counted).</summary>
    public int Iterations { get; init; }
    /// <summary>Laps simulated in all, warm-up laps counted once per run.</summary>
    public int Evaluations { get; init; }
    /// <summary>"converged" (no gain for <see cref="OptimalLapOptions.StaleIterationsToStop"/> iterations), "iterations" or "time" (budget used up).</summary>
    public required string StopReason { get; init; }
    /// <summary>Real time spent, in seconds.</summary>
    public double ElapsedSeconds { get; init; }
    /// <summary>Largest distance from the line over the retained lap, in metres.</summary>
    public float MaxOffLineMeters { get; init; }
    /// <summary>Largest excess of the car centre beyond the corridor limits over the retained lap, in metres (negative: margin left).</summary>
    public float MaxLimitExcessMeters { get; init; }
    public float MaxFrontTireC { get; init; }
    public float MaxRearTireC { get; init; }
    public required LapRun Lap { get; init; }
    public required IReadOnlyList<OptimalLapStep> History { get; init; }
    /// <summary>Refined trajectory the lap comes from (<see cref="OptimalLapMethod.Trajectory"/>); null in the learning mode.</summary>
    public OptimalTrajectory? Trajectory { get; init; }

    // Everything needed to drive the retained lap again.
    public required OptimalLapOptions Options { get; init; }
    public required CorridorOptions CorridorOptions { get; init; }
    public required DriverCapability Capability { get; init; }
    /// <summary>Lateral offset of the line at every node of the corridor, in metres (positive to the right of the road axis).</summary>
    public required IReadOnlyList<float> LineOffsets { get; init; }
    /// <summary>Coefficient per node on the cornering limit, applied to <see cref="Pace"/>.</summary>
    public required IReadOnlyList<float> SpeedScale { get; init; }
    public float Pace { get; init; }
    /// <summary>Preparatory laps driven by the same driver before the timed one (zero on an open stage).</summary>
    public int WarmupLaps { get; init; }

    public DrivableCorridor CreateCorridor(StageSetup stage) => new(stage, CorridorOptions);

    /// <summary>A driver on the retained line and speeds. Run it through <see cref="LapSimulation.Run"/> with <see cref="WarmupLaps"/> to get the same lap.</summary>
    public AiDriver CreateDriver(StageSetup stage, in VehicleSpecs specs) =>
        new(in specs, new RacingLine(CreateCorridor(stage), LineOffsets), Capability, Pace, SpeedScale, brakeFraction: Options.BrakeFraction) { Tuning = Options.Tuning };

    /// <summary>Drives the retained lap again; the result is the same as <see cref="Lap"/>. <paramref name="wrap"/> lets a recorder sit between the session and the driver.</summary>
    public LapRun Replay(StageSetup stage, in VehicleSpecs specs, Func<AiDriver, IDriverCommandSource>? wrap = null)
    {
        AiDriver driver = CreateDriver(stage, in specs);
        return LapSimulation.Run(stage, in specs, driver, WarmupLaps, OptimalLapOptions.WithBlankets(Options.Run, in specs), wrap?.Invoke(driver));
    }
}

/// <summary>
/// Looks for the best valid lap of a vehicle on a circuit within a budget, deterministically, and never slower than the
/// regular lap (a centred line at <see cref="OptimalLapOptions.RegularPace"/>, which is the first lap driven and the fallback).
/// It is not a proven optimum: the quasi-steady reference is the same simplified model the driver is built on.
/// <list type="number">
/// <item>Regular lap on the real simulation (with the warm-up laps of <see cref="OptimalLapOptions.WarmupLaps"/>).</item>
/// <item>Line: <see cref="LineOptimizer"/> finds the line of least quasi-steady lap time; blends of it with the centre
/// (<see cref="OptimalLapOptions.LineBlends"/>) are driven at the starting pace and the fastest valid one is kept.</item>
/// <item>Speeds: closed-loop learning of one coefficient per node on the cornering limit. After each lap the nodes where
/// the car kept its line, reached the target and had grip to spare gain speed; the nodes where it slid wide, left the
/// limits or lost the lap lose speed. The best valid lap is kept, whatever the later laps do.</item>
/// </list>
/// </summary>
public static class OptimalLapSearch
{
    public static OptimalLapResult Run(StageSetup stage, in VehicleSpecs specs, DriverCapability capability, OptimalLapOptions? options = null)
    {
        Search search = new(stage, in specs, capability, options ?? new OptimalLapOptions());
        return search.Run();
    }

    private sealed class Candidate(float[] offsets, float pace, float[] scale, LapRun run, string kind)
    {
        public float[] Offsets { get; } = offsets;
        public float Pace { get; } = pace;
        public float[] Scale { get; } = scale;
        public LapRun Run { get; } = run;
        public string Kind { get; } = kind;
    }

    private sealed class Track(string label, Candidate start)
    {
        public string Label { get; } = label;
        public Candidate State { get; set; } = start;
        public double BestSeconds { get; set; } = start.Run.Valid ? start.Run.Seconds : double.PositiveInfinity;
        public int Stale { get; set; }
        public int Lost { get; set; }
        public bool Done { get; set; }
    }

    private sealed class Search
    {
        private readonly StageSetup _stage;
        private readonly VehicleSpecs _specs;
        private readonly DriverCapability _capability;
        private readonly OptimalLapOptions _options;
        private readonly DrivableCorridor _corridor;
        private readonly CorridorOptions _corridorOptions;
        private readonly LapRunOptions _runOptions;
        private readonly float _startPace;
        private readonly int _warmup;
        private readonly List<OptimalLapStep> _history = [];
        private int _evaluations;
        private Candidate? _best;

        public Search(StageSetup stage, in VehicleSpecs specs, DriverCapability capability, OptimalLapOptions options)
        {
            if (!(options.RegularPace > 0 && options.RegularPace <= 1))
                throw new ArgumentOutOfRangeException(nameof(options), "The regular pace must be in (0, 1].");
            _startPace = options.StartPace ?? options.RegularPace;
            if (!(_startPace > 0 && _startPace <= 1))
                throw new ArgumentOutOfRangeException(nameof(options), "The starting pace must be in (0, 1].");
            _stage = stage;
            _specs = specs;
            _capability = capability;
            _options = options;
            _corridorOptions = options.Limits.ToCorridorOptions(in specs, options.Corridor);
            _corridor = new DrivableCorridor(stage, _corridorOptions);
            _warmup = _corridor.IsLoop ? Math.Max(0, options.WarmupLaps) : 0;
            float theory = SpeedProfile.LapSeconds(_corridor, SpeedProfile.Compute(RacingLine.Constant(_corridor, 0), capability, options.RegularPace));
            LapRunOptions baseRun = OptimalLapOptions.WithBlankets(options.Run, in _specs);
            // A run that neither finishes nor leaves its line (a stall) is cut at a generous multiple of the lap it should take.
            _runOptions = baseRun with { MaxSimulatedSeconds = MathF.Min(baseRun.MaxSimulatedSeconds, (_warmup + 2) * theory * 2f + 30f) };
        }

        // Durée de la recherche sur l'horloge des options (réelle par défaut).
        private readonly struct SearchClock(TimeProvider provider)
        {
            private readonly long _start = provider.GetTimestamp();
            public TimeSpan Elapsed => provider.GetElapsedTime(_start);
        }

        public OptimalLapResult Run()
        {
            OptimalLapOptions o = _options;
            SearchClock clock = new(o.Clock ?? TimeProvider.System);
            int count = _corridor.Count;
            float[] centre = new float[count];
            float[] ones = Enumerable.Repeat(1f, count).ToArray();

            // 1. The regular lap: reference and fallback.
            Candidate regular = Evaluate(centre, o.RegularPace, ones, "regular");
            Record(regular, 0);
            string stop = "converged";
            int iteration = 0;

            if (o.MaxIterations <= 0) stop = "iterations";
            else if (clock.Elapsed.TotalSeconds >= o.MaxSeconds) stop = "time";
            else
            {
                // 2. The lines: the centre (the regular line) and the optimiser line with its blends. Each one is a track of
                // its own, learned independently: the quasi-steady model that found the line is not the solver, so only
                // the simulated laps tell which one the car follows best at the limit.
                LineOptimization optimised = LineOptimizer.Optimize(_corridor, _capability, o.Line);
                Candidate centreStart = _startPace == o.RegularPace ? regular : Evaluate(centre, _startPace, ones, "centre");
                if (!ReferenceEquals(centreStart, regular)) Record(centreStart, 0);
                List<Track> tracks = [new Track("centre", centreStart)];
                List<(float[] Offsets, float Pace, float[] Scale, string Kind)> plans = [];
                foreach (float blend in o.LineBlends.Where(b => b > 0 && b <= 1).Distinct())
                    plans.Add(([.. optimised.Line.Offsets.Select(v => v * blend)], _startPace, ones, $"line {blend:P0}"));
                Candidate[] lines = EvaluateAll(plans.ToArray());
                for (int i = 0; i < lines.Length; i++)
                {
                    Record(lines[i], 0);
                    tracks.Add(new Track(plans[i].Kind, lines[i]));
                }

                // 3. Closed-loop learning of the speed coefficients, one lap (or batch of variants) per round and track.
                int variants = Math.Max(1, o.CandidatesPerIteration);
                for (iteration = 1; ; iteration++)
                {
                    List<Track> active = tracks.Where(t => !t.Done).ToList();
                    if (active.Count == 0) { iteration--; break; }
                    if (iteration > o.MaxIterations) { stop = "iterations"; iteration--; break; }
                    if (clock.Elapsed.TotalSeconds >= o.MaxSeconds) { stop = "time"; iteration--; break; }
                    List<(float[] Offsets, float Pace, float[] Scale, string Kind)> round = [];
                    foreach (Track t in active)
                        for (int j = 0; j < variants; j++)
                            round.Add((t.State.Offsets, _startPace, Update(t.State, iteration, tracks.IndexOf(t), j, t.Lost),
                                j == 0 ? t.Label : $"{t.Label}+{j}"));
                    Candidate[] results = EvaluateAll(round.ToArray());
                    for (int k = 0; k < active.Count; k++)
                    {
                        Track t = active[k];
                        Candidate[] own = results[(k * variants)..((k + 1) * variants)];
                        foreach (Candidate c in own) Record(c, iteration);
                        Candidate? valid = own.Where(c => c.Run.Valid).OrderBy(c => c.Run.Seconds).FirstOrDefault();
                        if (valid is not null)
                        {
                            t.Lost = 0;
                            if (valid.Run.Seconds < t.BestSeconds - o.MinGainSeconds) t.Stale = 0; else t.Stale++;
                            t.BestSeconds = Math.Min(t.BestSeconds, valid.Run.Seconds);
                            t.State = valid;
                        }
                        else
                        {
                            t.State = own[0];
                            t.Lost++;
                        }
                        if (t.Stale >= o.StaleIterationsToStop || t.Lost >= o.MaxLostLapsInARow) t.Done = true;
                    }
                }
            }

            Candidate retained = _best!;
            return new OptimalLapResult
            {
                Valid = retained.Run.Valid, GatesInOrder = retained.Run.GatesInOrder, LimitsRespected = retained.Run.LimitsRespected,
                LapSeconds = retained.Run.Seconds, RegularSeconds = regular.Run.Seconds,
                QuasiStaticSeconds = SpeedProfile.LapSeconds(_corridor, SpeedProfile.Compute(new RacingLine(_corridor, retained.Offsets), _capability, 1f)),
                CentreQuasiStaticSeconds = SpeedProfile.LapSeconds(_corridor, SpeedProfile.Compute(RacingLine.Constant(_corridor, 0), _capability, 1f)),
                Iterations = iteration, Evaluations = _evaluations, StopReason = stop, ElapsedSeconds = clock.Elapsed.TotalSeconds,
                MaxOffLineMeters = retained.Run.MaxOffLineMeters, MaxLimitExcessMeters = retained.Run.MaxLimitExcessMeters,
                MaxFrontTireC = retained.Run.MaxFrontTireC, MaxRearTireC = retained.Run.MaxRearTireC,
                Lap = retained.Run, History = _history, Options = _options, CorridorOptions = _corridorOptions, Capability = _capability,
                LineOffsets = new RacingLine(_corridor, retained.Offsets).Offsets, SpeedScale = [.. retained.Scale],
                Pace = retained.Pace, WarmupLaps = _warmup,
            };
        }

        private void Record(Candidate c, int iteration)
        {
            _history.Add(new OptimalLapStep(iteration, c.Kind, c.Run.Seconds, c.Run.Valid, c.Pace, c.Scale.Average()));
            if (c.Run.Valid && (_best is null || !_best.Run.Valid || c.Run.Seconds < _best.Run.Seconds)) _best = c;
            else if (_best is null) _best = c;
        }

        private Candidate Evaluate(float[] offsets, float pace, float[] scale, string kind) =>
            EvaluateAll([(offsets, pace, scale, kind)])[0];

        private Candidate[] EvaluateAll((float[] Offsets, float Pace, float[] Scale, string Kind)[] plans)
        {
            LapRun[] runs = new LapRun[plans.Length];
            int degree = _options.MaxParallelism > 0 ? _options.MaxParallelism : Environment.ProcessorCount;
            Parallel.For(0, plans.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, degree) }, i =>
            {
                VehicleSpecs specs = _specs;
                RacingLine line = new(_corridor, plans[i].Offsets);
                AiDriver driver = new(in specs, line, _capability, plans[i].Pace, plans[i].Scale, brakeFraction: _options.BrakeFraction) { Tuning = _options.Tuning };
                runs[i] = LapSimulation.Run(_stage, in specs, driver, _warmup, _runOptions);
            });
            _evaluations += plans.Length;
            Candidate[] result = new Candidate[plans.Length];
            for (int i = 0; i < plans.Length; i++)
            {
                result[i] = new Candidate(plans[i].Offsets, plans[i].Pace, plans[i].Scale, runs[i], plans[i].Kind);
            }
            return result;
        }

        /// <summary>The coefficients for the next lap, from the stats of the last one: cut where the car slid, left its line or the limits, or
        /// lost the lap; grow where it kept its line, reached the target and had grip to spare.</summary>
        private float[] Update(Candidate state, int iteration, int track, int variant, int lostInARow)
        {
            OptimalLapOptions o = _options;
            int count = _corridor.Count;
            float[] scale = (float[])state.Scale.Clone();
            float ceiling = o.SpeedCeiling / _startPace;
            LapRun run = state.Run;
            bool[] cut = new bool[count];
            bool[] grow = new bool[count];
            float cutFactor = 1f - o.FailureReduction * (1 + lostInARow);
            if (!run.Finished)
            {
                int failure = run.FailureNode >= 0 ? run.FailureNode : 0;
                for (int k = failure - 12; k <= failure + 2; k++) cut[_corridor.Index(k)] = true;
            }
            else
            {
                LapNodeStats s = run.Nodes;
                for (int i = 0; i < count; i++)
                {
                    if (s.Visits[i] == 0) continue;
                    bool sliding = s.OffLineMeters[i] > o.StressOffLineMeters ||
                        (s.SpeedRatio[i] < o.StressSpeedRatio && s.GripMean[i] > o.NearPeakGrip) ||
                        s.LimitExcessMeters[i] > _runOptions.LimitToleranceMeters;
                    if (sliding)
                        for (int k = -2; k <= 2; k++) cut[_corridor.Index(i + k)] = true;
                    else if (s.OffLineMeters[i] < o.HeadroomOffLineMeters && s.SpeedRatio[i] >= o.HeadroomSpeedRatio)
                        grow[i] = true;
                }
            }
            // Variants beyond the first scale the growth by a seeded factor per stretch of 16 nodes.
            Random random = new(unchecked(o.Seed * 73856093 ^ iteration * 19349663 ^ track * 83492791 ^ variant * 40503));
            float[] stretch = new float[(count + 15) / 16];
            for (int b = 0; b < stretch.Length; b++) stretch[b] = variant == 0 ? 1f : (float)(random.NextDouble() * 2.5);
            for (int i = 0; i < count; i++)
            {
                if (cut[i]) scale[i] *= cutFactor;
                else if (grow[i]) scale[i] = MathF.Min(ceiling, scale[i] * (1f + o.GrowthPerIteration * stretch[i / 16]));
                scale[i] = Math.Clamp(scale[i], .5f / _startPace, MathF.Max(ceiling, state.Scale[i]));
            }
            return scale;
        }
    }
}
