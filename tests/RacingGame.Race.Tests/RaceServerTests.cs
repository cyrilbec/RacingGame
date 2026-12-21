using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Race.Tests;

public sealed class RaceServerTests
{
    [Fact(DisplayName = "serveur local : sans IA il avance, vide la file du joueur et annonce le départ")]
    public void ServerWithoutAi_DrainsPlayerAndStarts()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        using RaceServer server = new(link.Server, null, new RaceDirector());
        IRaceConnection client = link.Client(ParticipantId.Local);
        Assert.Null(server.World);

        VehicleState state = new(new Vector3(1f, 2f, 3f), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);
        client.Post(new CarStateMessage(new MessageHeader(client.Local, ParticipantId.Server, 4, 0, 0), client.Local, state, default, default, 0));
        server.AdvanceStep(4);
        Assert.Equal(-1, server.LastPlayerStep);
        server.AdvanceStep(5);
        Assert.Equal(4, server.LastPlayerStep);
        Assert.True(server.Director.Started);
        Assert.Equal(0, link.Server.Dropped);
    }

    [Fact(DisplayName = "voitures distantes : l'état reçu est publié sans prédiction, dans l'ordre des emplacements")]
    public void RemoteCarSet_PublishesReceivedStates()
    {
        RemoteCarSet set = new(new SimulationRate(1000));
        OpponentState sent = new(new Vector3(5f, 6f, 7f), Quaternion.Identity, new Vector3(10f, 0f, 0f), Vector4.One, Vector4.Zero, Vector4.Zero);
        MessageHeader header = new(new ParticipantId(2), ParticipantId.Broadcast, 3, 4, 1);
        CarStateMessage message = RaceStateCodec.ToMessage(in sent, in header, new ParticipantId(2));
        set.OnCarState(in message);
        Assert.Equal(2, set.Count);
        Assert.False(set.IsPresent(0));
        Span<OpponentState> published = new OpponentState[2];
        set.Fill(published);
        Assert.True(published[1].SameAs(in sent));
    }

    [Fact(DisplayName = "serveur : identifiants humains, 0 puis le plus petit libre au-dessus des IA")]
    public void HumanIds()
    {
        Assert.Equal(new ParticipantId(0), RaceServer.HumanId(0, 4));
        Assert.Equal(new ParticipantId(5), RaceServer.HumanId(1, 4));
        Assert.Equal(new ParticipantId(6), RaceServer.HumanId(2, 4));
        Assert.Equal(new ParticipantId(1), RaceServer.HumanId(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RaceServer.HumanId(1, 31));
    }

    [Fact(DisplayName = "voitures distantes : les créneaux suivent l'identifiant croissant, hors le client lui-même")]
    public void RemoteCarSet_SlotsSkipTheLocalCar()
    {
        RemoteCarSet set = new(new SimulationRate(1000), new ParticipantId(5));
        Assert.Equal(0, set.SlotOf(new ParticipantId(0)));
        Assert.Equal(3, set.SlotOf(new ParticipantId(3)));
        Assert.Equal(-1, set.SlotOf(new ParticipantId(5)));
        Assert.Equal(5, set.SlotOf(new ParticipantId(6)));
        Assert.Equal(-1, set.SlotOf(ParticipantId.Server));
        Assert.Equal(new ParticipantId(6), set.IdOf(5));
        VehicleState state = new(new Vector3(1f, 2f, 3f), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);
        MessageHeader header = new(new ParticipantId(5), ParticipantId.Broadcast, 1, 1, 1);
        CarStateMessage own = new(header, new ParticipantId(5), state, default, default, 0);
        set.OnCarState(in own);
        Assert.Equal(0, set.Count);
        CarStateMessage other = own with { Car = new ParticipantId(6) };
        set.OnCarState(in other);
        Assert.Equal(6, set.Count);
    }

    private sealed class Tap : IRaceMessageSink
    {
        public readonly List<(string Kind, ParticipantId Car, long Emit)> Seen = [];
        public void OnCarDescription(in CarDescriptionMessage m) => Seen.Add(("desc", m.Car, m.Header.EmitStep));
        public void OnCarState(in CarStateMessage m) => Seen.Add(("state", m.Car, m.Header.EmitStep));
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) => Seen.Add(("event:" + m.Kind, m.Subject, m.Header.EmitStep));
    }

    [Fact(DisplayName = "serveur : la description et l'état d'un humain sont relayés en Broadcast, le pas d'émission conservé")]
    public void ServerRelaysHumans()
    {
        SimulatedNetwork network = new(new NetworkConditions(1, 0, 0, 0, 1), 1000);
        ManualClock serverClock = new(), clockA = new(), clockB = new();
        IRaceConnection serverLink = network.Server(serverClock);
        IRaceConnection a = network.Connect(RaceServer.HumanId(0, 0), clockA), b = network.Connect(RaceServer.HumanId(1, 0), clockB);
        using RaceServer server = new(serverLink, null, new RaceDirector());
        VehicleState state = new(Vector3.One, Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);

        // Un état avant la présentation n'est pas relayé.
        a.Post(new CarStateMessage(new MessageHeader(a.Local, ParticipantId.Server, 7, 0, 0), a.Local, state, default, default, 0));
        a.Post(new CarDescriptionMessage(new MessageHeader(a.Local, ParticipantId.Server, 0, 0, 0), a.Local, default));
        a.Post(new CarStateMessage(new MessageHeader(a.Local, ParticipantId.Server, 8, 0, 0), a.Local, state, default, default, 0));
        serverClock.NowMicros = 1000;
        server.AdvanceStep(1);
        Assert.True(server.Director.Started);
        Assert.Equal(1, server.Director.ParticipantCount);
        clockA.NowMicros = clockB.NowMicros = 2000;
        Tap seenByB = new(), seenByA = new();
        b.Drain(2, seenByB);
        a.Drain(2, seenByA);
        Assert.Contains(("desc", a.Local, 0L), seenByB.Seen);
        Assert.DoesNotContain(seenByB.Seen, m => m.Kind == "state" && m.Emit == 7);
        Assert.Contains(("state", a.Local, 8L), seenByB.Seen);
        Assert.Contains(("state", a.Local, 8L), seenByA.Seen);
        Assert.Contains(("event:Joined", a.Local, 1L), seenByB.Seen);
        Assert.Equal(0, serverLink.Dropped + a.Dropped + b.Dropped);
    }

    private sealed class PongTap : IRaceMessageSink
    {
        public long ServerStep = -1;
        public void OnCarDescription(in CarDescriptionMessage message) { }
        public void OnCarState(in CarStateMessage message) { }
        public void OnContact(in ContactMessage message) { }
        public void OnTrackEffects(in TrackEffectsMessage message) { }
        public void OnRaceEvent(in RaceEventMessage message) { }
        public void OnClock(in ClockMessage message) { if (message.Kind == ClockKind.Pong) ServerStep = message.ServerStep; }
    }

    [Fact(DisplayName = "serveur : Reset remet le pas à 0 (le pas suivant repart de zéro)")]
    public void Reset_ResetsStepToZero()
    {
        SimulatedNetwork network = new(new NetworkConditions(1, 0, 0, 0, 1), 1000);
        ManualClock serverClock = new(), clockA = new();
        using RaceServer server = new(network.Server(serverClock), null, new RaceDirector());
        IRaceConnection a = network.Connect(RaceServer.HumanId(0, 0), clockA);
        server.AdvanceStep(500);
        server.Reset(0);
        server.OnClock(new ClockMessage(new MessageHeader(a.Local, ParticipantId.Server, 0, 0, 0), ClockKind.Ping, 0, 0));
        serverClock.NowMicros = clockA.NowMicros = 5000;
        PongTap tap = new();
        a.Drain(5, tap);
        Assert.Equal(0, tap.ServerStep);
    }
}
