using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session.Hosting;

namespace RacingGame.Race.Server;

/// <summary>
/// Piste propre au serveur en mode réseau (contrat-piste.md, sections 3 et 5) : l'eau, que le serveur avance lui-même, et la gomme. Les effets des IA
/// et les journaux des clients s'y appliquent ; le balayage des cellules de gomme envoie aux clients celles qui ont changé de plus que <see cref="RubberEpsilon"/>
/// depuis leur dernier envoi. Tout est alloué à la construction.
/// </summary>
public sealed class ServerTrack
{
    /// <summary>Seuil d'envoi d'une cellule de gomme (sur <c>Rubber</c>, <c>Marbles</c> et <c>Debris</c>).</summary>
    public const float RubberEpsilon = 1e-4f;

    /// <summary>Messages de cellules au plus par pas du serveur.</summary>
    public const int MaxCellMessagesPerStep = 16;

    /// <summary>Durée pendant laquelle une cellule qui vient de recevoir un effet n'est pas envoyée.</summary>
    public const float QuietSeconds = .5f;

    private const int TouchedCapacity = 1 << 18;

    private readonly int _hz;
    private readonly RubberCell[]? _lastRubber;
    // Step of the last effect applied to each cell: a cell touched less than QuietSteps ago is not sent (the journals of the other cars may still be in
    // flight to the clients, and a client overwritten now would apply them a second time).
    private readonly int[]? _rubberTouchedAt;
    private readonly TouchedCells? _rubberTouched;
    private readonly int _quietSteps;
    private readonly TrackCellsBuilder _builder = new();
    private readonly TrackJournalReader _reader = new();
    private int _rubberCursor;

