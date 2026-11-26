using System.Diagnostics;

namespace RacingGame.Session;

/// <param name="RequestedHz">Solver rate requested for the session.</param>
/// <param name="AchievedHz">Solver steps executed per second over the last window.</param>
/// <param name="AverageCalculationMs">Mean compute time of one batch (one step up to 1 000 Hz, four at 4 000 Hz).</param>
/// <param name="AverageLatenessMs">Mean wake-up lateness after the deadline, in milliseconds.</param>
/// <param name="LateDeadlines">Wake-ups later than 0.1 ms.</param>
/// <param name="Samples">Solver steps in the window.</param>
/// <param name="AchievedBatchHz">Deadlines served per second (the publication and force feedback rate).</param>
/// <param name="CatchUpBatches">Batches run back to back to absorb a missed deadline (bounded policy).</param>
/// <param name="DroppedBatches">Batches given up because the loop was further behind than the catch-up bound.</param>
/// <param name="OverBudgetBatches">Batches whose compute time exceeded the batch period (1 ms at 1 000 and 4 000 Hz).</param>
/// <param name="PublishToSendAverageMs">Mean delay from publication to the force feedback send, when reported.</param>
public readonly record struct RealtimeLoopMetrics(int RequestedHz, double AchievedHz,
    double AverageCalculationMs, double MaxCalculationMs, double AverageLatenessMs,
    double MaxLatenessMs, long LateDeadlines, long Samples,
    double AchievedBatchHz = 0, long CatchUpBatches = 0, long DroppedBatches = 0, long OverBudgetBatches = 0,
    double PublishToSendAverageMs = 0, double PublishToSendMaxMs = 0, long SendSamples = 0);

internal sealed class RealtimeLoopMetricAccumulator
{
    private readonly object _gate = new();
    private long _batches, _steps, _calculation, _maxCalculation, _lateness, _maxLateness, _late;
    private long _catchUp, _dropped, _overBudget, _send, _maxSend, _sendCount;
    private long _windowStart = Stopwatch.GetTimestamp();
    private RealtimeLoopMetrics _lastWindow;

    public void Record(long calculationTicks, long latenessTicks, int steps, long budgetTicks, bool catchUp, long dropped)
    {
        lock (_gate)
        {
            _batches++;
            _steps += steps;
            _calculation += calculationTicks;
            _lateness += latenessTicks;
            _maxCalculation = Math.Max(_maxCalculation, calculationTicks);
            _maxLateness = Math.Max(_maxLateness, latenessTicks);
            if (latenessTicks > Stopwatch.Frequency / 10000) _late++;
            if (calculationTicks > budgetTicks) _overBudget++;
            if (catchUp) _catchUp++;
            _dropped += dropped;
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

    public RealtimeLoopMetrics Snapshot(int requestedHz)
    {
        lock (_gate)
        {
            long now = Stopwatch.GetTimestamp(), elapsed = Math.Max(1, now - _windowStart);
            RealtimeLoopMetrics current = new(requestedHz, _steps * (double)Stopwatch.Frequency / elapsed,
                Ms(_calculation, _batches), Ms(_maxCalculation, 1), Ms(_lateness, _batches), Ms(_maxLateness, 1),
                _late, _steps, _batches * (double)Stopwatch.Frequency / elapsed, _catchUp, _dropped, _overBudget,
                Ms(_send, _sendCount), Ms(_maxSend, 1), _sendCount);
            if (elapsed < Stopwatch.Frequency) return current;
            _windowStart = now;
            _batches = _steps = _calculation = _maxCalculation = _lateness = _maxLateness = _late = 0;
            _catchUp = _dropped = _overBudget = _send = _maxSend = _sendCount = 0;
            _lastWindow = current;
            return current;
        }
    }

    private static double Ms(long ticks, long count) => count == 0 ? 0 : ticks * 1000d / Stopwatch.Frequency / count;
}
