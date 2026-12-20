namespace RacingGame.Race.Protocol;

/// <summary>Horloge d'un participant, en microsecondes de temps vrai.</summary>
public interface IParticipantClock
{
    long NowMicros { get; }
}

/// <summary>Horloge fixée par l'appelant (banc, tests).</summary>
public sealed class ManualClock : IParticipantClock
{
    public long NowMicros { get; set; }
}

/// <summary>
/// Transport simulé : latence, gigue, pertes des états, retransmission des messages fiables, limite des états, un serveur et
/// jusqu'à <see cref="MaxClients"/> clients. Un seul thread par participant, aucun verrou, aucune allocation après la construction
/// d'une extrémité. Contrat : docs/plans/archives/138-multijoueur-reseau-simule/contrat-transport.md, section 2.
/// </summary>
public sealed partial class SimulatedNetwork
{
    public const int MaxClients = 8;
    private const int MaxRetransmissions = 5;
    private const ulong SeedMix = 0x9E3779B97F4A7C15UL;

    private enum Kind : byte { Description, State, Contact, TrackEffects, Event, Standings, Clock, Payload }

    private struct Key
    {
        public long Deliver;
        public uint Sequence;
        public Kind Kind;
        public int Slot;
    }

    private sealed class Pool<T> where T : struct
    {
        public readonly T[] Items;
        private readonly int[] _free;
        private int _freeCount;

        public Pool(int capacity)
        {
            Items = new T[capacity];
            _free = new int[capacity];
            for (int i = 0; i < capacity; i++) _free[i] = capacity - 1 - i;
            _freeCount = capacity;
        }

        public bool IsFull => _freeCount == 0;

        public int Take() => _free[--_freeCount];

        public void Release(int slot) => _free[_freeCount++] = slot;
    }

    /// <summary>Un sens (émetteur vers destinataire) : aléa propre, tas des messages en vol et réserves de créneaux par type.</summary>
    private sealed class Direction
    {
        private readonly SimulatedNetwork _owner;
        private readonly Pool<CarDescriptionMessage> _descriptions;
        private readonly Pool<CarStateMessage> _states;
        private readonly Pool<ContactMessage> _contacts;
        private readonly Pool<TrackEffectsMessage> _effects;
        private readonly Pool<RaceEventMessage> _events;
        private readonly Pool<StandingsMessage> _standings;
        private readonly Pool<ClockMessage> _clocks;
        private readonly Pool<PayloadMessage> _payloads;
        private readonly PayloadArena _arena;
        private readonly int[] _arenaSlots;
        private readonly Key[] _heap;
        private int _heapCount;
        private DeterministicRandom _random;
        private long _lastReliableDeliver = long.MinValue;
        private readonly long[] _lastTransmitted = new long[256];
        private readonly long[] _lastDelivered = new long[256];

        public Direction(SimulatedNetwork owner, ParticipantId from, ParticipantId to, int capacity)
        {
            _owner = owner;
            _descriptions = new(capacity);
            _states = new(capacity);
            _contacts = new(capacity);
            _effects = new(capacity);
            _events = new(capacity);
            _standings = new(capacity);
            _clocks = new(capacity);
            _payloads = new(capacity);
            _arena = new PayloadArena(capacity);
            _arenaSlots = new int[capacity];
            _heap = new Key[capacity];
            ulong mix = unchecked(SeedMix * (ulong)(1 + 2 * from.Value + 512 * to.Value));
            _random = new DeterministicRandom(owner._conditions.Seed ^ mix);
            Array.Fill(_lastTransmitted, long.MinValue);
            Array.Fill(_lastDelivered, long.MinValue);
        }

        public long Dropped { get; set; }

        public bool HasMessage => _heapCount > 0;

        /// <summary>Connexion fermée : plus rien n'y est posté, plus rien n'en est livré.</summary>
        public bool Closed { get; set; }

        public void ForgetOrdering() { _lastReliableDeliver = long.MinValue; Array.Fill(_lastTransmitted, long.MinValue); Array.Fill(_lastDelivered, long.MinValue); }

        public ref readonly Key Head => ref _heap[0];

