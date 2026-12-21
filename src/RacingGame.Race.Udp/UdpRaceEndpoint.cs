using System.Buffers.Binary;
using LiteNetLib;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Udp;

/// <summary>
/// Cœur commun du serveur et du client UDP (contrat-udp.md, sections 2 à 5) : le pas (<c>Post</c>, <c>Drain</c>) encode dans un anneau d'octets sortant et décode
/// depuis un anneau entrant, sans appel à LiteNetLib ni verrou ; <see cref="UdpPump"/> relie les anneaux au réseau. Un seul thread de pas par extrémité.
/// </summary>
public abstract class UdpRaceEndpoint : IRaceConnection, ISignedConnection, IDisposable
{
    /// <summary>Taille de chaque anneau d'octets.</summary>
    public const int RingBytes = 4 * 1024 * 1024;

    /// <summary>Chaîne de connexion de LiteNetLib : le protocole du fil.</summary>
    public static string ConnectionKey => "rg-race/" + WireCodec.ProtocolVersion;

    internal const byte ReliableChannel = 0;
    internal const byte StateChannel = 1;
    /// <summary>Ping et Pong de l'horloge : non fiable, pour ne jamais attendre derrière l'instantané de la piste ni les morceaux du replay (canal 0).</summary>
    internal const byte ClockChannel = 2;
    internal const int ChannelCount = 3;

    /// <summary>Canal et mode d'envoi d'une trame : états et horloge non fiables sur leur canal, le reste fiable et ordonné sur le canal 0.</summary>
    internal static byte ChannelOf(byte wireKind, out DeliveryMethod method)
    {
        if (wireKind == (byte)WireKind.CarState) { method = DeliveryMethod.Unreliable; return StateChannel; }
        if (wireKind == (byte)WireKind.Clock) { method = DeliveryMethod.Unreliable; return ClockChannel; }
        method = DeliveryMethod.ReliableOrdered;
        return ReliableChannel;
    }
    internal const byte BroadcastTag = 255;

    private const int OffsetFrom = 1, OffsetEmitStep = 3, OffsetSequence = 11, OffsetBody = 15;
    private const int DelayBytes = 4 * 1024 * 1024, DelayRecords = 32768;

    private protected readonly ByteRing Outgoing = new(RingBytes);
    private protected readonly ByteRing Incoming = new(RingBytes);
    private protected readonly byte[] PumpFrame = new byte[WireCodec.MaxFrameBytes];

    private readonly byte[] _frame = new byte[WireCodec.MaxFrameBytes];
    private readonly byte[] _inFrame = new byte[WireCodec.MaxFrameBytes];
    private readonly NetworkConditions? _conditions;
    private readonly byte[][] _keys;
    private readonly bool[] _hasKey;
    private readonly Delivery _delivery;
    private readonly long[] _lastDelivered;
    private DelayQueue? _reliableQueue, _stateQueue;
    private DeterministicRandom[]? _random;
    private long[]? _lastTransmitted;
    private long _stateInterval;
    private int _rateHz;
    private long _step;
    private uint _sequence;
    private long _overflow;
    private readonly long[] _sentByWireKind = new long[256];
    private readonly long[] _sentByPayloadKind = new long[256];

    private protected UdpRaceEndpoint(int peerSlots, NetworkConditions? conditions)
    {
        _conditions = conditions;
        _keys = new byte[peerSlots][];
        for (int i = 0; i < peerSlots; i++) _keys[i] = new byte[FrameSigner.KeyBytes];
        _hasKey = new bool[peerSlots];
        _delivery = new Delivery(this);
        // Serveur : un ordre par (pair, voiture) ; les états ne sont pas signés, un pair qui revendique la voiture d'un autre ne doit pas rendre ses états périmés.
        _lastDelivered = new long[IsServer ? 256 * 256 : 256];
        Array.Fill(_lastDelivered, long.MinValue);
        if (conditions is not null)
        {
            _reliableQueue = new DelayQueue(DelayBytes, DelayRecords);
            _stateQueue = new DelayQueue(DelayBytes, DelayRecords);
            _random = new DeterministicRandom[peerSlots];
            _lastTransmitted = new long[peerSlots * 256];
            Array.Fill(_lastTransmitted, long.MinValue);
        }
    }

    public abstract ParticipantId Local { get; }

