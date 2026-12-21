namespace RacingGame.Physics.Track;

/// <summary>
/// Per-car journal of the writes a car makes into the rubber grid: wheel deposits, debris laid and debris thrown. Fixed capacity, no allocation
/// after construction; an entry beyond it is counted in <see cref="Overflow"/> and dropped. <see cref="TrackRubberState.ReplayJournal"/> plays
/// the entries back, in order, through the code of the direct writes.
/// </summary>
public sealed class RubberDepositJournal(int capacity)
{
    internal enum EntryKind : byte { Wheel, Debris, Throw }

    internal struct Entry
    {
        public EntryKind Kind;
        public bool Wet;
        public float Station, Offset, LateralSlipSign, SlidingPowerW, NormalLoadN, DistanceRolledM, Dt, ContactWidthMeters;
    }

    private readonly Entry[] _entries = new Entry[Math.Max(1, capacity)];

    public int Capacity => _entries.Length;
    public int Count { get; private set; }

    /// <summary>Entries that did not fit since construction.</summary>
    public long Overflow { get; private set; }

    internal ref readonly Entry this[int index] => ref _entries[index];

    public void AddWheel(float station, float offset, float lateralSlipSign, float slidingPowerW, float normalLoadN, float distanceRolledM,
        float dt, float contactWidthMeters, bool wet)
    {
        if (!Reserve()) return;
        _entries[Count++] = new Entry
        {
            Kind = EntryKind.Wheel, Wet = wet, Station = station, Offset = offset, LateralSlipSign = lateralSlipSign, SlidingPowerW = slidingPowerW,
            NormalLoadN = normalLoadN, DistanceRolledM = distanceRolledM, Dt = dt, ContactWidthMeters = contactWidthMeters,
        };
    }

    public void AddDebris(float station, float offset, float contamination)
    {
        if (!Reserve()) return;
        _entries[Count++] = new Entry { Kind = EntryKind.Debris, Station = station, Offset = offset, SlidingPowerW = contamination };
    }

    public void AddThrow(float station, float offset, float slidingEnergyJoules)
    {
        if (!Reserve()) return;
        _entries[Count++] = new Entry { Kind = EntryKind.Throw, Station = station, Offset = offset, SlidingPowerW = slidingEnergyJoules };
    }

    public void Clear() => Count = 0;

    private bool Reserve()
    {
        if (Count < _entries.Length) return true;
        Overflow++;
        return false;
    }
}
