using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>Parameters of <see cref="IterativeLearning"/> (<c>contrat-pilote-ff.md</c>).</summary>
public sealed record IterativeLearningOptions
{
    /// <summary>Gain of the lateral error on the steering feed-forward, in rad of road wheel per metre (the wheel angle is this times the steering ratio).</summary>
    public float SteerGain { get; init; } = .01f;
    /// <summary>Gain of the change of the lateral error between two nodes (damping), in rad of road wheel per metre.</summary>
    public float SteerDerivativeGain { get; init; } = .05f;
    /// <summary>Gain of the relative speed error on the longitudinal feed-forward.</summary>
    public float SpeedGain { get; init; } = .5f;
    /// <summary>Width of the centred moving average that filters each correction (nodes, odd).</summary>
    public int SmoothingNodes { get; init; } = 5;
    /// <summary>Preview of the error read for the steering, in seconds of travel (the steering acts ahead of where the error shows).</summary>
    public float PreviewSeconds { get; init; } = .1f;
    /// <summary>Stop when the root mean square of the lateral error is under this, in metres...</summary>
    public float TargetLateralRmsMeters { get; init; } = .15f;
    /// <summary>... and that of the relative speed error is under this.</summary>
    public float TargetSpeedRms { get; init; } = .01f;
    /// <summary>Laps driven at most.</summary>
    public int MaxLaps { get; init; } = 60;
    /// <summary>The learning stops after this many laps without a faster valid lap.</summary>
    public int StaleLaps { get; init; } = 12;
    /// <summary>Speed fraction (of the speed of the solver) of the first lap: the raw trajectory is followed from there (prompt 07).</summary>
    public float StartSpeedFraction { get; init; } = .72f;
    /// <summary>Growth of the speed fraction per lap where the car tracked its line and reached its speed.</summary>
    public float GrowthPerLap { get; init; } = .03f;
    /// <summary>The speed only grows after a lap whose lateral error is under this, in metres (the feed-forward has caught up with the current speed).</summary>
    public float GrowLateralRmsMeters { get; init; } = .3f;
    /// <summary>A node tracked well when the lateral error is under this, in metres...</summary>
    public float GoodLateralMeters { get; init; } = .35f;
    /// <summary>... and the relative speed error under this; the speed grows where every node within <see cref="GoodHalfWidthNodes"/> tracked well.</summary>
    public float GoodSpeedError { get; init; } = .03f;
    public int GoodHalfWidthNodes { get; init; } = 3;
    /// <summary>Lateral error above which a node counts as lost, in metres; its neighbours slow down (reconciliation).</summary>
    public float LostLateralMeters { get; init; } = 1f;
    /// <summary>Relative cut of the reference speed per lap around a node the car cannot hold.</summary>
    public float ReconcileCut { get; init; } = .01f;
    /// <summary>Relative cut around the node where a lap was lost.</summary>
    public float FailureCut { get; init; } = .05f;
    /// <summary>Nodes before a loss that count as its cause: they slow down and their data is not learned from.</summary>
    public int FailureWindowNodes { get; init; } = 30;
    /// <summary>Excess beyond the corridor limits above which a node slows down, in metres.</summary>
    public float LostExcessMeters { get; init; } = .2f;
    /// <summary>Half width of the stretch that slows down around a node that cannot be held, in nodes.</summary>
    public int ReconcileHalfWidthNodes { get; init; } = 10;
    /// <summary>The reference speed never goes under this fraction of the speed of the solver.</summary>
    public float MinSpeedFraction { get; init; } = .5f;
    /// <summary>Laps driven before the timed one.</summary>
    public int WarmupLaps { get; init; } = OptimalTrajectoryFile.WarmupLaps;
    /// <summary>Run options (tyres start in their window unless set).</summary>
    public LapRunOptions? Run { get; init; }
    /// <summary>Called after each lap (progress display).</summary>
    public Action<IterativeLearningStep>? Progress { get; init; }
}

/// <summary>One lap of the learning (<paramref name="SpeedFraction"/>: mean fraction of the speed of the solver asked).</summary>
public sealed record IterativeLearningStep(int Lap, float SpeedFraction, double Seconds, bool Valid, double LateralRmsMeters, double SpeedRms, int FailureNode, string? FailureReason, float MaxLimitExcessMeters);

