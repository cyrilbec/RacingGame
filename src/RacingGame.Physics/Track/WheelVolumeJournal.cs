namespace RacingGame.Physics.Track;

/// <summary>
/// Per-car journal of the water a car's wheels throw. Fixed capacity, no allocation after construction. Two uses:
/// the volumes thrown (the wheel passes themselves are direct; <see cref="Add"/> throws when full), or, with a pass capacity, the wheel passes
/// themselves (<see cref="AddPass"/>, an entry beyond the capacity is counted in <see cref="Overflow"/> and dropped).
/// </summary>
public sealed class WheelVolumeJournal
{
    public const int Capacity = 64;
    public struct Pass { public float Station, Offset, WidthMeters, SpeedMps, Dt; }
    private readonly double[] _values = new double[Capacity];
    private readonly Pass[]? _passes;

    public WheelVolumeJournal() { }

    /// <summary>A journal that defers the wheel passes: <paramref name="passCapacity"/> entries.</summary>
    public WheelVolumeJournal(int passCapacity) => _passes = passCapacity > 0 ? new Pass[passCapacity] : null;

    public int Count { get; private set; }
    public int PassCount { get; private set; }
    public int PassCapacity => _passes?.Length ?? 0;

    /// <summary>True when the wheel passes go to the journal instead of the water.</summary>
    public bool DefersPasses => _passes is not null;

    /// <summary>Passes that did not fit since construction.</summary>
    public long Overflow { get; private set; }

    public void Add(double v)
    {
        if (Count >= Capacity) throw new InvalidOperationException($"Wheel volume journal full ({Capacity} entries).");
        _values[Count++] = v;
    }

    public void AddPass(float station, float offset, float widthMeters, float speedMps, float dt)
    {
        if (_passes is null || PassCount >= _passes.Length) { Overflow++; return; }
        _passes[PassCount++] = new Pass { Station = station, Offset = offset, WidthMeters = widthMeters, SpeedMps = speedMps, Dt = dt };
    }

    public void Clear() { Count = 0; PassCount = 0; }
    public double this[int index] => _values[index];
    public ref readonly Pass PassAt(int index) => ref _passes![index];

    /// <summary>Adds the volumes then the passes of this journal at the end of <paramref name="target"/> (an entry beyond its capacity is counted there), without emptying this one.</summary>
    public void AppendTo(WheelVolumeJournal target)
    {
        for (int i = 0; i < Count; i++) target.Add(_values[i]);
        for (int i = 0; i < PassCount; i++)
        {
            ref readonly Pass p = ref _passes![i];
            target.AddPass(p.Station, p.Offset, p.WidthMeters, p.SpeedMps, p.Dt);
        }
    }
}
