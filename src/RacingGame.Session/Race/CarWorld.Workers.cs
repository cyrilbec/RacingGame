using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Race;

public sealed partial class CarWorld
{
    /// <summary>Steps the opponents with the same observation as the player (same step, same assist track): by index, or by cluster on the workers.</summary>
    private void AdvanceOpponents(long tick)
    {
        DriverStep step = new(tick, rate.StepDeltaSeconds, _attempt);
        bool byIndex = BuildOpponentOrder(in step);
        // The water volumes thrown by the opponents go to one journal per car, replayed by index after them:
        // the order of the additions to the cumulated volume stays player, opponent 0, 1, ... whatever the execution order.
        // Deferred: the cars write their water passes and rubber deposits into the journals of the current batch, which the session replays when it receives it.
        bool deferred = DeferTrackEffects && (_trackWater is not null || _trackRubber is not null);
        if (deferred && _effects is null) throw new InvalidOperationException("Deferred track effects without a batch.");
        bool journaled = _trackWater is not null || deferred;
        if (!byIndex && _opponentWorkers > 0 && _workerThreads.Length > 0)
        {
            _parallelOpponentSteps++;
            AdvanceOpponentsParallel(tick, in step, journaled, deferred);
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
                if (journaled) BindJournals(i, deferred);
                if (StepOpponent(i, in step) is not { } nonFinite) continue;
                // Outside the index order the lowest failing index is reported, as the serial order would have.
                if (faulted < 0 || i < faulted) { faulted = i; faultField = nonFinite; }
                if (byIndex) break;
            }
            completed = faulted < 0;
        }
        finally { FinishJournals(journaled, deferred, completed); }
        if (faulted >= 0) throw new SimulationFaultException(tick, $"opponent {faulted} {faultField}");
        _footprintsStale = false;
    }

    /// <summary>Points the journals of this thread at the ones of car <paramref name="i"/>: the batch's when deferred, else its water volume journal.</summary>
    private void BindJournals(int i, bool deferred)
    {
        if (deferred)
        {
            TrackWaterState.JournalOnThisThread = _effects!.Water[i];
            TrackRubberState.JournalOnThisThread = _effects.Rubber[i];
        }
        else TrackWaterState.JournalOnThisThread = _opponentJournals[i];
    }

    /// <summary>Replays the opponents' water journals by index when the phase succeeded, else drops them. Deferred: the entries stay in the batch.</summary>
    private void FinishJournals(bool journaled, bool deferred, bool completed)
    {
        if (!journaled) return;
        TrackWaterState.JournalOnThisThread = null;
        if (deferred) { TrackRubberState.JournalOnThisThread = null; return; }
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
        float dt = rate.StepDeltaSeconds;
        DriverStep carStep = step;
        if (_scheduler is { } scheduler && scheduler.IsScheduled(i))
        {
            if (!scheduler.TryAdvance(i, out int ticks)) return null;
            dt = ticks * rate.StepDeltaSeconds;
            carStep = step with { DeltaSeconds = dt };
        }
        VehicleState state = _opponentResults[i].State;
        DriverObservation observation = DriverObservation.FromState(
            state.PositionMeters, state.Orientation, state.LinearVelocityMps, state.EngineRpm,
            source.UsesTarmacAssist ? assistTrack : null, _opponentResults[i].GearChange, state.AngularVelocityRadPerSec.Z, _opponentResults[i].WheelSpeedsRadPerSec);
        DriverInputs command = source.GetCommand(in carStep, in observation);
        _lastCommands[i] = command;
        if (_opponentStepSources[i] is { } lightSource)
            _opponentResults[i] = lightSource.Advance(dt, in command, in _wakes[i + 1]);
        else
        {
            VehicleFrame opponentFrame = _opponentSolvers[i].Step(dt, in command);
            _opponentResults[i] = VehicleStepResult.From(in opponentFrame);
        }
        _stepCounts[i]++;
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
    private bool _phaseJournaled, _phaseDeferred;
    private DriverStep _phaseStep;
    private string?[] _faultFields = [];
    private Exception?[] _faultExceptions = [];

    private static readonly long WorkerIdleSpinTicks = Stopwatch.Frequency * 50 / 1_000_000;

    // Read by the allocation checks: the cumulated managed bytes of each worker and the clusters it ran, written by the worker itself
    // after each cluster (before the phase is counted done, so the simulation thread sees them) and before it falls asleep.
    private long[] _workerAllocatedBytes = [], _workerClusters = [];

    /// <summary>Managed bytes allocated by the worker threads since their start, as of their last cluster or sleep.</summary>
    internal long WorkerAllocatedBytes => Sum(_workerAllocatedBytes);

    /// <summary>Clusters run by the worker threads (those of the simulation thread are not counted).</summary>
    internal long WorkerClusters => Sum(_workerClusters);

    private static long Sum(long[] values)
    {
        long total = 0;
        for (int n = 0; n < values.Length; n++) total += Volatile.Read(ref values[n]);
        return total;
    }

    /// <summary>Creates the worker threads once (first Reset, on the simulation thread whose priority they take).</summary>
    private void EnsureWorkerThreads()
    {
        if (_opponentWorkers <= 0 || _opponentCount < 2 || _workerThreads.Length > 0 || _disposed) return;
        int count = Math.Min(_opponentWorkers, MaxCars - 1);
        _wake = new ManualResetEventSlim(false);
        // The first blocking wait allocates the event's lock object: take it now, not at the first sleep of a worker (possibly mid-batch).
        _wake.Wait(1);
        Volatile.Write(ref _workersStarted, 0);
        _workerAllocatedBytes = new long[count];
        _workerClusters = new long[count];
        Thread[] threads = new Thread[count];
        for (int n = 0; n < count; n++)
        {
            threads[n] = new Thread(WorkerLoop) { IsBackground = true, Name = $"RacingGame.OpponentWorker.{n}", Priority = Thread.CurrentThread.Priority };
            threads[n].Start(n);
        }
        // A thread allocates while it starts: wait for every worker so that none starts late, inside a batch (0 byte per step holds from here on).
        SpinWait spin = default;
        while (Volatile.Read(ref _workersStarted) < count) spin.SpinOnce(sleep1Threshold: -1);
        _workerThreads = threads;
        _workerPrioritySynced = false;
    }

    /// <summary>Arms the workers for the batch: they spin between its sub-steps. A priority raised after the first Reset is copied once.</summary>
    public void BeginBatch()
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
    public void EndBatch()
    {
        if (_workerThreads.Length == 0) return;
        _batchActive = false;
        _wake!.Reset();
    }

    private void WorkerLoop(object? index)
    {
        int worker = (int)index!;
        ManualResetEventSlim wake = _wake!;
        // The thread-static storage of the journals is allocated at the first access: take it now, not at the first cluster of the thread (0 byte per step).
        TrackWaterState.JournalOnThisThread = null;
        TrackRubberState.JournalOnThisThread = null;
        PublishAllocatedBytes(worker);
        Interlocked.Increment(ref _workersStarted);
        long idleSince = Stopwatch.GetTimestamp();
        while (!_stopWorkers)
        {
            if (TryRunCluster(worker)) { idleSince = Stopwatch.GetTimestamp(); continue; }
            if (_batchActive || Stopwatch.GetTimestamp() - idleSince < WorkerIdleSpinTicks) { Thread.SpinWait(8); continue; }
            PublishAllocatedBytes(worker);
            wake.Wait();
            idleSince = Stopwatch.GetTimestamp();
        }
    }

    private void PublishAllocatedBytes(int worker) => Volatile.Write(ref _workerAllocatedBytes[worker], GC.GetAllocatedBytesForCurrentThread());

    /// <summary>Takes the next cluster of the current phase and runs it (<paramref name="worker"/>: -1 on the simulation thread). False when none is left; true also after a lost compare-exchange.</summary>
    private bool TryRunCluster(int worker)
    {
        long claim = Volatile.Read(ref _claim);
        int index = (int)(claim & 0xFF);
        if (index >= (int)((claim >> 8) & 0xFF)) return false;
        if (Interlocked.CompareExchange(ref _claim, claim + 1, claim) != claim) return true;
        RunCluster(index);
        if (worker >= 0)
        {
            PublishAllocatedBytes(worker);
            Volatile.Write(ref _workerClusters[worker], _workerClusters[worker] + 1);
        }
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
                if (_phaseJournaled) BindJournals(i, _phaseDeferred);
                if (StepOpponent(i, in _phaseStep) is { } nonFinite) { _faultFields[i] = nonFinite; break; }
            }
            catch (Exception exception) { _faultExceptions[i] = exception; break; }
        }
        if (_phaseJournaled) { TrackWaterState.JournalOnThisThread = null; if (_phaseDeferred) TrackRubberState.JournalOnThisThread = null; }
    }

    private void AdvanceOpponentsParallel(long tick, in DriverStep step, bool journaled, bool deferred)
    {
        int clusters = _clusterCount;
        _phaseStep = step;
        _phaseJournaled = journaled;
        _phaseDeferred = deferred;
        Volatile.Write(ref _clustersDone, 0);
        Volatile.Write(ref _claim, (++_generation << 16) | ((long)clusters << 8));
        // The simulation thread takes clusters like a worker: a late wake-up costs parallelism, never a wait.
        while (TryRunCluster(-1)) { }
        while (Volatile.Read(ref _clustersDone) < clusters) Thread.SpinWait(4);

        int faulted = -1;
        for (int i = 0; i < _opponentCount && faulted < 0; i++)
            if (_faultFields[i] is not null || _faultExceptions[i] is not null) faulted = i;
        FinishJournals(journaled, deferred, completed: faulted < 0);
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