        /// <summary>Calcule l'en-tête et l'échéance d'un message ; faux s'il est perdu (non fiable).</summary>
        private bool Stamp(in MessageHeader header, long send, bool reliable, out MessageHeader stamped, out long deliver)
        {
            stamped = header;
            deliver = send;
            NetworkConditions c = _owner._conditions;
            uint sequence = _owner._sequence++;
            if (_owner.Bypass)
            {
                stamped = header with { DeliverAtStep = header.EmitStep, Sequence = sequence };
                return true;
            }
            double u = _random.NextDouble();
            double delayMs = c.LatencyMs + c.JitterMs * (2 * u - 1);
            deliver = send + Math.Max(Micros(delayMs), _owner._periodMicros);
            if (reliable)
            {
                for (int i = 0; i < MaxRetransmissions && _random.NextDouble() < c.LossRate; i++)
                {
                    double v = _random.NextDouble();
                    deliver += Micros(2 * c.LatencyMs + c.JitterMs * (2 * v - 1));
                    _owner.Retransmitted++;
                }
                if (deliver < _lastReliableDeliver) deliver = _lastReliableDeliver;
                _lastReliableDeliver = deliver;
            }
            else if (_random.NextDouble() < c.LossRate)
            {
                _owner.Lost++;
                return false;
            }
            _owner.DelayedCount++;
            _owner.DelaySumMicros += deliver - send;
            long delaySteps = (long)Math.Round((deliver - send) * (double)_owner._rateHz / 1e6, MidpointRounding.AwayFromZero);
            stamped = header with { DeliverAtStep = header.EmitStep + delaySteps, Sequence = sequence };
            return true;
        }

        private static long Micros(double ms) => (long)Math.Round(ms * 1000d, MidpointRounding.AwayFromZero);

        private bool Reserve(bool poolFull)
        {
            if (poolFull || _heapCount == _heap.Length)
            {
                Dropped++;
                return false;
            }
            return true;
        }

        private void Push(long deliver, uint sequence, Kind kind, int slot)
        {
            int i = _heapCount++;
            Key key = new() { Deliver = deliver, Sequence = sequence, Kind = kind, Slot = slot };
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (!Less(in key, in _heap[parent])) break;
                _heap[i] = _heap[parent];
                i = parent;
            }
            _heap[i] = key;
        }

