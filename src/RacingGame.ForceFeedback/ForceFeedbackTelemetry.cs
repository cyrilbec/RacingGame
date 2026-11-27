namespace RacingGame.ForceFeedback;

public readonly record struct ForceFeedbackTelemetry(
    long Timestamp, long Attempt, long Tick, float? RawTorqueNm, float? FilteredTorqueNm,
    float? BeforeLimitNm, float? ProcessedTorqueNm, float? SentNormalized, bool Saturated,
    float GlobalGain, ForceFeedbackStatus Status, long MissedSamples, float? SampleAgeMs, float? MeasuredTorqueNm = null)
{
    /// <summary>Low band after its gains and optional cutoff, physical N·m before the steering weight.</summary>
    public float? LowBandNm { get; init; }
    /// <summary>High band (road, slip vibration) after its gains, before the steering weight.</summary>
    public float? HighBandNm { get; init; }
    /// <summary>Simulated damping, inertia and friction, in N·m.</summary>
    public float? EffectsNm { get; init; }
    /// <summary>Steering mechanics of the vehicle (inertia, friction, damping), physical N·m at the wheel before the sign and the global force.</summary>
    public float? SteeringSystemNm { get; init; }
    /// <summary>Filtered steering wheel speed, in rad/s, positive to the left.</summary>
    public float? WheelSpeedRadPerSecond { get; init; }
}

/// <summary>Bounded worker-to-UI history. Taking a snapshot never touches the physics channel.</summary>
public sealed class ForceFeedbackHistory(int capacity = 1200)
{
    private readonly object _gate = new();
    private readonly ForceFeedbackTelemetry[] _history = new ForceFeedbackTelemetry[Math.Max(1, capacity)];
    private int _head;
    private int _count;

    public void Publish(in ForceFeedbackTelemetry point)
    {
        lock (_gate)
        {
            _history[_head] = point;
            _head = (_head + 1) % _history.Length;
            _count = Math.Min(_count + 1, _history.Length);
        }
    }

    /// <returns>The number of values copied, in time order, from the newest end of the history.</returns>
    public int CopyLatest(Span<ForceFeedbackTelemetry> buffer)
    {
        lock (_gate)
        {
            int count = Math.Min(buffer.Length, _count);
            int start = (_head - count + _history.Length) % _history.Length;
            int first = Math.Min(count, _history.Length - start);
            _history.AsSpan(start, first).CopyTo(buffer);
            _history.AsSpan(0, count - first).CopyTo(buffer[first..]);
            return count;
        }
    }
}
