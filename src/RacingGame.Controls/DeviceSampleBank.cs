namespace RacingGame.Controls;

/// <summary>
/// Three preallocated sets of <see cref="DeviceSample"/> exchanged between one writer (the input worker) and one reader
/// (the main thread), without lock or allocation while the device list stays the same. The writer never rewrites the latest
/// published set nor the set the reader holds; the reader holds the set it last read until its next read.
/// </summary>
public sealed class DeviceSampleBank
{
    private sealed class Slot
    {
        public DeviceSample[] Samples = [];
        public ControlDevice?[] Sources = [];
        public Dictionary<InputElementId, float>[] Values = [];
        public long Timestamp;
    }

    private readonly Slot[] _slots = [new(), new(), new()];
    private int _latest = -1;
    private int _held = -1;

    /// <summary>Reader side: the latest published set (empty before the first publication).</summary>
    public IReadOnlyList<DeviceSample> Read(out long timestamp)
    {
        while (true)
        {
            int index = Volatile.Read(ref _latest);
            if (index < 0) { timestamp = 0; return []; }
            Volatile.Write(ref _held, index);
            Interlocked.MemoryBarrier();
            if (Volatile.Read(ref _latest) != index) continue;
            Slot slot = _slots[index];
            timestamp = slot.Timestamp;
            return slot.Samples;
        }
    }

    /// <summary>Writer side: picks a free set sized for <paramref name="count"/> devices (arrays rebuilt only when the count changes).</summary>
    public int BeginWrite(int count)
    {
        int latest = Volatile.Read(ref _latest), held = Volatile.Read(ref _held);
        int index = 0;
        while (index == latest || index == held) index++;
        Slot slot = _slots[index];
        if (slot.Samples.Length != count)
        {
            slot.Samples = new DeviceSample[count];
            slot.Sources = new ControlDevice?[count];
            slot.Values = new Dictionary<InputElementId, float>[count];
            for (int i = 0; i < count; i++) slot.Values[i] = [];
        }
        return index;
    }

    /// <summary>
    /// Writer side: the values of device <paramref name="device"/> in the set, cleared when it is unreadable. The sample object
    /// is replaced only when the description or the availability changes.
    /// </summary>
    public Dictionary<InputElementId, float> Device(int set, int device, ControlDevice description, bool readable)
    {
        Slot slot = _slots[set];
        Dictionary<InputElementId, float> values = slot.Values[device];
        if (!readable) values.Clear();
        DeviceSample? current = slot.Samples[device];
        if (current is null || !ReferenceEquals(slot.Sources[device], description) || current.Device.IsAvailable != readable)
        {
            slot.Sources[device] = description;
            slot.Samples[device] = new DeviceSample(description with { IsAvailable = readable }, values);
        }
        return values;
    }

    public void Commit(int set, long timestamp)
    {
        _slots[set].Timestamp = timestamp;
        Volatile.Write(ref _latest, set);
    }

    /// <summary>Writer side: forgets the publication (readers see an empty list).</summary>
    public void Clear() => Volatile.Write(ref _latest, -1);
}
