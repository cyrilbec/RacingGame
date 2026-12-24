using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Physics.Track;

namespace RacingGame.AI;

/// <summary>Limits of one simulated run of <see cref="LapSimulation"/>.</summary>
public sealed record LapRunOptions
{
    /// <summary>Simulated time after which the run is abandoned, in seconds (warm-up laps included).</summary>
    public float MaxSimulatedSeconds { get; init; } = 600f;
    /// <summary>Distance from its line at which the run is declared lost, in metres (a spin or an excursion).</summary>
    public float FailureOffLineMeters { get; init; } = 4f;
    /// <summary>How far the car centre may go past the corridor limits before the lap breaks the track-limits rule, in metres.
    /// It absorbs the tracking error of the driver around a line that already stays inside the limits.</summary>
    public float LimitToleranceMeters { get; init; } = .25f;
    /// <summary>Distance driven before the failure checks apply, in metres: the car starts on the road axis, possibly far from its line.</summary>
    public float FailureGraceMeters { get; init; } = 50f;
    /// <summary>Air temperature and tyre blankets at the start of the run (null: 20 °C, no blanket).</summary>
    public TireStartConditions? TireStart { get; init; }
    /// <summary>Called with the loop count and the vehicle snapshot each time the driver completes a loop.</summary>
    public Action<int, VehicleRenderSnapshot>? LoopCompleted { get; init; }
    /// <summary>Runs the car as an opponent of a race: the session ticks at <see cref="SimulationRate.DefaultFrequencyHz"/> and the solver (10-element brush)
    /// and the driver advance at <see cref="PhysicsModelRevision.OpponentHz"/> through the cadence of <c>OpponentScheduler</c>. False (default): the player model, unchanged to the bit.</summary>
    public bool OpponentModel { get; init; }
    /// <summary>Called with every published step of the run (diagnostic tools); null: nothing is called.</summary>
    public Action<PublishedStep>? StepObserver { get; init; }
    /// <summary>Called by <see cref="LapSimulation.Run"/> after every step with the car itself, to read what the frame does not carry (visualisation tool); null: nothing is called.</summary>
    public Action<VehicleSimulator>? CarObserver { get; init; }
    /// <summary>Pose of the car at the start of the run (null: the spawn of the stage). The driver places itself on its line from that pose.</summary>
    public VehicleSpawn? Spawn { get; init; }
}

/// <summary>Marks the instance a <see cref="LapRunOptions.StepObserver"/> is bound to (<c>observer.See</c>) as reading nothing of the presentation of the published frame
/// (<c>Vehicle.Presentation</c>: tyre temperatures, suspension, dashboard...), only its state, the telemetry, the commands and the time. <see cref="LapSimulation.RunStint"/> then
/// publishes frames reduced to the state, the force feedback and the gear change, and the solver builds no snapshot. Without a step observer the same holds.</summary>
public interface IPresentationFreeObserver
{
}

/// <summary>A stint: laps timed back to back by one driver after warm-up laps (<see cref="LapSimulation.RunStint"/>).</summary>
public sealed record StintRun
{
    /// <summary>Timed laps completed, in order, in seconds.</summary>
    public required IReadOnlyList<double> LapSeconds { get; init; }
    /// <summary>The stint was lost.</summary>
    public bool Lost { get; init; }
    /// <summary>Index of the lap lost, warm-up laps included; -1 without a loss.</summary>
    public int LostAtLap { get; init; } = -1;
    /// <summary>"offline", "spin", "fuel" (stopped, tank empty) or "timeout"; null without a loss.</summary>
    public string? LossReason { get; init; }
    /// <summary>Node of the line the car was closest to when the stint was lost; -1 without a loss.</summary>
    public int LostAtNode { get; init; } = -1;
    /// <summary>Largest distance from the line over the timed laps, in metres.</summary>
    public float MaxOffLineMeters { get; init; }
    /// <summary>Timed laps that went beyond the limits by more than <see cref="LapRunOptions.LimitToleranceMeters"/>.</summary>
    public int LimitExcessLaps { get; init; }
}

