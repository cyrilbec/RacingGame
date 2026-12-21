using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Poignée de main (contrat-participants.md, sections 1 et 2) : adresses, clé de partie, jeton, refus, usurpation.</summary>
public sealed class JoinTests
{
    private static readonly VehicleState Pose = new(Vector3.One, Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);

    // Connexion du serveur scriptée : des messages entrent avec l'adresse que le transport aurait écrite, ce que le serveur poste est relevé.
    private sealed class ScriptedServerLink : IRaceConnection
    {
        private readonly Queue<Action<IRaceMessageSink>> _inbox = new();
        public readonly List<(ParticipantId To, PayloadKind Kind, byte[] Bytes)> Payloads = [];
        public readonly List<ParticipantId> Broadcast = [];
        public ParticipantId Local => ParticipantId.Server;
        public int LatencySteps => 1;
        public long Dropped => 0;

        public void Join(byte address, byte[] key, byte[]? previous = null)
        {
            byte[] bytes = new byte[JoinPayloads.RequestBytes];
            JoinPayloads.WriteRequest(bytes, key, previous ?? new byte[JoinPayloads.TokenBytes]);
            _inbox.Enqueue(sink => sink.OnPayload(new PayloadMessage(new MessageHeader(new ParticipantId(address), ParticipantId.Server, 0, 0, 0), PayloadKind.JoinRequest, 0, bytes.Length), bytes));
        }

        public void State(byte address, byte car, long step) =>
            _inbox.Enqueue(sink => sink.OnCarState(new CarStateMessage(new MessageHeader(new ParticipantId(address), ParticipantId.Server, step, 0, 0), new ParticipantId(car), Pose, default, default, 0)));

        public void Describe(byte address, byte car) =>
            _inbox.Enqueue(sink => sink.OnCarDescription(new CarDescriptionMessage(new MessageHeader(new ParticipantId(address), ParticipantId.Server, 0, 0, 0), new ParticipantId(car), default)));

        public void Post(in CarDescriptionMessage message) => Broadcast.Add(message.Header.From);
        public void Post(in CarStateMessage message) => Broadcast.Add(message.Header.From);
        public void Post(in ContactMessage message) { }
        public void Post(in TrackEffectsMessage message) { }
        public readonly List<(RaceEventKind Kind, int Subject, int Value)> Events = [];
        public void Post(in RaceEventMessage message) => Events.Add((message.Kind, message.Subject.Value, message.Value));
        public void Post(in StandingsMessage message) { }
        public void Post(in ClockMessage message) { }
        public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload) => Payloads.Add((message.Header.To, message.Kind, payload.ToArray()));