        private Key Pop()
        {
            Key top = _heap[0];
            Key last = _heap[--_heapCount];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= _heapCount) break;
                if (child + 1 < _heapCount && Less(in _heap[child + 1], in _heap[child])) child++;
                if (!Less(in _heap[child], in last)) break;
                _heap[i] = _heap[child];
                i = child;
            }
            if (_heapCount > 0) _heap[i] = last;
            return top;
        }

        private static bool Less(in Key a, in Key b) => a.Deliver < b.Deliver || (a.Deliver == b.Deliver && a.Sequence < b.Sequence);

        public void Post(in CarDescriptionMessage m, long send)
        {
            if (!Reserve(_descriptions.IsFull) || !Stamp(m.Header, send, true, out MessageHeader h, out long deliver)) return;
            int slot = _descriptions.Take();
            _descriptions.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.Description, slot);
        }

        public void Post(in CarStateMessage m, long send)
        {
            if (!Reserve(_states.IsFull)) return;
            if (!_owner.Bypass && _owner._stateInterval > 0)
            {
                long last = _lastTransmitted[m.Car.Value];
                if (last != long.MinValue && m.Header.EmitStep - last < _owner._stateInterval)
                {
                    _owner.Decimated++;
                    return;
                }
                _lastTransmitted[m.Car.Value] = m.Header.EmitStep;
            }
            if (!Stamp(m.Header, send, false, out MessageHeader h, out long deliver)) return;
            int slot = _states.Take();
            _states.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.State, slot);
        }

        public void Post(in ContactMessage m, long send)
        {
            if (!Reserve(_contacts.IsFull) || !Stamp(m.Header, send, true, out MessageHeader h, out long deliver)) return;
            int slot = _contacts.Take();
            _contacts.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.Contact, slot);
        }

        public void Post(in TrackEffectsMessage m, long send)
        {
            if (!Reserve(_effects.IsFull) || !Stamp(m.Header, send, true, out MessageHeader h, out long deliver)) return;
            int slot = _effects.Take();
            _effects.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.TrackEffects, slot);
        }

        public void Post(in RaceEventMessage m, long send)
        {
            if (!Reserve(_events.IsFull) || !Stamp(m.Header, send, true, out MessageHeader h, out long deliver)) return;
            int slot = _events.Take();
            _events.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.Event, slot);
        }

        public void Post(in StandingsMessage m, long send)
        {
            if (!Reserve(_standings.IsFull) || !Stamp(m.Header, send, true, out MessageHeader h, out long deliver)) return;
            int slot = _standings.Take();
            _standings.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.Standings, slot);
        }

        public void Post(in ClockMessage m, long send)
        {
            if (!Reserve(_clocks.IsFull) || !Stamp(m.Header, send, true, out MessageHeader h, out long deliver)) return;
            int slot = _clocks.Take();
            _clocks.Items[slot] = m with { Header = h };
            Push(deliver, h.Sequence, Kind.Clock, slot);
        }

        public void Post(in PayloadMessage m, ReadOnlySpan<byte> payload, long send)
        {
            if (!Reserve(_payloads.IsFull)) return;
            if (!_arena.TryStore(payload, out int arenaSlot))
            {
                Dropped++;
                return;
            }
            if (!Stamp(m.Header, send, true, out MessageHeader h, out long deliver))
            {
                _arena.Release(arenaSlot);
                return;
            }
            int slot = _payloads.Take();
            _payloads.Items[slot] = m with { Header = h, Length = payload.Length };
            _arenaSlots[slot] = arenaSlot;
            Push(deliver, h.Sequence, Kind.Payload, slot);
        }

        /// <summary>Retire et livre le message de tête ; rend vrai s'il a été remis au sink (faux : état périmé ignoré).</summary>
        public bool DeliverHead(IRaceMessageSink sink)
        {
            Key key = Pop();
            _owner.LastDeliverMicros = key.Deliver;
            bool delivered = true;
            switch (key.Kind)
            {
                case Kind.Description:
                    sink.OnCarDescription(in _descriptions.Items[key.Slot]);
                    _descriptions.Release(key.Slot);
                    break;
                case Kind.State:
                    ref readonly CarStateMessage state = ref _states.Items[key.Slot];
                    byte car = state.Car.Value;
                    if (!_owner.Bypass && state.Header.EmitStep <= _lastDelivered[car])
                    {
                        _owner.Stale++;
                        delivered = false;
                    }
                    else
                    {
                        _lastDelivered[car] = state.Header.EmitStep;
                        sink.OnCarState(in state);
                    }
                    _states.Release(key.Slot);
                    break;
                case Kind.Contact:
                    sink.OnContact(in _contacts.Items[key.Slot]);
                    _contacts.Release(key.Slot);
                    break;
                case Kind.TrackEffects:
                    sink.OnTrackEffects(in _effects.Items[key.Slot]);
                    _effects.Release(key.Slot);
                    break;
                case Kind.Clock:
                    sink.OnClock(in _clocks.Items[key.Slot]);
                    _clocks.Release(key.Slot);
                    break;
                case Kind.Payload:
                    ref readonly PayloadMessage payload = ref _payloads.Items[key.Slot];
                    sink.OnPayload(in payload, _arena.View(_arenaSlots[key.Slot], payload.Length));
                    _arena.Release(_arenaSlots[key.Slot]);
                    _payloads.Release(key.Slot);
                    break;
                case Kind.Standings:
                    sink.OnStandings(in _standings.Items[key.Slot]);
                    _standings.Release(key.Slot);
                    break;
                default:
                    sink.OnRaceEvent(in _events.Items[key.Slot]);
                    _events.Release(key.Slot);
                    break;
            }
            return delivered;
        }
    }

    private readonly NetworkConditions _conditions;
    private readonly int _rateHz;
    private readonly long _periodMicros;
    private readonly int _capacity;
    private readonly long _stateInterval;
    private readonly Endpoint?[] _clients = new Endpoint?[MaxClients];
    private int _clientCount;
    private Endpoint? _server;
    private uint _sequence;

    public SimulatedNetwork(NetworkConditions conditions, int rateHz, int capacityPerDirection = 8192)
    {
        if (rateHz < 1) throw new ArgumentOutOfRangeException(nameof(rateHz));
        if (capacityPerDirection < 1) throw new ArgumentOutOfRangeException(nameof(capacityPerDirection));
        _conditions = conditions;
        _rateHz = rateHz;
        _periodMicros = (long)Math.Round(1e6 / rateHz, MidpointRounding.AwayFromZero);
        _capacity = capacityPerDirection;
        _stateInterval = conditions.StateRateHz <= 0 ? 0 : Math.Max(1, (long)Math.Round((double)rateHz / conditions.StateRateHz, MidpointRounding.AwayFromZero));
    }

    /// <summary>Vrai : délai nul, aucune perte ni limite, <c>Drain</c> livre tout (remise à zéro, republication).</summary>
    public bool Bypass
    {
        get => _bypass;
        set
        {
            // Une remise à zéro rembobine pas et horloge : ordre des fiables, cadence et pas livrés de la tentative précédente sont oubliés.
            if (value && !_bypass) { _server?.ForgetOrdering(); for (int i = 0; i < _clientCount; i++) _clients[i]!.ForgetOrdering(); }
            _bypass = value;
        }
    }

    private bool _bypass;

    /// <summary>États perdus.</summary>
    public long Lost { get; private set; }

    /// <summary>Messages fiables retardés par une perte (une unité par retransmission).</summary>
    public long Retransmitted { get; private set; }

    /// <summary>États non transmis par la limite <see cref="NetworkConditions.StateRateHz"/>.</summary>
    public long Decimated { get; private set; }

    /// <summary>États livrés plus vieux que le dernier livré pour la même voiture, ignorés.</summary>
    public long Stale { get; private set; }

    /// <summary>Messages non perdus et somme de leurs délais (µs) ; sert aux mesures des tests.</summary>
    internal long DelayedCount { get; private set; }

    internal long DelaySumMicros { get; private set; }

    /// <summary>Échéance (µs) du dernier message sorti de file ; sert aux mesures des tests.</summary>
    internal long LastDeliverMicros { get; private set; }

    /// <summary>Extrémité du serveur ; à prendre une fois, avant ou après les clients.</summary>
    public IRaceConnection Server(IParticipantClock clock)
    {
        if (_server is not null) throw new InvalidOperationException("Le serveur est déjà pris.");
        _server = new Endpoint(this, ParticipantId.Server, clock, isServer: true);
        for (int i = 0; i < _clientCount; i++) Link(_server, _clients[i]!);
        return _server;
    }

    /// <summary>
    /// Extrémité d'un client ; au plus <see cref="MaxClients"/>, adresses distinctes. Avec la poignée de main, l'adresse va de 128 à 135 (<see cref="JoinPayloads.Address"/>) ;
    /// <paramref name="randomStream"/> nomme le flux d'aléa (perte, gigue) des deux sens de ce client, par défaut l'adresse : le participant attendu le garde identique d'un banc à l'autre.
    /// </summary>
    public IRaceConnection Connect(ParticipantId id, IParticipantClock clock, ParticipantId? randomStream = null)
    {
        if (_clientCount == MaxClients) throw new InvalidOperationException("Trop de clients.");
        if (id == ParticipantId.Server || id == ParticipantId.Broadcast) throw new ArgumentException("Identifiant réservé.", nameof(id));
        for (int i = 0; i < _clientCount; i++)
            if (_clients[i]!.Local == id) throw new InvalidOperationException("Identifiant déjà connecté.");
        Endpoint client = new(this, id, clock, isServer: false) { RandomStream = randomStream ?? id };
        _clients[_clientCount++] = client;
        if (_server is not null) Link(_server, client);
        return client;
    }

    /// <summary>Adresses déjà prises par <see cref="Connect"/>, fermées comprises : la suivante est <see cref="JoinPayloads.Address"/>(ClientCount).</summary>
    public int ClientCount => _clientCount;

    /// <summary>Le client de cette extrémité disparaît du réseau : ses messages en vol sont perdus et le serveur ne lui envoie plus rien. Son adresse n'est pas rendue.</summary>
    public void Disconnect(IRaceConnection client)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (client is Endpoint endpoint) endpoint.Close();
    }

    private void Link(Endpoint server, Endpoint client)
    {
        Direction up = new(this, client.RandomStream, ParticipantId.Server, _capacity);
        Direction down = new(this, ParticipantId.Server, client.RandomStream, _capacity);
        client.AddOutgoing(up, ParticipantId.Server);
        server.AddIncoming(up);
        server.AddOutgoing(down, client.Local);
        client.AddIncoming(down);
    }
}