/// <summary>Outcome of the learning: the retained trajectory (best valid lap at the full speed factor) and the laps it took.</summary>
public sealed class IterativeLearningResult
{
    /// <summary>True when a valid lap was driven at the full speed factor.</summary>
    public bool Valid { get; init; }
    /// <summary>The trajectory of the retained lap (the last one when no lap was valid); <see cref="OptimalTrajectory.LapSeconds"/> is its lap time.</summary>
    public required OptimalTrajectory Trajectory { get; init; }
    /// <summary>The retained lap (the last one when no lap was valid).</summary>
    public required LapRun Lap { get; init; }
    public required IReadOnlyList<IterativeLearningStep> History { get; init; }
    /// <summary>"converged", "stale" (no faster valid lap for a while) or "laps" (budget used up).</summary>
    public required string StopReason { get; init; }
}

/// <summary>
/// Iterative learning control of the trajectory mode of <see cref="AiDriver"/> (<c>contrat-pilote-ff.md</c>): after each simulated lap the steering and
/// longitudinal feed-forward of the trajectory are corrected from what the car did at each node, a lap later. The first lap asks 72 % of the speed of the solver
/// (the raw trajectory is followed at that fraction, prompt 07); the fraction grows node by node where the car tracks its line, and is cut where it
/// cannot hold the speed (reconciliation; never above the speed of the solver). Everything is deterministic.
/// </summary>
public static class IterativeLearning
{
    /// <summary>What a valid lap showed: the state that produced it and the errors per node, from which the next state is built.</summary>
    private sealed class LapData(float[] steer, float[] longitudinal, float[] fraction, float[] fileTarget, float[] fileLongitudinal, float[] lateral, float[] speedError, bool[] seen, LapNodeStats stats, double lateralRms)
    {
        public double LateralRms { get; } = lateralRms;
        public float[] Steer { get; } = steer;
        public float[] Longitudinal { get; } = longitudinal;
        public float[] Fraction { get; } = fraction;
        public float[] FileTarget { get; } = fileTarget;
        public float[] FileLongitudinal { get; } = fileLongitudinal;
        public float[] Lateral { get; } = lateral;
        public float[] SpeedError { get; } = speedError;
        public bool[] Seen { get; } = seen;
        public LapNodeStats Stats { get; } = stats;
    }