        public int Drain(long step, IRaceMessageSink sink)
        {
            int count = 0;
            while (_inbox.Count > 0) { _inbox.Dequeue()(sink); count++; }
            return count;
        }
    }

    private static (RaceServer Server, ScriptedServerLink Link) NewServer()
    {
        ScriptedServerLink link = new();
        RaceServer server = new(link, null, new RaceDirector());
        server.UseSessionSecrets(new SeededSessionSecrets(7));
        return (server, link);
    }

    private static JoinRefusal Refusal(ScriptedServerLink link, byte address)
    {
        (ParticipantId To, PayloadKind Kind, byte[] Bytes) reply = link.Payloads.Last(p => p.To.Value == address);
        Assert.Equal(PayloadKind.JoinRefused, reply.Kind);
        return (JoinRefusal)reply.Bytes[0];
    }

    [Fact(DisplayName = "poignée de main : une clé de partie fausse est refusée (BadKey)")]
    public void WrongKeyIsRefused()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            byte[] wrong = server.SessionKey.ToArray();
            wrong[3] ^= 1;
            link.Join(128, wrong);
            server.AdvanceStep(1);
            Assert.Equal(JoinRefusal.BadKey, Refusal(link, 128));
            Assert.Equal(-1, server.ParticipantAt(new ParticipantId(128)));
        }
    }

    [Fact(DisplayName = "poignée de main : le 33e participant est refusé (Full), les 32 premiers ont des identifiants distincts")]
    public void ThirtyThirdIsFull()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            for (int i = 0; i < ParticipantId.MaxParticipants + 1; i++) link.Join((byte)(128 + i), server.SessionKey.ToArray());
            server.AdvanceStep(1);
            HashSet<int> ids = [];
            for (int i = 0; i < ParticipantId.MaxParticipants; i++) ids.Add(server.ParticipantAt(new ParticipantId((byte)(128 + i))));
            Assert.Equal(ParticipantId.MaxParticipants, ids.Count);
            Assert.Equal(JoinRefusal.Full, Refusal(link, (byte)(128 + ParticipantId.MaxParticipants)));
        }
    }

    [Fact(DisplayName = "poignée de main : un état avant l'acceptation est ignoré")]
    public void StateBeforeAcceptanceIsIgnored()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            link.Describe(128, 0);
            link.State(128, 0, 3);
            server.AdvanceStep(1);
            Assert.Equal(2, server.Unauthenticated);
            Assert.Equal(-1, server.LastPlayerStep);
            Assert.Empty(link.Broadcast);
        }
    }

    [Fact(DisplayName = "poignée de main : l'état d'un client A qui prétend être B est ignoré (Spoofed)")]
    public void SpoofedStateIsIgnored()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            link.Join(128, server.SessionKey.ToArray());
            link.Join(129, server.SessionKey.ToArray());
            server.AdvanceStep(1);
            Assert.Equal(0, server.ParticipantAt(new ParticipantId(128)));
            Assert.Equal(1, server.ParticipantAt(new ParticipantId(129)));
            link.Describe(128, 0);
            link.State(128, 1, 5);
            link.State(128, 0, 6);
            server.AdvanceStep(2);
            Assert.Equal(1, server.Spoofed);
            Assert.Equal(6, server.LastPlayerStep);
            Assert.All(link.Broadcast, from => Assert.Equal(0, from.Value));
        }
    }

    [Fact(DisplayName = "poignée de main : un jeton inconnu est refusé (BadToken), le jeton rendu reprend le même participant")]
    public void UnknownTokenIsRefused()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            link.Join(128, server.SessionKey.ToArray());
            server.AdvanceStep(1);
            (ParticipantId To, PayloadKind Kind, byte[] Bytes) accepted = link.Payloads.Single(p => p.Kind == PayloadKind.JoinAccepted);
            byte[] token = accepted.Bytes[1..(1 + JoinPayloads.TokenBytes)];
            byte[] unknown = (byte[])token.Clone();
            unknown[0] ^= 0x55;
            link.Join(130, server.SessionKey.ToArray(), unknown);
            link.Join(131, server.SessionKey.ToArray(), token);
            server.AdvanceStep(2);
            Assert.Equal(JoinRefusal.BadToken, Refusal(link, 130));
            Assert.Equal(0, server.ParticipantAt(new ParticipantId(131)));
            Assert.Equal(-1, server.ParticipantAt(new ParticipantId(128)));
        }
    }

    [Fact(DisplayName = "reconnexion : le jeton d'un participant encore lié délie l'ancienne connexion, qui n'est plus écoutée")]
    public void TokenOfBoundParticipantUnbindsOldConnection()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            link.Join(128, server.SessionKey.ToArray());
            server.AdvanceStep(1);
            byte[] token = link.Payloads.Single(p => p.Kind == PayloadKind.JoinAccepted).Bytes[1..(1 + JoinPayloads.TokenBytes)];
            link.Join(131, server.SessionKey.ToArray(), token);
            server.AdvanceStep(2);
            Assert.Equal(0, server.ParticipantAt(new ParticipantId(131)));
            Assert.Equal(-1, server.ParticipantAt(new ParticipantId(128)));
            Assert.Equal(131, server.AddressOf(new ParticipantId(0)));
            (ParticipantId To, PayloadKind Kind, byte[] Bytes) resumed = link.Payloads.Last(p => p.To.Value == 131);
            Assert.Equal(PayloadKind.JoinAccepted, resumed.Kind);
            Assert.Equal(1, resumed.Bytes[1 + JoinPayloads.TokenBytes + 9]);
            long before = server.Unauthenticated;
            link.State(128, 0, 5);
            server.AdvanceStep(3);
            Assert.Equal(before + 1, server.Unauthenticated);
            Assert.Equal(-1, server.LastPlayerStep);
        }
    }

    [Fact(DisplayName = "déconnexion : 3 s de silence donnent Left, la connexion est déliée, le jeton reprend la même place")]
    public void SilenceOfThreeSecondsLeaves()
    {
        (RaceServer server, ScriptedServerLink link) = NewServer();
        using (server)
        {
            server.UseRate(1000);
            link.Join(128, server.SessionKey.ToArray());
            server.AdvanceStep(1);
            byte[] token = link.Payloads.Single(p => p.Kind == PayloadKind.JoinAccepted).Bytes[1..(1 + JoinPayloads.TokenBytes)];
            for (long step = 2; step <= 3001; step++) server.AdvanceStep(step);
            Assert.False(server.HasLeft(new ParticipantId(0)));
            Assert.DoesNotContain(link.Events, e => e.Kind == RaceEventKind.Left);
            server.AdvanceStep(3002);
            Assert.True(server.HasLeft(new ParticipantId(0)));
            Assert.Single(link.Events, e => e.Kind == RaceEventKind.Left && e.Subject == 0 && e.Value == 0);
            Assert.Equal(-1, server.ParticipantAt(new ParticipantId(128)));
            link.Join(130, server.SessionKey.ToArray(), token);
            server.AdvanceStep(3003);
            Assert.False(server.HasLeft(new ParticipantId(0)));
            Assert.Equal(0, server.ParticipantAt(new ParticipantId(130)));
            for (long step = 3004; step <= 4000; step++) server.AdvanceStep(step);
            Assert.Single(link.Events, e => e.Kind == RaceEventKind.Left);
        }
    }

    [Fact(DisplayName = "transport : le From d'un client est écrit par le transport, pas par l'émetteur")]
    public void TransportWritesFrom()
    {
        SimulatedNetwork network = new(NetworkConditions.None, 1000);
        ManualClock serverClock = new(), clock = new();
        IRaceConnection server = network.Server(serverClock);
        IRaceConnection client = network.Connect(JoinPayloads.Address(2), clock);
        client.Post(new CarStateMessage(new MessageHeader(new ParticipantId(9), ParticipantId.Server, 1, 0, 0), new ParticipantId(9), Pose, default, default, 0));
        clock.NowMicros = serverClock.NowMicros = 5000;
        List<byte> seen = [];
        server.Drain(5, new FromTap(seen));
        Assert.Equal([(byte)130], seen);
    }

    private sealed class FromTap(List<byte> seen) : IRaceMessageSink
    {
        public void OnCarDescription(in CarDescriptionMessage message) { }
        public void OnCarState(in CarStateMessage message) => seen.Add(message.Header.From.Value);
        public void OnContact(in ContactMessage message) { }
        public void OnTrackEffects(in TrackEffectsMessage message) { }
        public void OnRaceEvent(in RaceEventMessage message) { }
    }

    [Fact(DisplayName = "poignée de main : RemoteRaceClient retient ses messages jusqu'à l'acceptation, avec un vrai transport")]
    public void RemoteClientHoldsUntilAccepted()
    {
        SimulatedNetwork network = new(NetworkConditions.None, 1000);
        ManualClock serverClock = new(), clock = new();
        IRaceConnection serverLink = network.Server(serverClock);
        using RaceServer server = new(serverLink, null, new RaceDirector());
        server.UseSessionSecrets(new SeededSessionSecrets(11));
        RemoteRaceClient client = new(network.Connect(JoinPayloads.Address(0), clock), RaceServer.HumanId(0, 0), server.SessionKey);
        client.Post(new CarStateMessage(new MessageHeader(client.Local, ParticipantId.Server, 1, 0, 0), client.Local, Pose, default, default, 0));
        Assert.Equal(1, client.Held);
        client.Begin();
        serverClock.NowMicros = 1000;
        server.AdvanceStep(1);
        clock.NowMicros = 2000;
        client.Drain(2, new FromTap([]));
        Assert.Equal(JoinState.Accepted, client.State);
        Assert.Equal(0, client.Participant.Value);
        Assert.False(client.Token.IndexOfAnyExcept((byte)0) < 0);
    }
}
