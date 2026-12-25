using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Session;

/// <summary>Runs a session at its fixed rate on a dedicated thread. The owning thread controls
/// the lifecycle and reads publications. The loop can be started once.</summary>
public sealed partial class RealtimePhysicsLoop
{
    private readonly PhysicsSession _session;
    private readonly VehicleSpawn _spawn;
    private readonly object _resetGate = new();
    private readonly PublishedStepExchange _snapshots = new(default);
    private PublishedStepExchange? _tap;
    private Thread? _worker;
    private bool _started;
    private volatile bool _running;
    private Exception? _failure;
    private long _requestedAttempt;
    private long _queuedAttempt;
    private bool _pauseRequested;
    private long _pauseRevision;
    private long _torqueRevision;
    private readonly RealtimeLoopOptions _options;
    private readonly ManualResetEventSlim _publication = new(false, 2000);
    private long _publishedBatches;
    private double _timeScale = 1d;

    public RealtimePhysicsLoop(PhysicsSession session, VehicleSpawn spawn, RealtimeLoopOptions? options = null)
    {
        _options = options ?? new RealtimeLoopOptions();
        _session = session ?? throw new ArgumentNullException(nameof(session));
        // Une seule horloge pour les échéances, les métriques et l'horodatage des échantillons de couple.
        _clock = _options.Clock ?? session.Clock;
        session.Clock = _clock;
        _metrics = new(session.Rate.FrequencyHz, _clock);
        _spawn = spawn;
        _requestedAttempt = session.Attempt;
        QueueReset();
    }

    private readonly TimeProvider _clock;

    /// <summary>Horloge des échéances et des horodatages (Stopwatch en jeu) ; le retour de force lit le temps sur la même.</summary>
    public TimeProvider Clock => _clock;

    public long RequestedAttempt => Volatile.Read(ref _requestedAttempt);
    public bool IsRunning => _running;
    public bool IsPaused => Volatile.Read(ref _pauseRequested);
    /// <summary>Vrai quand le fil de simulation attend la reprise : plus aucun pas ni aucune publication avant <c>SetPaused(false)</c>.</summary>
    public bool IsParked => _parked;
    private volatile bool _parked;
    public int RequestedFrequencyHz => _session.Rate.FrequencyHz;
    public SimulationAudioEventQueue AudioEvents => _session.AudioEvents;
    public CabinVibrationQueue CabinVibration => _session.CabinVibration;
    /// <summary>Engine and driveline for the audio thread; null when the session was not asked for them (<see cref="PhysicsSession.ConfigureDriveline"/>).</summary>
    public DrivelineQueue? Driveline => _session.Driveline;
    /// <summary>Tyres and body contacts for the audio thread; null when the session was not asked for them (<see cref="PhysicsSession.ConfigureContactSamples"/>).</summary>
    public ContactQueue? ContactSamples => _session.ContactSamples;
    /// <summary>Filtered suspension forces for the haptic channel; null when the session was not asked for it (<see cref="PhysicsSession.ConfigureHapticVibration"/>).</summary>
    public CabinVibrationQueue? HapticVibration => _session.HapticVibration;
    /// <summary>Steering mechanics of the loaded vehicle, read once by the force feedback processor; null when none was configured.</summary>
    public SteeringSystemSpecs? SteeringSystem => _session.SteeringSystem;
    /// <summary>Wiper excitation for the audio thread; null when the vehicle has no wiper sound.</summary>
    public WiperAudioQueue? WiperAudio => _session.WiperAudio;
    public RealtimeLoopMetrics Metrics => _metrics.Snapshot();
    private readonly RealtimeLoopMetricAccumulator _metrics;

    /// <summary>Batches published so far (one per 1 ms deadline at 1 000 and 4 000 Hz).</summary>
    public long PublishedBatches => Volatile.Read(ref _publishedBatches);

    /// <summary>
    /// Blocks the force feedback worker until the loop publishes a batch newer than <paramref name="seen"/>,
    /// so the torque is processed and sent right after the physics, without an intermediate timer.
    /// </summary>
    public bool WaitForPublication(long seen, int timeoutMilliseconds)
    {
        if (PublishedBatches > seen) return true;
        _publication.Reset();
        if (PublishedBatches > seen) return true;
        return _publication.Wait(timeoutMilliseconds) && PublishedBatches > seen;
    }

    /// <summary>Reports the publication-to-send delay measured by the force feedback worker, in Stopwatch ticks.</summary>
    public void RecordSendDelay(long ticks) => _metrics.RecordSend(ticks);

    /// <summary>Latence logicielle du volant : volant → physique, → couple envoyé, → image construite (<see cref="InputLatencyTracker"/>).</summary>
    public InputLatencyTracker Latency => _session.Latency;