    public static IterativeLearningResult Run(StageSetup stage, in VehicleSpecs specs, OptimalTrajectory start, DrivableCorridor corridor, IterativeLearningOptions? options = null)
    {
        options ??= new IterativeLearningOptions();
        int count = corridor.Count;
        if (options.SmoothingNodes < 1 || options.SmoothingNodes % 2 == 0) throw new ArgumentOutOfRangeException(nameof(options), "The smoothing width must be odd.");
        LapRunOptions run = OptimalLapOptions.WithBlankets(options.Run, in specs) with { RecordWarmupStats = true };
        int warm = corridor.IsLoop ? options.WarmupLaps : 0;
        float steeringRatio = specs.SteeringRatio, kinematicGain = specs.WheelbaseMeters * steeringRatio;

        // The feed-forward is kept as the solver would need it at its own speed; the fraction of that speed asked at each node is the other state.
        float[] solverSpeed = [.. start.TargetSpeedMps];
        float[] steer = [.. start.SteerFeedforwardRad], longitudinal = [.. start.LongitudinalFeedforward], fraction = new float[count];
        Array.Fill(fraction, Math.Clamp(options.StartSpeedFraction, .1f, 1f));
        // Where a lap was lost the fraction asked is a ceiling for the next ones.
        float[] ceiling = new float[count];
        Array.Fill(ceiling, 1f);
        List<IterativeLearningStep> history = [];
        OptimalTrajectory? best = null;
        LapRun? bestLap = null, lastLap = null;
        OptimalTrajectory? lastTrajectory = null;
        LapData? lastValid = null;
        int stale = 0;
        string stop = "laps";

        for (int lapIndex = 0; lapIndex < options.MaxLaps; lapIndex++)
        {
            // The trajectory as the driver reads it: the speeds asked, with the dynamic part of the steering and the longitudinal command following their square.
            float[] fileSteer = new float[count], fileLongitudinal = new float[count], fileTarget = new float[count];
            for (int i = 0; i < count; i++)
            {
                float f2 = fraction[i] * fraction[i], kinematic = kinematicGain * start.ReferenceCurvature[i];
                fileTarget[i] = solverSpeed[i] * fraction[i];
                fileSteer[i] = kinematic + (steer[i] - kinematic) * f2;
                fileLongitudinal[i] = longitudinal[i] * f2;
            }
            OptimalTrajectory current = start with { SteerFeedforwardRad = fileSteer, LongitudinalFeedforward = fileLongitudinal, TargetSpeedMps = fileTarget };
            AiDriver driver = new(in specs, current, corridor);
            LapRun lap = LapSimulation.Run(stage, in specs, driver, warm, run);
            lastLap = lap;
            lastTrajectory = current;

            // Errors per node, on the nodes the last lap attempted went through.
            LapNodeStats stats = lap.Nodes;
            float[] lateral = new float[count], speedError = new float[count];
            bool[] seen = new bool[count];
            double sumLateral = 0, sumSpeed = 0;
            int seenCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (stats.Visits[i] == 0) continue;
                seen[i] = true;
                lateral[i] = -stats.MeanOffLineMeters[i]; // + : the line is to the left of the car
                speedError[i] = (fileTarget[i] - stats.MeanSpeedMps[i]) / MathF.Max(1f, fileTarget[i]);
                sumLateral += (double)lateral[i] * lateral[i];
                sumSpeed += (double)speedError[i] * speedError[i];
                seenCount++;
            }
            double rmsLateral = seenCount > 0 ? Math.Sqrt(sumLateral / seenCount) : double.NaN, rmsSpeed = seenCount > 0 ? Math.Sqrt(sumSpeed / seenCount) : double.NaN;
            IterativeLearningStep step = new(history.Count, MeanOf(fraction), lap.Seconds, lap.Valid, rmsLateral, rmsSpeed, lap.FailureNode, lap.FailureReason, lap.MaxLimitExcessMeters);
            history.Add(step);
            options.Progress?.Invoke(step);

            if (lap.Valid && (best is null || lap.Seconds < best.LapSeconds - 1e-9))
            {
                best = current with { LapSeconds = lap.Seconds };
                bestLap = lap;
                stale = 0;
            }
            else if (++stale >= options.StaleLaps)
            {
                stop = "stale";
                break;
            }
            if (lap.Valid && rmsLateral < options.TargetLateralRmsMeters && rmsSpeed < options.TargetSpeedRms && MinOf(fraction) >= .999f)
            {
                stop = "converged";
                break;
            }

            if (lap.Valid && lap.Finished)
                lastValid = new LapData([.. steer], [.. longitudinal], [.. fraction], fileTarget, fileLongitudinal, lateral, speedError, seen, stats, rmsLateral);
            else
            {
                // A lap lost (or out of the limits): the fraction asked on the stretch that led to it becomes a ceiling, and the next state is built again from the last valid lap.
                int at = lap.FailureNode >= 0 ? lap.FailureNode : MaxExcessNode(stats);
                if (at >= 0)
                    for (int d = -options.FailureWindowNodes; d <= 5; d++)
                    {
                        int i = corridor.Index(at + d);
                        ceiling[i] = MathF.Max(options.MinSpeedFraction, MathF.Min(ceiling[i], fraction[i] - options.FailureCut));
                    }
                if (lastValid is null)
                {
                    for (int i = 0; i < count; i++) fraction[i] = MathF.Min(fraction[i], ceiling[i]);
                    continue;
                }
            }

            LapData data = lastValid!;
            steer = [.. data.Steer];
            longitudinal = [.. data.Longitudinal];
            fraction = [.. data.Fraction];
            Next(data, steer, longitudinal, fraction, ceiling, corridor, options, steeringRatio, data.LateralRms < options.GrowLateralRmsMeters);
        }

