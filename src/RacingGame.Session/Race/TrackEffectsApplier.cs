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

    /// <summary>Network mode: the player's own recent writes, which a late cell of the server must not erase.</summary>
    internal SessionTrackSync? Sync { get; set; }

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

    // Network mode: the effects of the other cars and the cells that count come as payloads (contrat-piste.md, sections 4 and 5).
    private TrackJournalReader? _journalReader;
    private int[]? _cellIndices;
    private RubberCell[]? _rubberCells;
    private WaterCell[]? _waterCells;
    private int _ownCar = -1;

    /// <summary>Journals and cells payloads applied since construction.</summary>
    public long PayloadsApplied { get; private set; }

    /// <summary>Cells of the server not written because the player's own wheels had just written them.</summary>
    public long CellsKept { get; private set; }

    /// <summary>Of those, the cells payloads (the others are journals).</summary>
    public long CellPayloads { get; private set; }

    /// <summary>Payloads that were malformed or out of the grid and so ignored.</summary>
    public long PayloadsRejected { get; private set; }

    /// <summary>Takes the payloads of the server into account; the journals of the car <paramref name="ownCar"/> (the session's own) are ignored. Allocates the work buffers.</summary>
    internal void EnableNetwork(ParticipantId ownCar)
    {
        _ownCar = ownCar.Value;
        _journalReader ??= new TrackJournalReader();
        _cellIndices ??= new int[TrackPayloads.MaxCellsPerMessage];
        _rubberCells ??= new RubberCell[TrackPayloads.MaxCellsPerMessage];
        _waterCells ??= new WaterCell[TrackPayloads.MaxCellsPerMessage];
    }

    internal void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        if (_journalReader is null || Discard) return;
        if (message.Kind == PayloadKind.TrackJournals) ApplyJournals(in message, payload);
        else if (message.Kind == PayloadKind.TrackCells)
        {
            ApplyCells(in message, payload);
            // The last chunk of the snapshot of the track has a negative step (the one in the bytes: the header step is shifted by the clock).
            if (payload.Length >= 8 && System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(payload) < 0) { SnapshotComplete = true; SnapshotChunks++; }
            else if (!SnapshotComplete) SnapshotChunks++;
        }
    }

    /// <summary>Vrai quand le dernier morceau de l'instantané de la piste a été appliqué (arrivée en cours de course).</summary>
    public bool SnapshotComplete { get; internal set; }

    /// <summary>Morceaux de cellules reçus jusqu'au dernier morceau de l'instantané compris.</summary>
    public long SnapshotChunks { get; private set; }

    internal void ResetSnapshot()
    {
        SnapshotComplete = false;
        SnapshotChunks = 0;
    }

    private void ApplyJournals(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        _rubberTouched?.Clear();
        _waterTouched?.Clear();
        if (!_journalReader!.Apply(payload, _ownCar, _water, _rubber, out _, _observer is null ? null : _waterTouched, _observer is null ? null : _rubberTouched))
            PayloadsRejected++;
        PayloadsApplied++;
        _observer?.OnApplied(message.Header.DeliverAtStep, _rubberTouched is null ? default : _rubberTouched.Cells,
            _waterTouched is null ? default : _waterTouched.Cells);
    }

    private void ApplyCells(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        int count = TrackCellsReader.Read(payload, out _, out byte layers, _cellIndices, _rubberCells, _waterCells);
        int cells = layers == TrackPayloads.LayerRubber ? _rubber?.CellCount ?? 0 : _water?.CellCount ?? 0;
        if (count < 0 || cells == 0) { if (count < 0) PayloadsRejected++; return; }
        for (int i = 0; i < count; i++)
            if ((uint)_cellIndices![i] >= (uint)cells) { PayloadsRejected++; return; }
        // The cells the player's own wheels just wrote keep the value of the session: the one of the server predates that write.
        if (Sync is { } sync)
        {
            long step = message.Header.DeliverAtStep;
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                if (sync.WroteRecently(layers, _cellIndices![i], step)) { CellsKept++; continue; }
                _cellIndices[kept] = _cellIndices[i];
                if (layers == TrackPayloads.LayerRubber) _rubberCells![kept] = _rubberCells[i]; else _waterCells![kept] = _waterCells[i];
                kept++;
            }
            count = kept;
        }
        ReadOnlySpan<int> indices = _cellIndices.AsSpan(0, count);
        if (layers == TrackPayloads.LayerRubber) _rubber!.WriteCells(indices, _rubberCells.AsSpan(0, count));
        else _water!.WriteCells(indices, _waterCells.AsSpan(0, count));
        PayloadsApplied++;
        CellPayloads++;
        _observer?.OnApplied(message.Header.DeliverAtStep, layers == TrackPayloads.LayerRubber ? indices : default,
            layers == TrackPayloads.LayerWater ? indices : default);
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
