namespace RacingGame.Session;

// Chemin sans thread (rejeu hors ligne) : le propriétaire avance la simulation d'une durée simulée donnée ; l'horloge n'intervient pas.
public sealed partial class RealtimePhysicsLoop
{
    private bool _offline;
    private double _offlineCarry; // fraction de lot reportée à l'avance suivante

    /// <summary>
    /// Starts the loop without a thread, instead of <see cref="Start"/>: only <see cref="AdvanceOffline"/> moves the simulation.
    /// </summary>
    public void StartOffline()
    {
        if (_started)
            throw new InvalidOperationException("The physics loop can only be started once.");
        _offline = true;
        _started = true;
        _running = true;
    }

    /// <summary>
    /// Runs on the calling thread the batches covering <paramref name="seconds"/> of simulated time and publishes the last one
    /// (1/60 s at 1 000 Hz: 16 or 17 steps, the fraction of a batch is carried over). Same order as the loop thread: a queued
    /// reset comes first, nothing happens while paused, and a failure stops the loop (<see cref="TakeFailure"/>).
    /// <see cref="TimeScale"/> is not applied here.
    /// </summary>
    public void AdvanceOffline(double seconds)
    {
        if (!_offline)
            throw new InvalidOperationException("Start the loop with StartOffline first.");
        if (!double.IsFinite(seconds) || seconds < 0)
            throw new ArgumentOutOfRangeException(nameof(seconds), "The duration must be finite and positive or zero.");
        if (!_running) return;
        try
        {
            long attempt;
            long revision;
            lock (_resetGate)
            {
                if (_pauseRequested) return;
                attempt = _queuedAttempt;
                _queuedAttempt = 0;
                revision = _pauseRevision;
            }
            if (attempt != 0)
            {
                _offlineCarry = 0;
                PublishedStep initial = _session.Reset(in _spawn, attempt);
                _snapshots.TryPublish(in initial);
            }

            double due = _offlineCarry + seconds / (_session.Rate.StepSeconds * _session.Rate.SubStepsPerBatch);
            // La marge absorbe l'arrondi d'une somme de fractions qui vaut un entier.
            long batches = (long)(due + 1e-9);
            _offlineCarry = Math.Max(0, due - batches);
            if (batches == 0) return;

            PublishedStep last = default;
            for (long i = 0; i < batches; i++)
            {
                last = _session.AdvanceBatch(out bool steeringPublished);
                if (steeringPublished) Volatile.Write(ref _torqueRevision, revision);
            }
            _snapshots.TryPublish(in last);
            Volatile.Write(ref _publishedBatches, _publishedBatches + batches);
            _publication.Set();
        }
        catch (Exception exception)
        {
            Interlocked.Exchange(ref _failure, exception);
            Volatile.Write(ref _hasFailed, true);
            _running = false;
        }
    }
}
