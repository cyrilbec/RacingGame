using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>Sees the cells of the shared track that the effects of the other cars wrote when the session applied a batch.</summary>
public interface ITrackEffectsObserver
{
    /// <summary>Cells (station x lateral cells + lateral) written at <paramref name="step"/>, without duplicates, in the order of their first write. Valid during the call only.</summary>
    void OnApplied(long step, ReadOnlySpan<int> rubberCells, ReadOnlySpan<int> waterCells);
}

/// <summary>
/// Applies the track effects the server delivers: at the delivery step, replays the water journals then the rubber journals of the batch,
/// car 0 to 30, on the shared states, tells the observer which cells changed, and gives the slot back.
/// </summary>
public sealed class TrackEffectsApplier
{
    private const int TouchedCapacity = 1 << 20;
    private TrackWaterState? _water;
    private TrackRubberState? _rubber;
    private ITrackEffectsObserver? _observer;
    private TouchedCells? _rubberTouched, _waterTouched;

    internal ILocalCarServer? Server { get; set; }

    /// <summary>True while the messages in flight are stale (restart, restored snapshot): they are given back without being applied.</summary>
    internal bool Discard { get; set; }

    /// <summary>Batches applied since construction.</summary>
    public long Applied { get; private set; }

    /// <summary>Cells that did not fit in the observer's lists.</summary>
    public long TouchedOverflow => (_rubberTouched?.Overflow ?? 0) + (_waterTouched?.Overflow ?? 0);

    /// <summary>Effects the server lost for lack of room, and batches it dropped for lack of a free slot.</summary>
    public long ServerOverflow => Server?.TrackEffects?.Overflow ?? 0;

    public long ServerEmptyPool => Server?.TrackEffects?.EmptyCount ?? 0;

    public ITrackEffectsObserver? Observer
    {
        get => _observer;
        set { _observer = value; Prepare(); }
    }

    internal void Configure(TrackWaterState? water, TrackRubberState? rubber)
    {
        _water = water;
        _rubber = rubber;
        Prepare();
    }

    // The marks are allocated here, off the step.
    private void Prepare()
    {
        if (_observer is null) return;
        if (_rubber is { } rubber && (_rubberTouched is null || _rubberTouched.Capacity != Math.Min(TouchedCapacity, rubber.CellCount)))
            _rubberTouched = new TouchedCells(rubber.CellCount, TouchedCapacity);
        if (_water is { } water && (_waterTouched is null || _waterTouched.Capacity != Math.Min(TouchedCapacity, water.CellCount)))
            _waterTouched = new TouchedCells(water.CellCount, TouchedCapacity);
    }

    internal void Apply(in TrackEffectsMessage message)
    {
        if (Server?.TrackEffects is not { } pool || (uint)message.Slot >= (uint)pool.Count) return;
        if (!Discard)
        {
            TrackEffectsBatch batch = pool[message.Slot];
            _rubberTouched?.Clear();
            _waterTouched?.Clear();
            if (_water is { } water)
                for (int car = 0; car < batch.Water.Length; car++) water.ReplayJournal(batch.Water[car], _observer is null ? null : _waterTouched);
            if (_rubber is { } rubber)
                for (int car = 0; car < batch.Rubber.Length; car++) rubber.ReplayJournal(batch.Rubber[car], _observer is null ? null : _rubberTouched);
            Applied++;
            _observer?.OnApplied(message.Header.DeliverAtStep, _rubberTouched is null ? default : _rubberTouched.Cells,
                _waterTouched is null ? default : _waterTouched.Cells);
        }
        pool.Return(message.Slot);
    }
}
