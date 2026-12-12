using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Opponent workers: clusters, execution order, water journal and worker threads.</summary>
public sealed partial class PhysicsSession
{
    // Planification à 550 Hz des adversaires du mode nouveau (C2) ; null tant qu'aucun adversaire n'en est : la session est alors celle d'avant.
    private OpponentScheduler? _scheduler;

    /// <summary>Planification des adversaires du mode nouveau, null sans eux (contrôles).</summary>
    internal OpponentScheduler? Scheduler => _scheduler;

    private void ScheduleIfNewMode(IVehicleSimulation opponentSolver, int index)
    {
        if (opponentSolver is IPhysicsModelSource { PhysicsModelRevision: > PhysicsModelRevision.Historical })
            (_scheduler ??= new OpponentScheduler(Rate.FrequencyHz, MaxOpponents)).Schedule(index);
        // Phase de la sous-cadence thermique : indice de grille (le joueur est 0) modulo N (C2). Le joueur garde la phase 0.
        if (opponentSolver is ITireAmbientReceiver receiver) receiver.SetTireSubRatePhase(index + 1, Rate.FrequencyHz);
    }

    // Un adversaire du mode nouveau garde son dernier état publié entre deux de ses pas : il se relit du solveur restauré.
    private void RefreshScheduledOpponents()
    {
        for (int i = 0; i < _opponentCount; i++)
            if (_scheduler?.IsScheduled(i) == true && _opponentStepSources[i] is { } stepSource)
            {
                VehicleFrame frame = stepSource.ReadFrame();
                _opponentResults[i] = VehicleStepResult.From(in frame);
            }
    }

    private int _opponentWorkers;
    private long _parallelOpponentSteps, _serialOpponentSteps;

    // Clusters. Buffers allocated by the first AddOpponent; R and K derived once by the Configure* calls.
    private WheelFootprint[] _footprints = [];
    private float[] _opponentSpeeds = [];
    // _clusterEnd[c] = end, in _opponentOrder, of cluster c; cluster c starts where cluster c - 1 ends.
    private int[] _clusterOf = [], _opponentOrder = [], _clusterEnd = [];
    private int _clusterCount;
    private WheelVolumeJournal[] _opponentJournals = [];
    private float _clusterReachMeters, _clusterCurvatureFactor = 1f;
    // Footprints are read after each step for the next one: unusable after a Reset or a LoadState (the cars have moved).
    private bool _footprintsStale = true;

    /// <summary>0 keeps the serial path. Call before the first <see cref="Reset"/> (which creates the threads), never during a batch.</summary>
    public void ConfigureOpponentWorkers(int workers) { _opponentWorkers = Math.Max(0, workers); _footprintsStale = true; }

    /// <summary>Default composition: half the logical processors minus two (the simulation, the force feedback and the main thread), at most 6; none below 4 opponents.</summary>
    public static int DefaultOpponentWorkers(int opponents) =>
        opponents < 4 ? 0 : Math.Clamp(Environment.ProcessorCount / 2 - 2, 0, 6);

    /// <summary>Opponent steps done in parallel since construction.</summary>
    public long ParallelOpponentSteps => _parallelOpponentSteps;

    /// <summary>Opponent steps done serially since construction.</summary>
    public long SerialOpponentSteps => _serialOpponentSteps;

    private void AllocateOpponentBuffers()
    {
        _footprints = new WheelFootprint[MaxOpponents];
        _opponentSpeeds = new float[MaxOpponents];
        _clusterOf = new int[MaxOpponents];
        _opponentOrder = new int[MaxOpponents];
        _clusterEnd = new int[MaxOpponents + 1];
        _faultFields = new string?[MaxOpponents];
        _faultExceptions = new Exception?[MaxOpponents];
        _opponentJournals = new WheelVolumeJournal[MaxOpponents];
        for (int i = 0; i < MaxOpponents; i++) _opponentJournals[i] = new WheelVolumeJournal();
    }

    /// <summary>
    /// R = max of the access reaches of the rubber and water grids, K = 1 + (half width + R)·κmax with κmax the largest route curvature
    /// (the road coordinates stretch in a bend): computed once, at configuration.
    /// </summary>
    private void RefreshClusterGeometry()
    {
        float reach = 0f, half = 0f;
        RoadAlignment? road = null;
        if (_trackRubber is { } rubber) { reach = rubber.AccessReachMeters; half = rubber.Grid.HalfWidthMeters; road = rubber.Road; }
        if (_trackWater is { } water)
        {
            reach = MathF.Max(reach, water.AccessReachMeters);
            half = MathF.Max(half, water.Layout.HalfWidthMeters);
            road ??= water.Road;
        }
        float maxCurvature = 0f;
        if (road is not null)
            for (int i = 0; i < road.Frames.Count; i++) maxCurvature = MathF.Max(maxCurvature, MathF.Abs(road.Frames[i].Curvature));
        _clusterReachMeters = reach;
        _clusterCurvatureFactor = 1f + (half + reach) * maxCurvature;
    }