/// <summary>What the timed lap of a run showed at every node of the corridor: the signals the learning reads.</summary>
public sealed class LapNodeStats(int count)
{
    /// <summary>Largest distance from the line, in metres.</summary>
    public float[] OffLineMeters { get; } = new float[count];
    /// <summary>Largest gap between the actual yaw rate and the one the path asks for, in rad/s.</summary>
    public float[] YawErrorRadPerSec { get; } = new float[count];
    /// <summary>Largest tyre grip utilisation of the four wheels (solver telemetry, about one at the peak of the tyre).</summary>
    public float[] GripUse { get; } = new float[count];
    /// <summary>Mean of the largest grip utilisation of the four wheels over the steps spent at the node.</summary>
    public float[] GripMean { get; } = new float[count];
    /// <summary>Steps of the timed lap spent at each node.</summary>
    public int[] Visits { get; } = new int[count];
    /// <summary>Smallest ratio of actual speed to the target read ahead; below one the car did not reach the profile.</summary>
    public float[] SpeedRatio { get; } = Enumerable.Repeat(float.PositiveInfinity, count).ToArray();
    /// <summary>Largest excess of the car centre beyond the corridor limits, in metres (negative: margin left).</summary>
    public float[] LimitExcessMeters { get; } = Enumerable.Repeat(float.NegativeInfinity, count).ToArray();
}

/// <summary>Outcome of one simulated run: the timed lap, its validity, and what happened at each node.</summary>
public sealed record LapRun
{
    /// <summary>The timed lap ended: the start, the checkpoints in order and the finish line were crossed.</summary>
    public bool Finished { get; init; }
    /// <summary>Every gate was crossed in order (a finished lap implies it; a lost one has not).</summary>
    public bool GatesInOrder { get; init; }
    /// <summary>The car centre stayed within the corridor limits (plus the tolerance) over the timed lap.</summary>
    public bool LimitsRespected { get; init; }
    public bool Valid => Finished && GatesInOrder && LimitsRespected;
    /// <summary>Time of the timed lap between the start gate and the finish gate, in seconds; zero when not finished.</summary>
    public double Seconds { get; init; }
    /// <summary>Largest distance from the line over the timed lap, in metres.</summary>
    public float MaxOffLineMeters { get; init; }
    /// <summary>Largest excess of the car centre beyond the corridor limits over the timed lap, in metres (negative: margin left).</summary>
    public float MaxLimitExcessMeters { get; init; }
    public float MaxFrontTireC { get; init; }
    public float MaxRearTireC { get; init; }
    /// <summary>Node of the line where the run was lost, or -1.</summary>
    public int FailureNode { get; init; } = -1;
    /// <summary>Why the run was lost: "off-line" (too far from the line), "spin" (heading error), "timeout" (simulated time spent), or null.</summary>
    public string? FailureReason { get; init; }
    /// <summary>Steps simulated, warm-up laps included.</summary>
    public int Steps { get; init; }
    public required LapNodeStats Nodes { get; init; }
}

/// <summary>
/// Drives an <see cref="AiDriver"/> through a real <see cref="PhysicsSession"/> and times one lap with the stage gates.
/// On a loop the session keeps running past the first finish (its own chrono stops there), so the lap is timed by a
/// separate <see cref="StageTiming"/> armed shortly before the start line once <c>warmupLaps</c> laps have been
/// driven by the same driver: the tyres are warm and the lap is a flying one. On an open stage the run is the stage
/// itself, from the spawn point (no warm-up is possible without a second attempt).
/// </summary>
public static class LapSimulation
{
    private const int ArmNodes = 8;