    /// <summary>
    /// Transport réel : 0, la livraison est immédiate à l'arrivée de la trame. Avec des conditions injectées (bancs) : la latence injectée en pas, au moins 1, comme
    /// <c>SimulatedNetwork</c> : la session en tire la durée de vie de ses contacts provisoires, qui doit couvrir l'aller-retour.
    /// </summary>
    public int LatencySteps => _conditions is { } c && _rateHz > 0 ? Math.Max(1, (int)Math.Round(c.LatencyMs * _rateHz / 1000d, MidpointRounding.AwayFromZero)) : 0;

    /// <summary>Trames non envoyées faute de place dans l'anneau sortant, ou adressées à une destination qui n'existe pas.</summary>
    public long Dropped { get; private set; }

    /// <summary>Trames reçues refusées pour une signature fausse.</summary>
    public long BadSignature { get; private set; }

    /// <summary>Trames reçues que le codec refuse (tronquées, valeur ou type inconnus).</summary>
    public long Malformed { get; private set; }

    /// <summary>États reçus plus anciens que le dernier livré pour la même voiture, ignorés.</summary>
    public long Stale { get; private set; }

    /// <summary>Trames reçues perdues faute de place dans l'anneau entrant.</summary>
    public long Overflow => Volatile.Read(ref _overflow);

    /// <summary>États perdus ou limités par les conditions injectées.</summary>
    public long Lost { get; private set; }

    public long Decimated { get; private set; }

    /// <summary>Octets de trame envoyés (signature comprise, une fois par pair destinataire), par <see cref="WireKind"/> ; relevé des bancs.</summary>
    public long SentBytes(WireKind kind) => Volatile.Read(ref _sentByWireKind[(byte)kind]);

    /// <summary>Octets de trame envoyés pour les trames <see cref="WireKind.Payload"/> de ce <see cref="PayloadKind"/>.</summary>
    public long SentBytes(PayloadKind kind) => Volatile.Read(ref _sentByPayloadKind[(byte)kind]);

    /// <summary>Vrai : les conditions injectées sont suspendues (ni délai, ni perte, ni décimation) ; remise à zéro des bancs. Sans conditions, sans effet.</summary>
    public volatile bool Bypass;

    private void CountSent(ReadOnlySpan<byte> frame)
    {
        _sentByWireKind[frame[0]] += frame.Length;
        if (frame[0] == (byte)WireKind.Payload && frame.Length > OffsetBody) _sentByPayloadKind[frame[OffsetBody]] += frame.Length;
    }

    internal void CountOverflow() => Interlocked.Increment(ref _overflow);

    /// <summary>Fréquence des pas : à poser avant le premier <c>Post</c> quand des conditions sont injectées.</summary>
    public void UseRate(int hz)
    {
        if (hz < 1) throw new ArgumentOutOfRangeException(nameof(hz));
        _rateHz = hz;
        _stateInterval = _conditions is { StateRateHz: > 0 } c ? Math.Max(1, (long)Math.Round((double)hz / c.StateRateHz, MidpointRounding.AwayFromZero)) : 0;
        if (_conditions is { } cond && _random is { } random)
            for (int i = 0; i < random.Length; i++) random[i] = new DeterministicRandom(cond.Seed ^ unchecked(0x9E3779B97F4A7C15UL * (ulong)(1 + 2 * RandomStreamOf(i))));
    }

    /// <summary>Oublie le dernier pas livré de chaque voiture (remise à zéro de la course : les pas repartent plus bas).</summary>
    public void ResetOrdering() => Array.Fill(_lastDelivered, long.MinValue);

    /// <summary>Indice de l'aléa du pair <paramref name="slot"/> : son adresse pour le serveur.</summary>
    private protected abstract int RandomStreamOf(int slot);

    /// <summary>Indice de pair des clés pour ce <paramref name="participant"/> ; -1 s'il n'en a pas.</summary>
    private protected abstract int KeySlot(ParticipantId participant);

    /// <summary>Pairs destinataires de <paramref name="to"/> (masque de bits) ; -1 si la destination n'existe pas.</summary>
    private protected abstract int Targets(ParticipantId to);

    /// <summary>Masque de tous les pairs joignables.</summary>
    private protected abstract int AllPeers { get; }

    /// <summary>Le serveur écrit l'adresse du pair dans <c>Header.From</c> de tout ce qu'il reçoit.</summary>
    private protected abstract bool IsServer { get; }