        OptimalTrajectory result = best ?? lastTrajectory!;
        return new IterativeLearningResult
        {
            Valid = best is not null, Trajectory = result, Lap = bestLap ?? lastLap!, History = history, StopReason = stop,
        };
    }

    private static int MaxExcessNode(LapNodeStats stats)
    {
        int at = -1;
        float worst = float.NegativeInfinity;
        for (int i = 0; i < stats.LimitExcessMeters.Length; i++)
            if (stats.Visits[i] > 0 && stats.LimitExcessMeters[i] > worst) { worst = stats.LimitExcessMeters[i]; at = i; }
        return at;
    }

    /// <summary>The next state from what a valid lap showed (in place on the arrays of that lap's state): the feed-forward corrected, the speeds cut where the car did not hold
    /// and grown where it tracked well, below the ceilings.</summary>
    private static void Next(LapData d, float[] steer, float[] longitudinal, float[] fraction, float[] ceiling, DrivableCorridor corridor, IterativeLearningOptions options, float steeringRatio, bool mayGrow)
    {
        int count = corridor.Count;
        float[] steerCorrection = new float[count], speedCorrection = new float[count];
        for (int i = 0; i < count; i++)
        {
            if (!d.Seen[i]) continue;
            float f2 = fraction[i] * fraction[i];
            int p = (int)MathF.Round(options.PreviewSeconds * MathF.Max(1f, d.FileTarget[i]) / corridor.SpacingMeters);
            int a = corridor.Index(i + p), b = corridor.Index(i + p + 1);
            float ahead = d.Seen[a] ? Math.Clamp(d.Lateral[a], -1.5f, 1.5f) : 0f, next = d.Seen[b] ? Math.Clamp(d.Lateral[b], -1.5f, 1.5f) : ahead;
            steerCorrection[i] = steeringRatio * (options.SteerGain * ahead + options.SteerDerivativeGain * (next - ahead)) / f2;
            speedCorrection[i] = options.SpeedGain * d.SpeedError[i] / f2;
        }
        steerCorrection = Smooth(steerCorrection, corridor, options.SmoothingNodes);
        speedCorrection = Smooth(speedCorrection, corridor, options.SmoothingNodes);
        for (int i = 0; i < count; i++)
        {
            steer[i] += steerCorrection[i];
            longitudinal[i] = Math.Clamp(longitudinal[i] + speedCorrection[i], -1f, 1f);
        }

        float[] cut = new float[count];
        bool[] good = new bool[count];
        for (int i = 0; i < count; i++)
        {
            if (!d.Seen[i]) continue;
            bool lost = MathF.Abs(d.Lateral[i]) > options.LostLateralMeters || d.Stats.LimitExcessMeters[i] > options.LostExcessMeters ||
                (d.SpeedError[i] > .02f && d.FileLongitudinal[i] >= .99f * fraction[i] * fraction[i]);
            if (lost) Flag(cut, corridor, i, options.ReconcileHalfWidthNodes, options.ReconcileCut);
            good[i] = MathF.Abs(d.Lateral[i]) < options.GoodLateralMeters && d.SpeedError[i] < options.GoodSpeedError;
        }
        for (int i = 0; i < count; i++)
        {
            if (cut[i] > 0f)
            {
                fraction[i] = MathF.Max(options.MinSpeedFraction, fraction[i] * (1f - cut[i]));
                continue;
            }
            bool grow = true;
            for (int k = -options.GoodHalfWidthNodes; k <= options.GoodHalfWidthNodes && grow; k++) grow = good[corridor.Index(i + k)];
            if (grow && mayGrow) fraction[i] = MathF.Min(ceiling[i], fraction[i] + options.GrowthPerLap);
            fraction[i] = MathF.Min(fraction[i], MathF.Max(ceiling[i], options.MinSpeedFraction));
        }
    }

    private static float MeanOf(float[] values) { double sum = 0; foreach (float v in values) sum += v; return (float)(sum / values.Length); }
    private static float MinOf(float[] values) { float min = float.PositiveInfinity; foreach (float v in values) min = MathF.Min(min, v); return min; }

    private static void Flag(float[] cut, DrivableCorridor corridor, int node, int halfWidth, float value)
    {
        for (int d = -halfWidth; d <= halfWidth; d++)
        {
            int i = corridor.Index(node + d);
            cut[i] = MathF.Max(cut[i], value);
        }
    }

    /// <summary>Centred moving average (zero phase) of <paramref name="width"/> nodes, wrapped on a loop and held at the ends of an open course.</summary>
    private static float[] Smooth(float[] values, DrivableCorridor corridor, int width)
    {
        if (width <= 1) return values;
        float[] result = new float[values.Length];
        int half = width / 2;
        for (int i = 0; i < values.Length; i++)
        {
            float sum = 0;
            for (int d = -half; d <= half; d++) sum += values[corridor.Index(i + d)];
            result[i] = sum / width;
        }
        return result;
    }
}
