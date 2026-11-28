namespace RacingGame.Session;

/// <summary>
/// Lock-free, allocation-free single-producer (physics thread) / single-consumer (FFB worker) ring of the steering samples of
/// each batch. When full, the producer overwrites the oldest sample; the consumer sees the loss as a gap in the ticks.
/// </summary>
public sealed class SteeringBatchQueue
{
    public const int DefaultCapacity = 64;
    private readonly SteeringTorqueSample[] _items, _scratch;
    private readonly int _capacity;
    private long _write, _read, _overwritten;

    public SteeringBatchQueue(int capacity = DefaultCapacity)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
        _items = new SteeringTorqueSample[capacity + 1]; // one spare slot: the producer may be writing it while the consumer copies
        _scratch = new SteeringTorqueSample[capacity];
    }

    public int Capacity => _capacity;
    /// <summary>Samples lost to an overflow, counted by the consumer when it reads.</summary>
    public long OverwrittenCount => Interlocked.Read(ref _overwritten);

    public void Write(in SteeringTorqueSample value)
    {
        long write = _write;
        _items[(int)(write % _items.Length)] = value;
        Volatile.Write(ref _write, write + 1);
    }

    /// <summary>Consumer side: removes everything and drops it.</summary>
    public void Clear() => _read = Volatile.Read(ref _write);

    /// <summary>
    /// Consumer side: removes every waiting sample and averages those of <paramref name="attempt"/> into <paramref name="mean"/>
    /// (newest tick, timestamp and angle; <see cref="SteeringTorqueSample.Batches"/> counts them). False when none.
    /// </summary>
    public bool TryReadMean(long attempt, out SteeringTorqueSample mean)
    {
        long read = _read;
        long write = Volatile.Read(ref _write);
        int capacity = _capacity;
        if (write - read > capacity) { Interlocked.Add(ref _overwritten, write - read - capacity); read = write - capacity; }
        int count = (int)(write - read);
        for (int i = 0; i < count; i++) _scratch[i] = _items[(int)((read + i) % _items.Length)];
        // The producer may have been rewriting the oldest slots while they were copied: keep only those still safe.
        long after = Volatile.Read(ref _write);
        long first = Math.Max(read, after - capacity);
        _read = write;

        SteeringTorqueAccumulator sum = default;
        SteeringTorqueSample newest = default;
        for (long index = first; index < write; index++)
        {
            ref readonly SteeringTorqueSample sample = ref _scratch[(int)(index - read)];
            if (sample.Attempt != attempt) continue;
            sum.Add(in sample);
            newest = sample;
        }
        if (sum.Count == 0) { mean = default; return false; }
        mean = sum.Mean(in newest) with { Batches = sum.Count };
        return true;
    }
}
