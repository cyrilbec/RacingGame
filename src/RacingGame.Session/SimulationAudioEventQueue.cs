namespace RacingGame.Session;

/// <summary>Single producer (physics thread), single consumer (render thread), bounded newest-drop event pipe.</summary>
public sealed class SimulationAudioEventQueue
{
    private readonly SimulationAudioEvent[] _items;
    private long _write, _read, _dropped;
    public SimulationAudioEventQueue(int capacity = 256)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        _items = new SimulationAudioEvent[capacity];
    }
    public long DroppedCount => Interlocked.Read(ref _dropped);
    public bool TryWrite(in SimulationAudioEvent value)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = value;
        Volatile.Write(ref _write, write + 1);
        return true;
    }
    public bool TryRead(out SimulationAudioEvent value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }
}