    /// <summary>
    /// Fills <see cref="_opponentOrder"/>: opponents by index when no cluster applies (no worker, a shared track the sources read or
    /// calibrate on, or stale footprints), else cluster by cluster and by index inside a cluster. Equal to the index order for the
    /// state of the grids because two clusters share no cell. Returns true for the index order.
    /// </summary>
    private bool BuildOpponentOrder()
    {
        int count = _opponentCount;
        bool grids = _trackRubber is not null || _trackWater is not null;
        bool clustered = _opponentWorkers > 0 && (!grids || !_footprintsStale) && _trackRubber?.DepositObserved is null;
        for (int i = 0; clustered && i < count; i++) clustered = !_opponentSources[i].ReadsSharedTrackState;
        int clusters = 1;
        if (clustered && grids)
        {
            for (int i = 0; i < count; i++) _opponentSpeeds[i] = _opponentResults[i].State.LinearVelocityMps.Length();
            clusters = OpponentClusters.Build(_footprints.AsSpan(0, count), _opponentSpeeds.AsSpan(0, count), _clusterReachMeters,
                _clusterCurvatureFactor, Rate.StepDeltaSeconds, sharedTrack: true, _clusterOf.AsSpan(0, count));
        }
        else if (clustered)
        {
            // No shared rubber or water: nothing couples the cars, one cluster each.
            clusters = count;
            for (int i = 0; i < count; i++) _clusterOf[i] = i;
        }
        _clusterCount = clusters;
        if (!clustered || clusters <= 1)
        {
            for (int i = 0; i < count; i++) _opponentOrder[i] = i;
            return true;
        }
        // Stable counting sort on the cluster number: clusters by smallest index, indices increasing inside a cluster.
        Span<int> end = _clusterEnd.AsSpan(0, clusters + 1);
        end.Clear();
        for (int i = 0; i < count; i++) end[_clusterOf[i] + 1]++;
        for (int c = 0; c < clusters; c++) end[c + 1] += end[c];
        // Here end[c] is the start of cluster c; filling advances it to the end of cluster c.
        for (int i = 0; i < count; i++) _opponentOrder[end[_clusterOf[i]]++] = i;
        return false;
    }

    private void ResolveCarContacts() =>
        CarContactCount += CarContactSolver.Resolve(_bodies, _boundCenters, _boundRadii, _opponentCount + 1);

    private OpponentStates CollectOpponents()
    {
        OpponentStates states = default;
        for (int i = 0; i < _opponentCount; i++) states[i] = OpponentState.From(in _opponentResults[i]);
        return states;
    }
    /// <summary>Reads the footprint of opponent <paramref name="i"/> after its step; a solver without it forces the serial order.</summary>
    private void ReadOpponentFootprint(int i)
    {
        if (_opponentStepSources[i] is { } source) source.ReadFootprint(out _footprints[i]);
        else _footprints[i] = new WheelFootprint { OffGrid = true };
    }

    /// <summary>Steps the opponents with the same observation as the player (same step, same assist track): by index, or by cluster on the workers.</summary>
    private void AdvanceOpponents(long tick)
    {
        DriverStep step = new(tick, Rate.StepDeltaSeconds, Attempt);
        bool byIndex = BuildOpponentOrder();
        // The water volumes thrown by the opponents go to one journal per car, replayed by index after them:
        // the order of the additions to the cumulated volume stays player, opponent 0, 1, ... whatever the execution order.
        bool journaled = _trackWater is not null;
        if (!byIndex && _opponentWorkers > 0 && _workerThreads.Length > 0)
        {
            _parallelOpponentSteps++;
            AdvanceOpponentsParallel(tick, in step, journaled);
            return;
        }
        _serialOpponentSteps++;
        bool completed = false;
        int faulted = -1;
        string? faultField = null;
        try
        {
            for (int k = 0; k < _opponentCount; k++)
            {
                int i = _opponentOrder[k];
                if (journaled) TrackWaterState.JournalOnThisThread = _opponentJournals[i];
                if (StepOpponent(i, in step) is not { } nonFinite) continue;
                // Outside the index order the lowest failing index is reported, as the serial order would have.
                if (faulted < 0 || i < faulted) { faulted = i; faultField = nonFinite; }
                if (byIndex) break;
            }
            completed = faulted < 0;
        }
        finally { FinishJournals(journaled, completed); }
        if (faulted >= 0) throw new SimulationFaultException(tick, $"opponent {faulted} {faultField}");
        _footprintsStale = false;
    }