    public ServerTrack(TrackWaterState? water, TrackRubberState? rubber, int frequencyHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequencyHz);
        Water = water;
        Rubber = rubber;
        _hz = frequencyHz;
        _quietSteps = (int)(QuietSeconds * frequencyHz);
        if (rubber is not null)
        {
            _lastRubber = new RubberCell[rubber.CellCount];
            _rubberTouchedAt = new int[rubber.CellCount];
            _rubberTouched = new TouchedCells(rubber.CellCount, TouchedCapacity);
        }
        Array.Fill(_rubberTouchedAt ?? [], int.MinValue / 2);
        Resync();
    }

    /// <summary>La piste du serveur d'une composition : l'eau du circuit et une copie de la gomme de départ de la session ; null sans eau ni gomme.</summary>
    public static ServerTrack? Create(RaceCompositionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        TrackWaterState? water = context.Stage.CreateWater();
        TrackRubberState? rubber = context.Rubber is { } own ? new TrackRubberState(context.Stage.Course.Road, own.Grid, context.Stage.RubberSettings) : null;
        return water is null && rubber is null ? null : new ServerTrack(water, rubber, context.Rate.FrequencyHz);
    }

    public TrackWaterState? Water { get; }
    public TrackRubberState? Rubber { get; }

    /// <summary>Messages de cellules et octets de charge utile envoyés depuis la construction.</summary>
    public long CellMessages { get; private set; }
    public long CellBytes { get; private set; }

    /// <summary>Messages de cellules retenus par la limite par pas, depuis la construction.</summary>
    public long CellBacklogSteps { get; private set; }

    /// <summary>Cellules envoyées depuis la construction.</summary>
    public long CellsSent { get; private set; }

    /// <summary>Nouvelle tentative : la gomme repart de son état courant quantifié, comme celle de la session ; les valeurs « envoyées » sont celles de la piste.</summary>
    public void Reset()
    {
        Rubber?.Reset(Rubber.Grid.QuantizedCopy());
        Resync();
    }

    private void Resync()
    {
        if (Rubber is { } rubber)
            for (int i = 0; i < _lastRubber!.Length; i++) _lastRubber[i] = rubber.ReadCell(i);
        _rubberCursor = 0;
    }

    /// <summary>Avance l'eau au pas <paramref name="step"/> du serveur (le pas 1 est à l'instant 0, comme le premier pas du solveur d'un joueur).</summary>
    public void StepWater(long step, float dt)
    {
        Water?.Step((step - 1) * (double)dt, dt);
    }

    private Action<int, ReadOnlySpan<int>>? _onPassage;

    /// <summary>
    /// Relevé des passages (mesure et tests) : <paramref name="onPassage"/> reçoit, pour chaque voiture, les cellules de gomme que ses effets ont écrites à
    /// leur application (identifiant de la voiture, cellules). À appeler avant la course.
    /// </summary>
    public void ObservePassages(Action<int, ReadOnlySpan<int>> onPassage) => _onPassage = onPassage ?? throw new ArgumentNullException(nameof(onPassage));

    /// <summary>Applique à la piste les journaux d'un message du client <paramref name="from"/>, reçu au pas <paramref name="step"/>.</summary>
    public void ApplyJournals(ParticipantId from, long step, ReadOnlySpan<byte> payload)
    {
        _rubberTouched?.Clear();
        _reader.Apply(payload, -1, Water, Rubber, out _, null, _rubberTouched);
        Stamp(step);
        if (_rubberTouched is not null) _onPassage?.Invoke(from.Value, _rubberTouched.Cells);
    }

    /// <summary>Applique un lot d'effets des IA (eau puis gomme, voitures dans l'ordre ; la voiture d'indice <c>i</c> est l'identifiant <c>i + 1</c>) puis le vide.</summary>
    public void Apply(TrackEffectsBatch batch, long step)
    {
        for (int car = 0; car < batch.Water.Length; car++)
        {
            _rubberTouched?.Clear();
            Water?.ReplayJournal(batch.Water[car], null);
            Rubber?.ReplayJournal(batch.Rubber[car], _rubberTouched);
            Stamp(step);
            if (_rubberTouched is { Count: > 0 }) _onPassage?.Invoke(car + 1, _rubberTouched.Cells);
        }
        batch.Clear();
    }

    private void Stamp(long step)
    {
        int at = (int)step;
        if (_rubberTouched is not null) foreach (int cell in _rubberTouched.Cells) _rubberTouchedAt![cell] = at;
    }

    /// <summary>
    /// Balaye <c>⌈CellCount / Hz⌉</c> cellules de gomme, en tourniquet, et envoie en diffusion celles qui ont changé. Au plus
    /// <see cref="MaxCellMessagesPerStep"/> messages ; le balayage reprend au pas suivant où il s'est arrêté. L'eau n'est pas balayée : chaque client
    /// l'avance lui-même et reçoit tous les journaux (contrat-piste.md, section 5).
    /// </summary>
    public int Sweep(IRaceConnection connection, long step)
    {
        int messages = 0;
        if (Rubber is { } rubber && !SweepRubber(connection, step, rubber, ref messages)) CellBacklogSteps++;
        return messages;
    }

    private bool SweepRubber(IRaceConnection connection, long step, TrackRubberState rubber, ref int messages)
    {
        int count = _lastRubber!.Length, remaining = (count + _hz - 1) / _hz, cursor = _rubberCursor;
        _builder.Begin(step, TrackPayloads.LayerRubber);
        bool complete = true;
        while (remaining-- > 0)
        {
            RubberCell now = rubber.ReadCell(cursor);
            ref RubberCell last = ref _lastRubber[cursor];
            if (step - _rubberTouchedAt![cursor] >= _quietSteps && (MathF.Abs(now.Rubber - last.Rubber) > RubberEpsilon
                || MathF.Abs(now.Marbles - last.Marbles) > RubberEpsilon || MathF.Abs(now.Debris - last.Debris) > RubberEpsilon))
            {
                _builder.AddRubber(cursor, in now);
                last = now;
                CellsSent++;
            }
            if (++cursor == count) cursor = 0;
            if (!_builder.IsFull) continue;
            Post(connection, step);
            _builder.Begin(step, TrackPayloads.LayerRubber);
            if (++messages >= MaxCellMessagesPerStep) { complete = remaining == 0; break; }
        }
        _rubberCursor = cursor;
        Post(connection, step);
        if (_builder.Count > 0) messages++;
        return complete;
    }

    /// <summary>Avancement de l'instantané de la piste envoyé à une connexion qui arrive en cours de course : couche de gomme, puis couche d'eau, par cellule.</summary>
    public struct SnapshotCursor
    {
        internal int Layer, Cell;
        public bool Done;
        /// <summary>Messages envoyés depuis le début de l'instantané.</summary>
        public int Messages;
    }

    /// <summary>
    /// Envoie à <paramref name="to"/> au plus <paramref name="maxMessages"/> morceaux de l'instantané de la piste (toutes les cellules de gomme puis d'eau, des
    /// morceaux de <see cref="PayloadMessage.MaxPayloadBytes"/> au plus). Le dernier porte un <c>Step</c> négatif (<c>−Step</c>) ; sans cellule il part seul, vide.
    /// Un morceau que le transport refuse (arène pleine) est renvoyé au pas suivant.
    /// </summary>
    public void SendSnapshot(IRaceConnection connection, ParticipantId to, long step, ref SnapshotCursor cursor, int maxMessages)
    {
        int sent = 0;
        while (!cursor.Done && sent < maxMessages)
        {
            if (cursor.Layer == 0 && Rubber is null) cursor.Layer = 1;
            if (cursor.Layer == 1 && Water is null) cursor.Layer = 2;
            bool rubber = cursor.Layer == 0, water = cursor.Layer == 1;
            int count = rubber ? Rubber!.CellCount : water ? Water!.CellCount : 0;
            int capacity = rubber ? TrackPayloads.MaxRubberCellsPerMessage : TrackPayloads.MaxCellsPerMessage;
            int take = Math.Min(capacity, count - cursor.Cell);
            // The chunk is the last when no cell remains after it, in this layer and in the ones that follow.
            bool last = cursor.Cell + take >= count && (water || (rubber && Water is null) || cursor.Layer == 2);
            byte layers = water ? TrackPayloads.LayerWater : TrackPayloads.LayerRubber;
            _builder.Begin(last ? -step : step, layers);
            for (int i = 0; i < take; i++)
            {
                int cell = cursor.Cell + i;
                if (rubber) { RubberCell value = Rubber!.ReadCell(cell); _builder.AddRubber(cell, in value); }
                else { WaterCell value = Water!.ReadCell(cell); _builder.AddWater(cell, in value); }
            }
            ReadOnlySpan<byte> bytes = _builder.FinishAlways();
            long dropped = connection.Dropped;
            connection.Post(new PayloadMessage(new MessageHeader(ParticipantId.Server, to, step, 0, 0), PayloadKind.TrackCells, last ? -step : step, bytes.Length), bytes);
            if (connection.Dropped != dropped) return;
            sent++;
            cursor.Messages++;
            CellMessages++;
            CellBytes += bytes.Length;
            cursor.Cell += take;
            if (last) { cursor.Done = true; return; }
            if (cursor.Cell >= count) { cursor.Layer++; cursor.Cell = 0; }
        }
    }

    private void Post(IRaceConnection connection, long step)
    {
        ReadOnlySpan<byte> bytes = _builder.Finish();
        if (bytes.Length == 0) return;
        connection.Post(new PayloadMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), PayloadKind.TrackCells, step, bytes.Length), bytes);
        CellMessages++;
        CellBytes += bytes.Length;
    }
}