    private static (VehicleSimulator Simulator, PhysicsSession Session, int RateHz) CreateSession(StageSetup stage, in VehicleSpecs specs, AiDriver driver,
        IDriverCommandSource? source, LapRunOptions options, TrackRubberState? rubber, TrackWaterState? water, bool presentation = true)
    {
        if (!options.OpponentModel)
        {
            VehicleSimulator plain = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Rubber: rubber, Water: water, Tires: options.TireStart));
            return (plain, new PhysicsSession(plain, source ?? driver, stage.Course, stage.Terrain), PhysicsSession.ReferenceFrequencyHz);
        }
        // As RaceComposition.OpponentSolverFactory builds an opponent: brush of 10 elements, stepped at the opponent rate by the scheduler's accumulator.
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Rubber: rubber, Water: water, Tires: options.TireStart,
            BrushElements: PhysicsModelRevision.OpponentElementCount));
        SimulationRate rate = new(SimulationRate.DefaultFrequencyHz);
        OpponentCadence cadence = new(rate.FrequencyHz);
        PhysicsSession session = new(new OpponentCadenceSolver(simulator, cadence, presentation), new OpponentCadenceSource(source ?? driver, cadence), stage.Course, stage.Terrain, rate);
        return (simulator, session, rate.FrequencyHz);
    }

    /// <param name="driver">The driver, fresh or not: the session resets it.</param>
    /// <param name="source">The command source the session calls; defaults to <paramref name="driver"/>. A recorder wrapping
    /// the driver goes here (the driver is still read for its line and diagnostics).</param>
    public static LapRun Run(StageSetup stage, in VehicleSpecs specs, AiDriver driver, int warmupLaps,
        LapRunOptions? options = null, IDriverCommandSource? source = null, TrackRubberState? rubber = null, TrackWaterState? water = null)
    {
        options ??= new LapRunOptions();
        RacingLine line = driver.Line;
        DrivableCorridor corridor = line.Corridor;
        int count = corridor.Count;
        bool loop = corridor.IsLoop;
        int warm = loop ? Math.Max(0, warmupLaps) : 0;

        (VehicleSimulator simulator, PhysicsSession session, int rateHz) = CreateSession(stage, in specs, driver, source, options, rubber, water);
        VehicleSpawn spawn = options.Spawn ?? stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);

        StageTiming timing = new(stage.Course);
        bool armed = !loop;
        if (armed) timing.Reset(new StageSample(spawn.PositionMeters, 0d));
        LapNodeStats nodes = new(count);
        string? reason = null;
        float maxOffLine = 0, maxExcess = float.NegativeInfinity, maxFront = 0, maxRear = 0;
        int steps = 0, limit = (int)(options.MaxSimulatedSeconds * rateHz), failure = -1;
        bool finished = false, outside = false;
        double seconds = 0;
        int loopsSeen = 0;

        while (steps < limit)
        {
            PublishedStep step = session.Advance();
            steps++;
            options.StepObserver?.Invoke(step);
            options.CarObserver?.Invoke(simulator);
            if (driver.LoopsCompleted > loopsSeen)
            {
                loopsSeen = driver.LoopsCompleted;
                options.LoopCompleted?.Invoke(loopsSeen, simulator.ReadSnapshot());
            }
            Vector3 position = step.Vehicle.State.PositionMeters;
            if (!armed && driver.LoopsCompleted == warm && driver.NodeIndex >= count - ArmNodes)
            {
                timing.Reset(new StageSample(position, step.SimulationTimeSeconds));
                armed = true;
            }

            if (driver.ProgressMeters > options.FailureGraceMeters)
            {
                if (MathF.Abs(driver.OffLineMeters) > options.FailureOffLineMeters) reason = "off-line";
                else if (MathF.Abs(driver.HeadingErrorRad) > 1.3f) reason = "spin";
                if (reason is not null)
                {
                    failure = driver.NodeIndex;
                    break;
                }
            }
            if (!armed) continue;

            StageStatus status = timing.Advance(new StageSample(position, step.SimulationTimeSeconds));
            if (status.IsRunning)
            {
                int node = driver.NodeIndex;
                float speed = step.Vehicle.State.LinearVelocityMps.Length();
                float offLine = MathF.Abs(driver.OffLineMeters);
                nodes.Visits[node]++;
                maxOffLine = MathF.Max(maxOffLine, offLine);
                nodes.OffLineMeters[node] = MathF.Max(nodes.OffLineMeters[node], offLine);
                nodes.YawErrorRadPerSec[node] = MathF.Max(nodes.YawErrorRadPerSec[node], MathF.Abs(driver.YawErrorRadPerSec));
                if (driver.TargetSpeedMps > 1f)
                    nodes.SpeedRatio[node] = MathF.Min(nodes.SpeedRatio[node], speed / driver.TargetSpeedMps);
                if (step.Telemetry is { } wheels)
                {
                    float use = MathF.Max(MathF.Max(wheels.FrontLeft.GripUtilization, wheels.FrontRight.GripUtilization),
                        MathF.Max(wheels.RearLeft.GripUtilization, wheels.RearRight.GripUtilization));
                    nodes.GripUse[node] = MathF.Max(nodes.GripUse[node], use);
                    nodes.GripMean[node] += use;
                }
                Vector2 along = Vector2.Normalize(corridor.Centre(node + 1) - corridor.Centre(node - 1));
                float offset = Vector2.Dot(new Vector2(position.X, position.Y) - corridor.Centre(node), new Vector2(along.Y, -along.X));
                float excess = MathF.Max(offset - corridor.UpperOffset(node), corridor.LowerOffset(node) - offset);
                nodes.LimitExcessMeters[node] = MathF.Max(nodes.LimitExcessMeters[node], excess);
                maxExcess = MathF.Max(maxExcess, excess);
                if (excess > options.LimitToleranceMeters) outside = true;
                if (step.Vehicle.Presentation.TireTemperatureC is Vector4 tires)
                {
                    maxFront = MathF.Max(maxFront, MathF.Max(tires.X, tires.Y));
                    maxRear = MathF.Max(maxRear, MathF.Max(tires.Z, tires.W));
                }
            }
            if (status.IsFinished)
            {
                finished = status.CheckpointsPassed == status.CheckpointCount;
                seconds = status.ElapsedSeconds;
                break;
            }
        }
        for (int i = 0; i < count; i++)
            if (nodes.Visits[i] > 0) nodes.GripMean[i] /= nodes.Visits[i];
        return new LapRun
        {
            Finished = finished, GatesInOrder = finished, LimitsRespected = !outside,
            Seconds = finished ? seconds : 0, MaxOffLineMeters = maxOffLine,
            MaxLimitExcessMeters = float.IsFinite(maxExcess) ? maxExcess : 0f,
            MaxFrontTireC = maxFront, MaxRearTireC = maxRear, FailureNode = failure, FailureReason = reason ?? (finished || steps < limit ? null : "timeout"), Steps = steps, Nodes = nodes,
        };
    }

    /// <summary>Drives <paramref name="driver"/> from <see cref="LapRunOptions.Spawn"/> (or the spawn of the stage) until <paramref name="until"/> answers true for a published
    /// step or <see cref="LapRunOptions.MaxSimulatedSeconds"/> is spent; no failure rule applies. Returns the simulated seconds.</summary>
    public static float Drive(StageSetup stage, in VehicleSpecs specs, AiDriver driver, LapRunOptions options, Func<PublishedStep, bool> until,
        TrackRubberState? rubber = null, TrackWaterState? water = null)
    {
        (VehicleSimulator simulator, PhysicsSession session, int rateHz) = CreateSession(stage, in specs, driver, null, options, rubber, water);
        VehicleSpawn spawn = options.Spawn ?? stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        long limit = (long)(options.MaxSimulatedSeconds * rateHz), steps = 0;
        while (steps < limit)
        {
            PublishedStep step = session.Advance();
            steps++;
            options.StepObserver?.Invoke(step);
            if (until(step)) break;
        }
        session.Dispose();
        _ = simulator;
        return steps / (float)rateHz;
    }

    /// <summary>
    /// Drives <paramref name="driver"/> through <paramref name="warmupLaps"/> warm-up laps, then times <paramref name="laps"/> laps back to back
    /// (the timing is re-armed at each finish line). The stint stops at the first loss, with the same rules as <see cref="Run"/>.
    /// </summary>
    public static StintRun RunStint(StageSetup stage, in VehicleSpecs specs, AiDriver driver, int warmupLaps, int laps,
        LapRunOptions? options = null, TrackRubberState? rubber = null, TrackWaterState? water = null)
    {
        options ??= new LapRunOptions();
        DrivableCorridor corridor = driver.Line.Corridor;
        int count = corridor.Count;
        int warm = corridor.IsLoop ? Math.Max(0, warmupLaps) : 0;
        // The stint reads the state and the time of the steps; its observer, if any, may say it reads no more (the frame is then reduced, with the same state to the bit).
        bool presentation = options.StepObserver is { } observer && observer.Target is not IPresentationFreeObserver;
        (VehicleSimulator simulator, PhysicsSession session, int rateHz) = CreateSession(stage, in specs, driver, null, options, rubber, water, presentation);
        VehicleSpawn spawn = options.Spawn ?? stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);

        StageTiming timing = new(stage.Course);
        bool armed = !corridor.IsLoop;
        if (armed) timing.Reset(new StageSample(spawn.PositionMeters, 0d));
        List<double> times = [];
        string? reason = null;
        float maxOffLine = 0;
        int excessLaps = 0, lostAt = -1, lostNode = -1;
        bool lapOutside = false;
        long limit = (long)(options.MaxSimulatedSeconds * (warm + Math.Max(1, laps)) * rateHz);
        long steps = 0;
        StageSample previous = new(spawn.PositionMeters, 0d);

        while (steps < limit && times.Count < laps)
        {
            PublishedStep step = session.Advance();
            steps++;
            options.StepObserver?.Invoke(step);
            Vector3 position = step.Vehicle.State.PositionMeters;
            StageSample sample = new(position, step.SimulationTimeSeconds);
            if (!armed && driver.LoopsCompleted >= warm && driver.NodeIndex >= count - ArmNodes)
            {
                timing.Reset(sample);
                armed = true;
            }
            if (driver.ProgressMeters > options.FailureGraceMeters)
            {
                if (MathF.Abs(driver.OffLineMeters) > options.FailureOffLineMeters) reason = "offline";
                else if (MathF.Abs(driver.HeadingErrorRad) > 1.3f) reason = "spin";
                if (reason is not null) { lostAt = driver.LoopsCompleted; lostNode = driver.NodeIndex; break; }
            }
            if (armed)
            {
                StageStatus status = timing.Advance(sample);
                if (status.IsRunning)
                {
                    maxOffLine = MathF.Max(maxOffLine, MathF.Abs(driver.OffLineMeters));
                    int node = driver.NodeIndex;
                    Vector2 along = Vector2.Normalize(corridor.Centre(node + 1) - corridor.Centre(node - 1));
                    float offset = Vector2.Dot(new Vector2(position.X, position.Y) - corridor.Centre(node), new Vector2(along.Y, -along.X));
                    float excess = MathF.Max(offset - corridor.UpperOffset(node), corridor.LowerOffset(node) - offset);
                    if (excess > options.LimitToleranceMeters) lapOutside = true;
                }
                if (status.IsFinished)
                {
                    if (status.CheckpointsPassed != status.CheckpointCount) { reason = "offline"; lostAt = driver.LoopsCompleted; lostNode = driver.NodeIndex; break; }
                    times.Add(status.ElapsedSeconds);
                    if (lapOutside) excessLaps++;
                    lapOutside = false;
                    // The next lap starts at this very line: re-arm from the previous sample so the crossing is seen at the same step.
                    if (times.Count < laps)
                    {
                        timing.Reset(previous);
                        timing.Advance(sample);
                    }
                }
            }
            previous = sample;
            // Une voiture arrêtée réservoir vide n'ira pas plus loin : le dire, sans dépenser le reste du temps simulé.
            if (specs.Fuel is not null && steps % rateHz == 0 && step.Vehicle.State.LinearVelocityMps.LengthSquared() < 1f && driver.ProgressMeters > options.FailureGraceMeters
                && simulator.ReadTelemetry().FuelLevelKg <= 0f) { reason = "fuel"; lostAt = driver.LoopsCompleted; lostNode = driver.NodeIndex; break; }
        }
        if (reason is null && times.Count < laps) { reason = "timeout"; lostAt = driver.LoopsCompleted; lostNode = driver.NodeIndex; }
        session.Dispose();
        return new StintRun
        {
            LapSeconds = times, Lost = reason is not null, LostAtLap = lostAt, LossReason = reason, LostAtNode = lostNode,
            MaxOffLineMeters = maxOffLine, LimitExcessLaps = excessLaps,
        };
    }
}
