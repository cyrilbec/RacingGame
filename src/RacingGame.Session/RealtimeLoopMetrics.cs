namespace RacingGame.Session;

/// <param name="RequestedHz">Solver rate requested for the session.</param>
/// <param name="AchievedHz">Solver steps executed per second over the latest window.</param>
/// <param name="AverageCalculationMs">Mean compute time of one batch (one step up to 1 000 Hz, two at 2 000 Hz).</param>
/// <param name="AverageLatenessMs">Mean wake-up lateness after the deadline, in milliseconds.</param>
/// <param name="LateDeadlines">Wake-ups later than 0.1 ms.</param>
/// <param name="Samples">Solver steps in the window.</param>
/// <param name="WindowComplete">True when the window covers at least one second of active simulation.</param>
/// <param name="AchievedBatchHz">Deadlines served per second (the publication and force feedback rate).</param>
/// <param name="CatchUpBatches">Batches run back to back to absorb a missed deadline (bounded policy).</param>
/// <param name="DroppedBatches">Batches given up because the loop was further behind than the catch-up bound.</param>
/// <param name="OverBudgetBatches">Batches whose compute time exceeded the batch period (1 ms at 1 000 and 2 000 Hz).</param>
/// <param name="AllocatedBytes">Managed bytes allocated by the simulation thread over the window (0 expected).</param>
/// <param name="P99LatenessMs">99th percentile of the wake-up lateness over the window (0.1 ms classes, upper edge).</param>
/// <param name="PublishToSendAverageMs">Mean delay from publication to the force feedback send, when reported.</param>
public readonly record struct RealtimeLoopMetrics(int RequestedHz, double AchievedHz,
    double AverageCalculationMs, double MaxCalculationMs, double AverageLatenessMs,
    double MaxLatenessMs, long LateDeadlines, long Samples,
    double AchievedBatchHz = 0, long CatchUpBatches = 0, long DroppedBatches = 0, long OverBudgetBatches = 0,
    double PublishToSendAverageMs = 0, double PublishToSendMaxMs = 0, long SendSamples = 0, bool WindowComplete = false,
    long AllocatedBytes = 0, float P99LatenessMs = 0);

internal sealed class RealtimeLoopMetricAccumulator(int requestedHz, TimeProvider clock)
{
    private readonly object _gate = new();
    // Fréquence de l'horloge de la boucle (Stopwatch en jeu, virtuelle dans les contrôles).
    private readonly long _frequency = clock.TimestampFrequency;
    private long _batches, _steps, _calculation, _maxCalculation, _lateness, _maxLateness, _late;
    private long _catchUp, _dropped, _overBudget, _send, _maxSend, _sendCount;
    private long _windowStart, _allocated;
    private readonly long[] _latenessClasses = new long[ClassCount];
    private const int ClassCount = 101;
    private RealtimeLoopMetrics _lastWindow;

    public void Restart(long timestamp)
    {
        lock (_gate)
        {
            _lastWindow = default;
            ClearWindow(timestamp);
        }
    }

    public void Record(long timestamp, long calculationTicks, long latenessTicks, int steps, long budgetTicks, bool catchUp, long dropped, long allocatedBytes = 0)
    {
        lock (_gate)
        {
            _batches++;
            _steps += steps;
            _calculation += calculationTicks;
            _lateness += latenessTicks;
            _maxCalculation = Math.Max(_maxCalculation, calculationTicks);
            _maxLateness = Math.Max(_maxLateness, latenessTicks);
            if (latenessTicks > _frequency / 10000) _late++;
            if (calculationTicks > budgetTicks) _overBudget++;
            if (catchUp) _catchUp++;
            _dropped += dropped;
            _allocated += allocatedBytes;
            _latenessClasses[(int)Math.Min(ClassCount - 1, latenessTicks * 10000 / _frequency)]++;
            if (timestamp - _windowStart >= _frequency)
            {
                _lastWindow = ReadWindow(timestamp, complete: true);
                ClearWindow(timestamp);
            }
        }
    }

    public void RecordSend(long ticks)
    {
        lock (_gate)
        {
            _sendCount++;
            _send += ticks;
            _maxSend = Math.Max(_maxSend, ticks);
        }
    }

    public RealtimeLoopMetrics Snapshot()
    {
        lock (_gate)
            return _lastWindow.WindowComplete ? _lastWindow : ReadWindow(clock.GetTimestamp(), complete: false);
    }

    private RealtimeLoopMetrics ReadWindow(long timestamp, bool complete)
    {
        long elapsed = Math.Max(1, timestamp - _windowStart);
        return new(requestedHz, _steps * (double)_frequency / elapsed,
            Ms(_calculation, _batches), Ms(_maxCalculation, 1), Ms(_lateness, _batches), Ms(_maxLateness, 1),
            _late, _steps, _batches * (double)_frequency / elapsed, _catchUp, _dropped, _overBudget,
            Ms(_send, _sendCount), Ms(_maxSend, 1), _sendCount, complete, _allocated, P99());
    }

    private float P99()
    {
        long threshold = (_batches * 99 + 99) / 100;
        long cumulative = 0;
        for (int i = 0; i < ClassCount; i++)
        {
            cumulative += _latenessClasses[i];
            if (cumulative >= threshold && cumulative > 0) return (i + 1) / 10f;
        }
        return 0;
    }

    private void ClearWindow(long timestamp)
    {
        _windowStart = timestamp;
        _batches = _steps = _calculation = _maxCalculation = _lateness = _maxLateness = _late = 0;
        _catchUp = _dropped = _overBudget = _send = _maxSend = _sendCount = _allocated = 0;
        Array.Clear(_latenessClasses);
    }

    private double Ms(long ticks, long count) => count == 0 ? 0 : ticks * 1000d / _frequency / count;
}
