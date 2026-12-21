namespace RacingGame.Race.Protocol;

/// <summary>
/// Transport en mémoire : deux sens, chacun une file FIFO préallouée, aucun verrou, aucune allocation après la construction (hors la première
/// charge utile, qui alloue l'arène). Une file pleine ignore le message et incrémente <see cref="IRaceConnection.Dropped"/>.
/// Chaque sens est une file à un producteur et un consommateur (contrat-pipeline.md, section 2) : le producteur écrit l'élément typé puis l'entrée de la
/// file d'ordre, qu'il publie par <see cref="Volatile.Write(ref long, long)"/> ; le consommateur lit cette queue par <see cref="Volatile.Read(ref long)"/>, puis
/// l'élément, puis publie sa tête. Avec <c>threadSafe</c> les deux extrémités d'un sens peuvent vivre dans deux threads (session et pipeline) ;
/// sans, tout tient dans un seul thread et les accès restent simples.
/// </summary>
public sealed class InMemoryRaceLink
{
    private enum Kind : byte { Description, State, Contact, TrackEffects, Event, Standings, Payload }

    // File d'un type : le producteur est seul à écrire _tail et l'élément, le consommateur seul à écrire _head ; chacun lit l'index de l'autre.
    private sealed class Ring<T> where T : struct, IRaceMessage
    {
        private readonly T[] _items;
        private readonly bool _threadSafe;
        private long _head, _tail;

        public Ring(int capacity, bool threadSafe)
        {
            _items = new T[capacity];
            _threadSafe = threadSafe;
        }

        // Producteur : l'élément s'écrit ici, sa publication est celle de la file d'ordre.
        public bool TryEnqueue(in T item)
        {
            if (_tail - ReadHead() == _items.Length) return false;
            _items[(int)(_tail % _items.Length)] = item;
            _tail++;
            return true;
        }

        public ref readonly T Peek() => ref _items[(int)(_head % _items.Length)];

        // Consommateur.
        public void Pop()
        {
            long next = _head + 1;
            if (_threadSafe) Volatile.Write(ref _head, next);
            else _head = next;
        }

        public bool IsFull => _tail - ReadHead() == _items.Length;

        private long ReadHead() => _threadSafe ? Volatile.Read(ref _head) : _head;
    }

    // Octets des charges utiles d'un sens : anneau à un producteur et un consommateur, livré dans l'ordre d'envoi (la file d'ordre est FIFO), donc l'espace se
    // libère dans l'ordre. Le producteur compte en position logique croissante (_written) ; le consommateur publie la fin du dernier emplacement rendu (_freed).
    private sealed class PayloadBytes
    {
        private readonly int _capacity, _maxEntries;
        private readonly bool _threadSafe;
        private byte[]? _bytes;
        private int[]? _start;
        private long[]? _end;
        private long _written, _stored, _freed, _released;

        public PayloadBytes(int maxEntries, bool threadSafe, int capacityBytes = PayloadMessage.DefaultArenaBytes)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(capacityBytes, PayloadMessage.MaxPayloadBytes);
            _maxEntries = maxEntries;
            _capacity = capacityBytes;
            _threadSafe = threadSafe;
        }

        // Producteur. Copie la charge utile et rend vrai ; faux (rien copié) si elle est trop grande ou si l'anneau est plein.
        public bool TryStore(ReadOnlySpan<byte> payload)
        {
            int length = payload.Length;
            if (length > PayloadMessage.MaxPayloadBytes) return false;
            if (_bytes is null)
            {
                _bytes = new byte[_capacity];
                _start = new int[_maxEntries];
                _end = new long[_maxEntries];
            }
            int offset = (int)(_written % _capacity);
            long pad = offset + length > _capacity ? _capacity - offset : 0;
            long freed = _threadSafe ? Volatile.Read(ref _freed) : _freed;
            if (_written + pad + length - freed > _capacity) return false;
            if (pad > 0) offset = 0;
            payload.CopyTo(_bytes.AsSpan(offset, length));
            int entry = (int)(_stored % _maxEntries);
            _start![entry] = offset;
            _written += pad + length;
            _end![entry] = _written;
            _stored++;
            return true;
        }