    /// <summary>Replays the opponents' water journals by index when the phase succeeded, else drops them.</summary>
    private void FinishJournals(bool journaled, bool completed)
    {
        if (!journaled) return;
        TrackWaterState.JournalOnThisThread = null;
        for (int i = 0; i < _opponentCount; i++)
        {
            if (completed) _trackWater!.ReplayJournal(_opponentJournals[i]);
            else _opponentJournals[i].Clear();
        }
    }

    /// <summary>Steps opponent <paramref name="i"/>; returns the name of its first non-finite field, or null.</summary>
    private string? StepOpponent(int i, in DriverStep step)
    {
        IDriverCommandSource source = _opponentSources[i];
        // Adversaire du mode nouveau : un tick sur deux environ (550 Hz), avec le pas exact écoulé ; entre deux pas son dernier état est maintenu.
        // Un adversaire historique avance à chaque tick avec le pas de session, comme avant (les mêmes opérations, les mêmes bits).
        float dt = Rate.StepDeltaSeconds;
        DriverStep carStep = step;
        if (_scheduler is { } scheduler && scheduler.IsScheduled(i))
        {
            if (!scheduler.TryAdvance(i, out int ticks)) return null;
            dt = ticks * Rate.StepDeltaSeconds;
            carStep = step with { DeltaSeconds = dt };
        }
        VehicleState state = _opponentResults[i].State;
        DriverObservation observation = DriverObservation.FromState(
            state.PositionMeters, state.Orientation, state.LinearVelocityMps, state.EngineRpm,
            source.UsesTarmacAssist ? assistTrack : null, _opponentResults[i].GearChange, state.AngularVelocityRadPerSec.Z);
        DriverInputs command = source.GetCommand(in carStep, in observation);
        if (_opponentStepSources[i] is { } lightSource)
            _opponentResults[i] = lightSource.Advance(dt, in command, in _wakes[i + 1]);
        else
        {
            VehicleFrame opponentFrame = _opponentSolvers[i].Step(dt, in command);
            _opponentResults[i] = VehicleStepResult.From(in opponentFrame);
        }
        if (_opponentWorkers > 0 && (_trackRubber is not null || _trackWater is not null)) ReadOpponentFootprint(i);
        return SimulationHealth.FirstNonFinite(in _opponentResults[i]);
    }

    // ---- Workers: dedicated threads, no lock, 0 byte per step -----------------------------------
    // Phase state, written by the simulation thread before it publishes _claim (release) and stable until every cluster is done:
    // _phaseStep, _phaseJournaled, _opponentOrder, _clusterEnd, _clusterCount.
    // _claim packs (generation << 16) | (clusters << 8) | next cluster to take: one read tells a worker whether a cluster is left in
    // that very phase, and the compare-exchange can only succeed while the phase it read is still the current one.

    private Thread[] _workerThreads = [];
    private ManualResetEventSlim? _wake;
    private volatile bool _stopWorkers, _batchActive;
    private bool _workerPrioritySynced, _disposed;
    private long _claim, _generation;
    private int _clustersDone, _workersStarted;
    private bool _phaseJournaled;
    private DriverStep _phaseStep;
    private string?[] _faultFields = [];
    private Exception?[] _faultExceptions = [];

    private static readonly long WorkerIdleSpinTicks = Stopwatch.Frequency * 50 / 1_000_000;

    /// <summary>Creates the worker threads once (first Reset, on the simulation thread whose priority they take).</summary>
    private void EnsureWorkerThreads()
    {
        if (_opponentWorkers <= 0 || _opponentCount < 2 || _workerThreads.Length > 0 || _disposed) return;
        int count = Math.Min(_opponentWorkers, MaxOpponents - 1);
        _wake = new ManualResetEventSlim(false);
        // The first blocking wait allocates the event's lock object: take it now, not at the first sleep of a worker (possibly mid-batch).
        _wake.Wait(1);
        Volatile.Write(ref _workersStarted, 0);
        Thread[] threads = new Thread[count];
        for (int n = 0; n < count; n++)
        {
            threads[n] = new Thread(WorkerLoop) { IsBackground = true, Name = $"RacingGame.OpponentWorker.{n}", Priority = Thread.CurrentThread.Priority };
            threads[n].Start();
        }
        // A thread allocates while it starts: wait for every worker so that none starts late, inside a batch (0 byte per step holds from here on).
        SpinWait spin = default;
        while (Volatile.Read(ref _workersStarted) < count) spin.SpinOnce(sleep1Threshold: -1);
        _workerThreads = threads;
        _workerPrioritySynced = false;
    }

