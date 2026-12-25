using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>
/// Lock-free, allocation-free single-producer (physics thread) / single-consumer (audio render thread) ring of
/// <see cref="DrivelineSample"/>, one per physics step. When full, the newest sample is dropped and counted.
/// </summary>
public sealed class DrivelineQueue
{
    private readonly DrivelineSample[] _items;
    private long _write, _read, _dropped;

    /// <summary>About one second of steps.</summary>
    public DrivelineQueue(int rateHz)
    {
        if (rateHz <= 0) throw new ArgumentOutOfRangeException(nameof(rateHz));
        _items = new DrivelineSample[rateHz];
        RateHz = rateHz;
    }

    /// <summary>Rate at which the producer writes one sample per physics step, in hertz.</summary>
    public int RateHz { get; }
    public long DroppedCount => Interlocked.Read(ref _dropped);
    /// <summary>Samples waiting to be read (exact on the consumer thread, a lower bound elsewhere).</summary>
    public int Count => (int)(Volatile.Read(ref _write) - Volatile.Read(ref _read));

    public bool TryWrite(in DrivelineSample value)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = value;
        Volatile.Write(ref _write, write + 1);
        return true;
    }

    public bool TryRead(out DrivelineSample value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }

    /// <summary>Consumer side only: drops the oldest samples to keep the <paramref name="kept"/> newest ones.</summary>
    public void Trim(int kept)
    {
        long oldest = Volatile.Read(ref _write) - Math.Max(0, kept);
        if (oldest > _read) Volatile.Write(ref _read, oldest);
    }
}