    /// <summary>Appelé au début de chaque envoi et de chaque <c>Drain</c> : oublie les clés d'un pair parti.</summary>
    private protected virtual void RefreshPeers() { }

    private protected void ForgetKey(int slot) => _hasKey[slot] = false;

    public void UseKeys(ParticipantId participant, ReadOnlySpan<byte> token, ReadOnlySpan<byte> sessionKey)
    {
        int slot = KeySlot(participant);
        if (slot < 0) return;
        RefreshPeers();
        FrameSigner.DeriveKey(token, sessionKey, _keys[slot]);
        _hasKey[slot] = true;
        OnKeys(participant);
    }

    private protected virtual void OnKeys(ParticipantId participant) { }

    // ---- Envoi.
    public void Post(in CarDescriptionMessage message)
    {
        if (!WireCodec.TryEncode(in message, _frame, out int length)) { Dropped++; return; }
        Send(length, message.Header.To);
    }

    public void Post(in CarStateMessage message)
    {
        if (!WireCodec.TryEncode(in message, _frame, out int length)) { Dropped++; return; }
        Send(length, message.Header.To);
    }

    public void Post(in ContactMessage message)
    {
        if (!WireCodec.TryEncode(in message, _frame, out int length)) { Dropped++; return; }
        Send(length, message.Header.To);
    }

    /// <summary>Le mode réseau ne poste pas les créneaux de pool.</summary>
    public void Post(in TrackEffectsMessage message) { }

    public void Post(in RaceEventMessage message)
    {
        if (!WireCodec.TryEncode(in message, _frame, out int length)) { Dropped++; return; }
        Send(length, message.Header.To);
    }

    /// <summary>Le mode réseau ne poste pas les créneaux de pool.</summary>
    public void Post(in StandingsMessage message) { }

    public void Post(in ClockMessage message)
    {
        if (!WireCodec.TryEncode(in message, _frame, out int length)) { Dropped++; return; }
        Send(length, message.Header.To);
    }

