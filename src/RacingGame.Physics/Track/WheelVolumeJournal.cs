namespace RacingGame.Physics.Track;

/// <summary>Per-car journal of the water volumes thrown by the wheels (plan 35). Fixed capacity, no allocation after construction.</summary>
public sealed class WheelVolumeJournal
{
    public const int Capacity = 64;
    private readonly double[] _values = new double[Capacity];
    public int Count { get; private set; }
    public void Add(double v)
    {
        if (Count >= Capacity) throw new InvalidOperationException($"Wheel volume journal full ({Capacity} entries).");
        _values[Count++] = v;
    }
    public void Clear() => Count = 0;
    internal double this[int index] => _values[index];
}