        // Consommateur : l'emplacement de tête, valable jusqu'à Release.
        public ReadOnlySpan<byte> View(int length) => _bytes.AsSpan(_start![(int)(_released % _maxEntries)], length);

        public void Release()
        {
            long end = _end![(int)(_released % _maxEntries)];
            _released++;
            if (_threadSafe) Volatile.Write(ref _freed, end);
            else _freed = end;
        }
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
        private readonly PayloadBytes _arena;
        private readonly Kind[] _order;
        private readonly bool _threadSafe;
        // File d'ordre : _orderTail écrit par le producteur seul (publié après l'élément typé), _orderHead par le consommateur seul.
        private long _orderHead, _orderTail, _dropped;
        private uint _sequence;

        public Direction(int capacity, bool threadSafe)
        {
            _threadSafe = threadSafe;
            _descriptions = new(capacity, threadSafe);
            _states = new(capacity, threadSafe);
            _contacts = new(capacity, threadSafe);
            _effects = new(capacity, threadSafe);
            _events = new(capacity, threadSafe);
            _standings = new(capacity, threadSafe);
            _payloads = new(capacity, threadSafe);
            _arena = new PayloadBytes(capacity, threadSafe);
            _order = new Kind[capacity];
        }

        public long Dropped => _threadSafe ? Volatile.Read(ref _dropped) : _dropped;

        private void Drop()
        {
            if (_threadSafe) Volatile.Write(ref _dropped, _dropped + 1);
            else _dropped++;
        }

        private long OrderHead => _threadSafe ? Volatile.Read(ref _orderHead) : _orderHead;

        private bool Reserve(bool typedFull)
        {
            if (typedFull || _orderTail - OrderHead == _order.Length)
            {
                Drop();
                return false;
            }
            return true;
        }

        // L'entrée d'ordre s'écrit après l'élément typé, puis la queue se publie : le consommateur ne voit l'entrée qu'avec l'élément.
        private void Commit(Kind kind)
        {
            _order[(int)(_orderTail % _order.Length)] = kind;
            _sequence++;
            if (_threadSafe) Volatile.Write(ref _orderTail, _orderTail + 1);
            else _orderTail++;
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
            if (!_arena.TryStore(payload))
            {
                Drop();
                return;
            }
            _payloads.TryEnqueue(m with { Header = Stamp(m.Header, latency), Length = payload.Length });
            Commit(Kind.Payload);
        }

        public int Drain(long step, IRaceMessageSink sink)
        {
            int delivered = 0;
            while (true)
            {
                long tail = _threadSafe ? Volatile.Read(ref _orderTail) : _orderTail;
                if (_orderHead == tail) return delivered;
                Kind kind = _order[(int)(_orderHead % _order.Length)];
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
                        sink.OnPayload(in _payloads.Peek(), _arena.View(_payloads.Peek().Length));
                        _arena.Release();
                        _payloads.Pop();
                        break;
                    default:
                        if (_events.Peek().Header.DeliverAtStep > step) return delivered;
                        sink.OnRaceEvent(in _events.Peek());
                        _events.Pop();
                        break;
                }
                long next = _orderHead + 1;
                if (_threadSafe) Volatile.Write(ref _orderHead, next);
                else _orderHead = next;
                delivered++;
            }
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

    /// <param name="threadSafe">Vrai : le producteur et le consommateur de chaque sens sont deux threads (la session et le pipeline du monde des IA).</param>
    public InMemoryRaceLink(RaceLinkOptions options, int capacityPerDirection = 4096, bool threadSafe = false)
    {
        if (options.LatencyBatches < 1) throw new ArgumentOutOfRangeException(nameof(options), "LatencyBatches must be at least 1.");
        if (options.SubStepsPerBatch < 1) throw new ArgumentOutOfRangeException(nameof(options), "SubStepsPerBatch must be at least 1.");
        if (capacityPerDirection < 1) throw new ArgumentOutOfRangeException(nameof(capacityPerDirection));
        _latency = options.LatencySteps;
        _toServer = new Direction(capacityPerDirection, threadSafe);
        _toClient = new Direction(capacityPerDirection, threadSafe);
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