    public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        if (!WireCodec.TryEncode(in message, payload, _frame, out int length)) { Dropped++; return; }
        Send(length, message.Header.To);
    }

    private static bool IsHandshake(byte payloadKind) => payloadKind is (byte)PayloadKind.JoinRequest or (byte)PayloadKind.JoinAccepted or (byte)PayloadKind.JoinRefused;

    // La poignée de main et les états ne sont pas signés ; tout le reste l'est une fois les clés connues.
    private static bool IsSigned(ReadOnlySpan<byte> frame) =>
        frame[0] != (byte)WireKind.CarState && !(frame[0] == (byte)WireKind.Payload && frame.Length > OffsetBody && IsHandshake(frame[OffsetBody]));

    private void Send(int length, ParticipantId to)
    {
        RefreshPeers();
        if (_conditions is not null && _rateHz == 0) throw new InvalidOperationException("UseRate doit précéder le premier Post quand des conditions sont injectées.");
        BinaryPrimitives.WriteUInt32LittleEndian(_frame.AsSpan(OffsetSequence), _sequence++);
        int mask = Targets(to);
        if (mask < 0) { Dropped++; return; }
        if (mask == 0) return;
        bool state = _frame[0] == (byte)WireKind.CarState;
        bool signed = IsSigned(_frame.AsSpan(0, length));
        if (_conditions is null && !signed && mask == AllPeers && IsServer)
        {
            if (!Outgoing.TryWrite(BroadcastTag, _frame.AsSpan(0, length))) Dropped++;
            else for (int peers = System.Numerics.BitOperations.PopCount((uint)mask); peers > 0; peers--) CountSent(_frame.AsSpan(0, length));
            return;
        }
        for (int slot = 0; mask != 0; slot++, mask >>= 1)
            if ((mask & 1) != 0) Enqueue(slot, length, state, signed);
    }

    private void Enqueue(int slot, int length, bool state, bool signed)
    {
        int total = length;
        if (signed && _hasKey[slot])
        {
            FrameSigner.Sign(_keys[slot], _frame.AsSpan(0, length), _frame.AsSpan(length, FrameSigner.SignatureBytes));
            total += FrameSigner.SignatureBytes;
        }
        ReadOnlySpan<byte> frame = _frame.AsSpan(0, total);
        if (_conditions is not { } c || Bypass)
        {
            if (!Outgoing.TryWrite((byte)slot, frame)) Dropped++;
            else CountSent(frame);
            return;
        }
        ref DeterministicRandom random = ref _random![slot];
        long departure;
        if (state)
        {
            long emit = BinaryPrimitives.ReadInt64LittleEndian(_frame.AsSpan(OffsetEmitStep));
            ref long last = ref _lastTransmitted![slot * 256 + _frame[OffsetBody]];
            if (_stateInterval > 0 && last != long.MinValue && emit - last < _stateInterval) { Decimated++; return; }
            last = emit;
            double u = random.NextDouble();
            if (random.NextDouble() < c.LossRate) { Lost++; return; }
            departure = Math.Max(_step + DelaySteps(c, u), _stateQueue!.LastDeparture);
            if (!_stateQueue.TryEnqueue(departure, (byte)slot, frame)) Dropped++;
            return;
        }
        departure = Math.Max(_step + DelaySteps(c, random.NextDouble()), _reliableQueue!.LastDeparture);
        if (!_reliableQueue.TryEnqueue(departure, (byte)slot, frame)) Dropped++;
    }

    private long DelaySteps(in NetworkConditions c, double u)
    {
        double delayMs = c.LatencyMs + c.JitterMs * (2 * u - 1);
        return Math.Max(0, (long)Math.Round(delayMs * _rateHz / 1000d, MidpointRounding.AwayFromZero));
    }

    private void Flush(long step)
    {
        Span<byte> frame = _frame;
        while (_reliableQueue!.TryDequeue(step, frame, out byte tag, out int length))
            if (!Outgoing.TryWrite(tag, frame[..length])) Dropped++;
            else CountSent(frame[..length]);
        while (_stateQueue!.TryDequeue(step, frame, out byte tag, out int length))
            if (!Outgoing.TryWrite(tag, frame[..length])) Dropped++;
            else CountSent(frame[..length]);
    }

    // ---- Réception.
    public int Drain(long step, IRaceMessageSink sink)
    {
        if (step != long.MaxValue) _step = step;
        RefreshPeers();
        if (_conditions is not null) Flush(step);
        _delivery.Target = sink;
        _delivery.Count = 0;
        while (Incoming.TryRead(_inFrame, out byte tag, out int length))
        {
            Span<byte> frame = _inFrame.AsSpan(0, length);
            if (length < OffsetBody) { Malformed++; continue; }
            int slot = IsServer ? tag : 0;
            if (slot >= _hasKey.Length) { Malformed++; continue; }
            if (_hasKey[slot] && IsSigned(frame))
            {
                int body = length - FrameSigner.SignatureBytes;
                if (body < OffsetBody || !FrameSigner.Verify(_keys[slot], frame[..body], frame[body..])) { BadSignature++; continue; }
                frame = frame[..body];
            }
            if (IsServer) frame[OffsetFrom] = (byte)(JoinPayloads.FirstAddress + slot);
            if (WireCodec.Decode(frame, step, _delivery) != WireResult.Ok) Malformed++;
        }
        _delivery.Target = null;
        return _delivery.Count;
    }

    private sealed class Delivery(UdpRaceEndpoint owner) : IRaceMessageSink
    {
        public IRaceMessageSink? Target;
        public int Count;

        public void OnCarDescription(in CarDescriptionMessage message) { Count++; Target?.OnCarDescription(in message); }

        public void OnCarState(in CarStateMessage message)
        {
            int order = (owner.IsServer ? message.Header.From.Value << 8 : 0) | message.Car.Value;
            if (message.Header.EmitStep <= owner._lastDelivered[order]) { owner.Stale++; return; }
            owner._lastDelivered[order] = message.Header.EmitStep;
            Count++;
            Target?.OnCarState(in message);
        }

        public void OnContact(in ContactMessage message) { Count++; Target?.OnContact(in message); }
        public void OnTrackEffects(in TrackEffectsMessage message) { Count++; Target?.OnTrackEffects(in message); }
        public void OnRaceEvent(in RaceEventMessage message) { Count++; Target?.OnRaceEvent(in message); }
        public void OnStandings(in StandingsMessage message) { Count++; Target?.OnStandings(in message); }
        public void OnClock(in ClockMessage message) { Count++; Target?.OnClock(in message); }
        public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload) { Count++; Target?.OnPayload(in message, payload); }
    }

    public abstract void Dispose();
}
