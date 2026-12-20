namespace RacingGame.Race.Protocol;

/// <summary>
/// Transport en mémoire : deux sens, chacun une file FIFO préallouée. Un seul thread (celui de la simulation), aucun verrou, aucune
/// allocation après la construction. Une file pleine ignore le message et incrémente <see cref="IRaceConnection.Dropped"/>.
/// </summary>
public sealed class InMemoryRaceLink
{
    private enum Kind : byte { Description, State, Contact, TrackEffects, Event, Standings, Payload }

    private sealed class Ring<T> where T : struct, IRaceMessage
    {
        private readonly T[] _items;
        private int _head, _count;

        public Ring(int capacity) => _items = new T[capacity];

        public bool TryEnqueue(in T item)
        {
            if (_count == _items.Length) return false;
            _items[(_head + _count) % _items.Length] = item;
            _count++;
            return true;
        }

        public ref readonly T Peek() => ref _items[_head];

        public void Pop()
        {
            _head = (_head + 1) % _items.Length;
            _count--;
        }

        public bool IsFull => _count == _items.Length;
    }

    /// <summary>Un sens : une file par type de message et la file d'ordre d'émission.</summary>
    private sealed class Direction
    {
        private readonly Ring<CarDescriptionMessage> _descriptions;
        private readonly Ring<CarStateMessage> _states;
        private readonly Ring<ContactMessage> _contacts;
        private readonly Ring<TrackEffectsMessage> _effects;
        private readonly Ring<RaceEventMessage> _events;
        private readonly Ring<StandingsMessage> _standings;
        private readonly Ring<PayloadMessage> _payloads;
        private readonly PayloadArena _arena;
        private readonly int[] _arenaSlots;
        private int _payloadHead;
        private readonly Kind[] _order;
        private int _orderHead, _orderCount;
        private uint _sequence;

        public Direction(int capacity)
        {
            _descriptions = new(capacity);
            _states = new(capacity);
            _contacts = new(capacity);
            _effects = new(capacity);
            _events = new(capacity);
            _standings = new(capacity);
            _payloads = new(capacity);
            _arena = new PayloadArena(capacity);
            _arenaSlots = new int[capacity];
            _order = new Kind[capacity];
        }

        public long Dropped { get; private set; }

        private bool Reserve(bool typedFull)
        {
            if (typedFull || _orderCount == _order.Length)
            {
                Dropped++;
                return false;
            }
            return true;
        }

        private void Commit(Kind kind)
        {
            _order[(_orderHead + _orderCount) % _order.Length] = kind;
            _orderCount++;
            _sequence++;
        }

        private MessageHeader Stamp(in MessageHeader header, int latency) =>
            header with { DeliverAtStep = header.EmitStep + latency, Sequence = _sequence };

        public void Post(in CarDescriptionMessage m, int latency)
        {
            if (!Reserve(_descriptions.IsFull)) return;
            _descriptions.TryEnqueue(m with { Header = Stamp(m.Header, latency) });
            Commit(Kind.Description);
        }

        public void Post(in CarStateMessage m, int latency)
        {
            if (!Reserve(_states.IsFull)) return;
            _states.TryEnqueue(m with { Header = Stamp(m.Header, latency) });
            Commit(Kind.State);
        }

        public void Post(in ContactMessage m, int latency)
        {
            if (!Reserve(_contacts.IsFull)) return;
            _contacts.TryEnqueue(m with { Header = Stamp(m.Header, latency) });
            Commit(Kind.Contact);
        }

        public void Post(in TrackEffectsMessage m, int latency)
        {
            if (!Reserve(_effects.IsFull)) return;
            _effects.TryEnqueue(m with { Header = Stamp(m.Header, latency) });
            Commit(Kind.TrackEffects);
        }

        public void Post(in RaceEventMessage m, int latency)
        {
            if (!Reserve(_events.IsFull)) return;
            _events.TryEnqueue(m with { Header = Stamp(m.Header, latency) });
            Commit(Kind.Event);
        }

        public void Post(in StandingsMessage m, int latency)
        {
            if (!Reserve(_standings.IsFull)) return;
            _standings.TryEnqueue(m with { Header = Stamp(m.Header, latency) });
            Commit(Kind.Standings);
        }