    /// <summary>Arms the workers for the batch: they spin between its sub-steps. A priority raised after the first Reset is copied once.</summary>
    private void BeginBatch()
    {
        if (_workerThreads.Length == 0) return;
        if (!_workerPrioritySynced)
        {
            ThreadPriority priority = Thread.CurrentThread.Priority;
            for (int n = 0; n < _workerThreads.Length; n++) _workerThreads[n].Priority = priority;
            _workerPrioritySynced = true;
        }
        _batchActive = true;
        _wake!.Set();
    }

    /// <summary>Lets the workers fall asleep after 50 µs without work.</summary>
    private void EndBatch()
    {
        if (_workerThreads.Length == 0) return;
        _batchActive = false;
        _wake!.Reset();
    }

    private void WorkerLoop()
    {
        ManualResetEventSlim wake = _wake!;
        Interlocked.Increment(ref _workersStarted);
        long idleSince = Stopwatch.GetTimestamp();
        while (!_stopWorkers)
        {
            if (TryRunCluster()) { idleSince = Stopwatch.GetTimestamp(); continue; }
            if (_batchActive || Stopwatch.GetTimestamp() - idleSince < WorkerIdleSpinTicks) { Thread.SpinWait(8); continue; }
            wake.Wait();
            idleSince = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Takes the next cluster of the current phase and runs it. False when none is left; true also after a lost compare-exchange.</summary>
    private bool TryRunCluster()
    {
        long claim = Volatile.Read(ref _claim);
        int index = (int)(claim & 0xFF);
        if (index >= (int)((claim >> 8) & 0xFF)) return false;
        if (Interlocked.CompareExchange(ref _claim, claim + 1, claim) != claim) return true;
        RunCluster(index);
        Interlocked.Increment(ref _clustersDone);
        return true;
    }

    /// <summary>One cluster, by increasing index; a failure goes to the slot of its opponent and ends the cluster.</summary>
    private void RunCluster(int cluster)
    {
        int begin = cluster == 0 ? 0 : _clusterEnd[cluster - 1], end = _clusterEnd[cluster];
        for (int k = begin; k < end; k++)
        {
            int i = _opponentOrder[k];
            try
            {
                if (_phaseJournaled) TrackWaterState.JournalOnThisThread = _opponentJournals[i];
                if (StepOpponent(i, in _phaseStep) is { } nonFinite) { _faultFields[i] = nonFinite; break; }
            }
            catch (Exception exception) { _faultExceptions[i] = exception; break; }
        }
        if (_phaseJournaled) TrackWaterState.JournalOnThisThread = null;
    }

    private void AdvanceOpponentsParallel(long tick, in DriverStep step, bool journaled)
    {
        int clusters = _clusterCount;
        _phaseStep = step;
        _phaseJournaled = journaled;
        Volatile.Write(ref _clustersDone, 0);
        Volatile.Write(ref _claim, (++_generation << 16) | ((long)clusters << 8));
        // The simulation thread takes clusters like a worker: a late wake-up costs parallelism, never a wait.
        while (TryRunCluster()) { }
        while (Volatile.Read(ref _clustersDone) < clusters) Thread.SpinWait(4);

        int faulted = -1;
        for (int i = 0; i < _opponentCount && faulted < 0; i++)
            if (_faultFields[i] is not null || _faultExceptions[i] is not null) faulted = i;
        FinishJournals(journaled, completed: faulted < 0);
        if (faulted >= 0)
        {
            string? field = _faultFields[faulted];
            Exception? exception = _faultExceptions[faulted];
            Array.Clear(_faultFields);
            Array.Clear(_faultExceptions);
            if (exception is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
            throw new SimulationFaultException(tick, $"opponent {faulted} {field}");
        }
        _footprintsStale = false;
    }

    /// <summary>Stops and joins the workers; the session stays usable in series. Call once the simulation loop has stopped.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stopWorkers = true;
        _wake?.Set();
        foreach (Thread thread in _workerThreads) thread.Join(TimeSpan.FromSeconds(1));
        _workerThreads = [];
    }
}
