namespace RacingGame.Race.Protocol;

public sealed partial class SimulatedNetwork
{
    private sealed class Endpoint : IRaceConnection
    {
        private readonly SimulatedNetwork _owner;
        private readonly IParticipantClock _clock;
        private readonly Direction[] _incoming;
        private int _incomingCount;
        private readonly Direction[] _outgoing;
        private int _outgoingCount;
        private readonly bool _isServer;

        public Endpoint(SimulatedNetwork owner, ParticipantId local, IParticipantClock clock, bool isServer)
        {
            _owner = owner;
            Local = local;
            _clock = clock;
            _isServer = isServer;
            _incoming = new Direction[MaxClients];
            _outgoing = new Direction[MaxClients];
        }

        public ParticipantId Local { get; }
        public ParticipantId RandomStream { get; init; }
        public int LatencySteps => Math.Max(1, (int)Math.Round(_owner._conditions.LatencyMs * _owner._rateHz / 1000d, MidpointRounding.AwayFromZero));
        public long Misrouted { get; private set; }
        public long Dropped
        {
            get
            {
                long total = Misrouted;
                for (int i = 0; i < _outgoingCount; i++) total += _outgoing[i].Dropped;
                return total;
            }
        }

        public void ForgetOrdering() { for (int i = 0; i < _outgoingCount; i++) _outgoing[i].ForgetOrdering(); }

        /// <summary>Le client n'est plus joignable : ce qu'il a posté et qui est en vol est perdu, ce que le serveur lui envoie ensuite aussi.</summary>
        public void Close()
        {
            if (_isServer) return;
            for (int i = 0; i < _outgoingCount; i++) _outgoing[i].Closed = true;
            for (int i = 0; i < _incomingCount; i++) _incoming[i].Closed = true;
        }

        public void AddIncoming(Direction d) => _incoming[_incomingCount++] = d;

        public void AddOutgoing(Direction d, ParticipantId to)
        {
            _outgoing[_outgoingCount] = d;
            _outgoingTo[_outgoingCount++] = to;
        }

        private readonly ParticipantId[] _outgoingTo = new ParticipantId[MaxClients];

        private delegate void Sender<T>(Direction d, in T m, long send);

        public void Post(in CarDescriptionMessage message) => Send(in message, static (Direction d, in CarDescriptionMessage m, long s) => d.Post(in m, s), static (in CarDescriptionMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });
        public void Post(in CarStateMessage message) => Send(in message, static (Direction d, in CarStateMessage m, long s) => d.Post(in m, s), static (in CarStateMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });
        public void Post(in ContactMessage message) => Send(in message, static (Direction d, in ContactMessage m, long s) => d.Post(in m, s), static (in ContactMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });
        public void Post(in TrackEffectsMessage message) => Send(in message, static (Direction d, in TrackEffectsMessage m, long s) => d.Post(in m, s), static (in TrackEffectsMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });
        public void Post(in RaceEventMessage message) => Send(in message, static (Direction d, in RaceEventMessage m, long s) => d.Post(in m, s), static (in RaceEventMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });
        public void Post(in StandingsMessage message) => Send(in message, static (Direction d, in StandingsMessage m, long s) => d.Post(in m, s), static (in StandingsMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });

        public void Post(in ClockMessage message) => Send(in message, static (Direction d, in ClockMessage m, long s) => d.Post(in m, s), static (in ClockMessage m, ParticipantId from, ParticipantId to) => m with { Header = m.Header with { From = from, To = to } });

        public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload)
        {
            long send = _clock.NowMicros;
            if (!_isServer)
            {
                if (_outgoing[0].Closed) return;
                PayloadMessage stamped = message with { Header = message.Header with { From = Local } };
                _outgoing[0].Post(in stamped, payload, send);
                return;
            }
            ParticipantId to = message.Header.To;
            bool found = false;
            for (int i = 0; i < _outgoingCount; i++)
            {
                if (to != ParticipantId.Broadcast && to != _outgoingTo[i]) continue;
                found = true;
                if (_outgoing[i].Closed) continue;
                PayloadMessage copy = message with { Header = message.Header with { To = _outgoingTo[i] } };
                _outgoing[i].Post(in copy, payload, send);
            }
            if (!found) Misrouted++;
        }

        private delegate T Retarget<T>(in T m, ParticipantId from, ParticipantId to);

        private void Send<T>(in T message, Sender<T> post, Retarget<T> retarget) where T : struct, IRaceMessage
        {
            long send = _clock.NowMicros;
            if (!_isServer)
            {
                if (_outgoing[0].Closed) return;
                // Le transport écrit l'adresse de l'émetteur : un client ne choisit pas son From.
                T stamped = retarget(in message, Local, message.Header.To);
                post(_outgoing[0], in stamped, send);
                return;
            }
            ParticipantId to = message.Header.To;
            bool found = false;
            for (int i = 0; i < _outgoingCount; i++)
            {
                if (to != ParticipantId.Broadcast && to != _outgoingTo[i]) continue;
                found = true;
                if (_outgoing[i].Closed) continue;
                T copy = retarget(in message, message.Header.From, _outgoingTo[i]);
                post(_outgoing[i], in copy, send);
            }
            if (!found) Misrouted++;
        }

        public int Drain(long step, IRaceMessageSink sink)
        {
            long now = _clock.NowMicros;
            bool bypass = _owner.Bypass;
            int delivered = 0;
            while (true)
            {
                Direction? best = null;
                for (int i = 0; i < _incomingCount; i++)
                {
                    Direction d = _incoming[i];
                    if (!d.HasMessage || d.Closed) continue;
                    ref readonly Key head = ref d.Head;
                    if (!bypass && head.Deliver > now) continue;
                    if (best is null) { best = d; continue; }
                    ref readonly Key b = ref best.Head;
                    if (head.Deliver < b.Deliver || (head.Deliver == b.Deliver && head.Sequence < b.Sequence)) best = d;
                }
                if (best is null) return delivered;
                if (best.DeliverHead(sink)) delivered++;
            }
        }
    }
}