    public void Start()
    {
        if (_started)
            throw new InvalidOperationException("The physics loop can only be started once.");

        Thread worker = new(PhysicsLoop)
        {
            IsBackground = true,
            Name = $"Vehicle physics ({_session.Rate.FrequencyHz} Hz)"
        };
        _running = true;
        try
        {
            worker.Start();
            _worker = worker;
            _started = true;
        }
        catch
        {
            _running = false;
            throw;
        }
    }

    public bool Stop(TimeSpan timeout)
    {
        _running = false;
        lock (_resetGate) Monitor.PulseAll(_resetGate);
        _publication.Set();
        if (_worker is not null && !_worker.Join(timeout))
            return false;

        _worker = null;
        return true;
    }

    /// <summary>Smallest and largest <see cref="TimeScale"/>.</summary>
    public const double MinTimeScale = .05, MaxTimeScale = 8d;

    /// <summary>
    /// Speed of the simulation clock against the wall clock (1 = real time). Only the spacing of the loop deadlines changes:
    /// the solver keeps its fixed step and every step is still computed in order, so the result does not depend on it. A
    /// scale above what the machine can compute is absorbed like any late deadline (the loop drops the lost time and runs
    /// slower than requested). Meant for replays: with a driver, force feedback and audio expect real time.
    /// </summary>
    public double TimeScale
    {
        get => Volatile.Read(ref _timeScale);
        set => Volatile.Write(ref _timeScale, double.IsFinite(value)
            ? Math.Clamp(value, MinTimeScale, MaxTimeScale)
            : throw new ArgumentOutOfRangeException(nameof(value), "The time scale must be finite."));
    }

    /// <summary>
    /// Requests a pause at the next step boundary without changing the current attempt or simulation clock.
    /// The request immediately invalidates steering torque until a new step completes after resuming.
    /// </summary>
    public void SetPaused(bool paused)
    {
        lock (_resetGate)
        {
            if (_pauseRequested == paused) return;
            Volatile.Write(ref _pauseRevision, _pauseRevision + 1);
            Volatile.Write(ref _pauseRequested, paused);
            if (!paused) Monitor.PulseAll(_resetGate);
        }
    }

    public void QueueReset()
    {
        lock (_resetGate)
        {
            _queuedAttempt = checked(_requestedAttempt + 1);
            Volatile.Write(ref _requestedAttempt, _queuedAttempt);
        }
    }

    public Exception? TakeFailure() => Interlocked.Exchange(ref _failure, null);

    /// <summary>Vrai dès que la boucle s'est arrêtée sur une exception ; <see cref="TakeFailure"/> ne le remet pas à faux.</summary>
    public bool HasFailed => Volatile.Read(ref _hasFailed);
    private bool _hasFailed;

    /// <summary>Independent of rendering. A queued reset immediately fences the old attempt.</summary>
    public bool TryReadSteeringTorque(out SteeringTorqueSample sample)
    {
        long revision = Volatile.Read(ref _pauseRevision);
        if (!IsPaused && Volatile.Read(ref _torqueRevision) == revision &&
            _session.TryReadSteeringTorque(out sample) && sample.Attempt == RequestedAttempt && IsRunning &&
            revision == Volatile.Read(ref _pauseRevision))
            return true;
        sample = default;
        return false;
    }

    /// <summary>
    /// Same conditions as <see cref="TryReadSteeringTorque"/>; returns the mean of the batches published since the previous read
    /// (<see cref="SteeringTorqueSample.Batches"/> of them). Batches waiting during a pause or a rejected read are discarded.
    /// </summary>
    public bool TryReadSteeringTorqueMean(out SteeringTorqueSample mean)
    {
        long revision = Volatile.Read(ref _pauseRevision);
        if (!IsPaused && Volatile.Read(ref _torqueRevision) == revision &&
            _session.TryReadSteeringTorqueMean(RequestedAttempt, out mean) && IsRunning &&
            revision == Volatile.Read(ref _pauseRevision))
            return true;
        _session.SteeringBatches.Clear();
        mean = default;
        return false;
    }

    /// <summary>
    /// Opens a second, independent reader of the publications for the outgoing telemetry thread (<see cref="TryReadTap"/>). The tap copies each
    /// published step into a preallocated slot of its own, without the trackside poses: no allocation and no wait on the physics thread. Call
    /// once before <see cref="Start"/>; without it the loop publishes to its single reader only.
    /// </summary>
    public void EnableTelemetryTap()
    {
        if (_started) throw new InvalidOperationException("The telemetry tap must be enabled before the loop starts.");
        _tap ??= new PublishedStepExchange(default);
    }

    /// <summary>Newest published step of the current attempt for the single telemetry thread; false before the first publication or without a tap.</summary>
    public bool TryReadTap(out PublishedStep snapshot)
    {
        if (_tap is { } tap && tap.TryRead(out snapshot) && snapshot.Attempt == RequestedAttempt) return true;
        snapshot = default;
        return false;
    }

    private void PublishStep(in PublishedStep step)
    {
        _snapshots.TryPublish(in step);
        _tap?.TryPublish(step with { TracksideBuffer = null, TracksideObjectCount = 0 });
    }