        public void Post(in PayloadMessage m, ReadOnlySpan<byte> payload, int latency)
        {
            if (!Reserve(_payloads.IsFull)) return;
            if (!_arena.TryStore(payload, out int slot))
            {
                Dropped++;
                return;
            }
            _arenaSlots[(_payloadHead + _payloadCount) % _arenaSlots.Length] = slot;
            _payloadCount++;
            _payloads.TryEnqueue(m with { Header = Stamp(m.Header, latency), Length = payload.Length });
            Commit(Kind.Payload);
        }

        private int _payloadCount;

        public int Drain(long step, IRaceMessageSink sink)
        {
            int delivered = 0;
            while (_orderCount > 0)
            {
                Kind kind = _order[_orderHead];
                switch (kind)
                {
                    case Kind.Description:
                        if (_descriptions.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnCarDescription(in _descriptions.Peek());
                        _descriptions.Pop();
                        break;
                    case Kind.State:
                        if (_states.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnCarState(in _states.Peek());
                        _states.Pop();
                        break;
                    case Kind.Contact:
                        if (_contacts.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnContact(in _contacts.Peek());
                        _contacts.Pop();
                        break;
                    case Kind.TrackEffects:
                        if (_effects.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnTrackEffects(in _effects.Peek());
                        _effects.Pop();
                        break;
                    case Kind.Standings:
                        if (_standings.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnStandings(in _standings.Peek());
                        _standings.Pop();
                        break;
                    case Kind.Payload:
                        if (_payloads.Peek().Header.DeliverAtStep > step) return delivered;
                        int arenaSlot = _arenaSlots[_payloadHead];
                        sink.OnPayload(in _payloads.Peek(), _arena.View(arenaSlot, _payloads.Peek().Length));
                        _arena.Release(arenaSlot);
                        _payloadHead = (_payloadHead + 1) % _arenaSlots.Length;
                        _payloadCount--;
                        _payloads.Pop();
                        break;
                    default:
                        if (_events.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnRaceEvent(in _events.Peek());
                        _events.Pop();
                        break;
                }
                _orderHead = (_orderHead + 1) % _order.Length;
                _orderCount--;
                delivered++;
            }
            return delivered;
        }
    }

    private sealed class Endpoint(ParticipantId local, int latency, Direction outgoing, Direction incoming) : IRaceConnection
    {
        public ParticipantId Local { get; } = local;
        public int LatencySteps { get; } = latency;
        public long Dropped => outgoing.Dropped;
        public void Post(in CarDescriptionMessage message) => outgoing.Post(in message, LatencySteps);
        public void Post(in CarStateMessage message) => outgoing.Post(in message, LatencySteps);
        public void Post(in ContactMessage message) => outgoing.Post(in message, LatencySteps);
        public void Post(in TrackEffectsMessage message) => outgoing.Post(in message, LatencySteps);
        public void Post(in RaceEventMessage message) => outgoing.Post(in message, LatencySteps);
        public void Post(in StandingsMessage message) => outgoing.Post(in message, LatencySteps);
        public void Post(in ClockMessage message) { }
        public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload) => outgoing.Post(in message, payload, LatencySteps);
        public int Drain(long step, IRaceMessageSink sink) => incoming.Drain(step, sink);
    }

    private readonly Direction _toServer, _toClient;
    private readonly int _latency;
    private Endpoint? _client;

    public InMemoryRaceLink(RaceLinkOptions options, int capacityPerDirection = 4096)
    {
        if (options.LatencyBatches < 1) throw new ArgumentOutOfRangeException(nameof(options), "LatencyBatches must be at least 1.");
        if (options.SubStepsPerBatch < 1) throw new ArgumentOutOfRangeException(nameof(options), "SubStepsPerBatch must be at least 1.");
        if (capacityPerDirection < 1) throw new ArgumentOutOfRangeException(nameof(capacityPerDirection));
        _latency = options.LatencySteps;
        _toServer = new Direction(capacityPerDirection);
        _toClient = new Direction(capacityPerDirection);
        Server = new Endpoint(ParticipantId.Server, _latency, _toClient, _toServer);
    }

    public IRaceConnection Server { get; }

    /// <summary>Extrémité du client ; un seul client au plan 1.</summary>
    public IRaceConnection Client(ParticipantId id)
    {
        if (_client is null) _client = new Endpoint(id, _latency, _toServer, _toClient);
        else if (_client.Local != id) throw new InvalidOperationException("Un seul client est pris en charge.");
        return _client;
    }
}