    public bool TryReadLatest(out PublishedStep snapshot)
    {
        if (_snapshots.TryRead(out snapshot) && snapshot.Attempt == RequestedAttempt)
            return true;

        snapshot = default;
        return false;
    }

    private void PhysicsLoop()
    {
        try
        {
            ConfigureThread();
            TimeProvider clock = _clock;
            // Horloge injectée qui sert elle-même ses échéances (contrôles) ; sinon minuterie haute résolution sur Stopwatch.
            IDeadlineWaiter? injected = clock as IDeadlineWaiter;
            using MonotonicDeadlineWaiter? waiter = injected is null ? new() : null;
            int subSteps = _session.Rate.SubStepsPerBatch;
            long frequency = clock.TimestampFrequency;
            // One deadline per batch: 1 ms at 1 000 and 2 000 Hz, one step below.
            long realTimeBatchTicks = (long)Math.Round(frequency * _session.Rate.StepSeconds * subSteps);
            int catchUpLimit = Math.Max(0, _options.MaxCatchUpBatches);
            long deadline = clock.GetTimestamp();
            _metrics.Restart(deadline);
            long previousRevision = 0;
            long carriedAllocation = 0;
            while (_running)
            {
                long attempt;
                long revision;
                long batchTicks = Math.Max(1, (long)Math.Round(realTimeBatchTicks / TimeScale));
                lock (_resetGate)
                {
                    while (_running && _pauseRequested)
                    {
                        _parked = true;
                        Monitor.Wait(_resetGate);
                    }
                    _parked = false;
                    if (!_running) break;
                    attempt = _queuedAttempt;
                    _queuedAttempt = 0;
                    revision = _pauseRevision;
                }

                if (revision != previousRevision)
                {
                    deadline = clock.GetTimestamp();
                    _metrics.Restart(deadline);
                    previousRevision = revision;
                }
                if (attempt != 0)
                {
                    PublishedStep initial = _session.Reset(in _spawn, attempt);
                    PublishStep(in initial);
                    if (IsPaused) continue;
                }

                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                long calculationStart = clock.GetTimestamp();
                PublishedStep snapshot = _session.AdvanceBatch(out bool steeringPublished);
                long completed = clock.GetTimestamp();
                if (steeringPublished) Volatile.Write(ref _torqueRevision, revision);
                PublishStep(in snapshot);
                // The force feedback worker wakes here, right after the batch and its publication.
                Volatile.Write(ref _publishedBatches, _publishedBatches + 1);
                _publication.Set();
                deadline += batchTicks;

                if (_running)
                {
                    if (injected is not null) injected.WaitUntil(deadline);
                    else waiter!.WaitUntil(deadline);
                }

                // Discard only the whole periods beyond the catch-up limit. Keeping the rest of the delay
                // allows the next batches to run back to back and preserves the phase of the deadlines.
                long wake = clock.GetTimestamp();
                long late = Math.Max(0, wake - deadline);
                long behind = late / batchTicks;
                long dropped = Math.Max(0, behind - catchUpLimit);
                deadline += dropped * batchTicks;
                bool catchUp = behind > dropped;
                long allocatedBeforeRecord = GC.GetAllocatedBytesForCurrentThread();
                _metrics.Record(wake, completed - calculationStart, late, subSteps, batchTicks, catchUp, dropped,
                    allocatedBeforeRecord - allocatedBefore + carriedAllocation);
                // What Record itself allocates is charged to the next batch.
                carriedAllocation = GC.GetAllocatedBytesForCurrentThread() - allocatedBeforeRecord;
            }
        }
        catch (Exception exception)
        {
            Interlocked.Exchange(ref _failure, exception);
            Volatile.Write(ref _hasFailed, true);
            _running = false;
        }
    }

    private void ConfigureThread()
    {
        if (_options.HighPriority) Thread.CurrentThread.Priority = ThreadPriority.Highest;
        if (_options.AffinityCore is { } core && OperatingSystem.IsWindows() && core is >= 0 and < 63)
            SetThreadAffinityMask(GetCurrentThread(), (nuint)(1UL << core));
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint GetCurrentThread();

    [System.Runtime.InteropServices.DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nuint SetThreadAffinityMask(nint thread, nuint mask);
}

/// <param name="HighPriority">Raises the physics thread to the highest managed priority.</param>
/// <param name="AffinityCore">Optional logical core to pin the physics thread to, or null to let Windows schedule it.</param>
/// <param name="MaxCatchUpBatches">
/// Deadlines that may be missed and recovered by running batches back to back. Only the excess is dropped and counted.
/// </param>
/// <param name="Clock">Horloge des échéances ; null = celle de la session (<see cref="TimeProvider.System"/> en jeu).</param>
public sealed record RealtimeLoopOptions(bool HighPriority = true, int? AffinityCore = null, int MaxCatchUpBatches = 4,
    TimeProvider? Clock = null);
