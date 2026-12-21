using System.Net;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Udp;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 140, prompt 02 (contrat-udp.md, sections 2 à 4) : transport UDP sur 127.0.0.1, port éphémère.</summary>
[Collection("Allocations")]
public sealed class UdpTransportTests
{
    private const int WaitMs = 5000;

    private sealed class Collector : IRaceMessageSink
    {
        public readonly List<CarDescriptionMessage> Descriptions = [];
        public readonly List<CarStateMessage> States = [];
        public readonly List<ContactMessage> Contacts = [];
        public readonly List<RaceEventMessage> Events = [];
        public readonly List<ClockMessage> Clocks = [];
        public readonly List<(PayloadMessage Message, byte[] Bytes)> Payloads = [];
        public void OnCarDescription(in CarDescriptionMessage m) => Descriptions.Add(m);
        public void OnCarState(in CarStateMessage m) => States.Add(m);
        public void OnContact(in ContactMessage m) => Contacts.Add(m);
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) => Events.Add(m);
        public void OnClock(in ClockMessage m) => Clocks.Add(m);
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) => Payloads.Add((m, payload.ToArray()));
        public int Total => Descriptions.Count + States.Count + Contacts.Count + Events.Count + Clocks.Count + Payloads.Count;
    }

    private static UdpRaceHost NewHost(int maxPeers = 8) => new(IPAddress.Loopback, 0, maxPeers);

    private static UdpRaceClient NewClient(UdpRaceHost host)
    {
        UdpRaceClient client = new("127.0.0.1", host.Port);
        Assert.True(client.WaitConnected(WaitMs));
        return client;
    }

    private static bool Receive(UdpRaceEndpoint endpoint, Collector sink, Func<bool> done, ref long step)
    {
        long local = step;
        bool ok = UdpPump.WaitUntil(() => { endpoint.Drain(local++, sink); return done(); }, WaitMs);
        step = local;
        return ok;
    }

    private static MessageHeader Header(ParticipantId to, long emit = 1000) => new(ParticipantId.Local, to, emit, 0, 0);

    private static CarStateMessage State(ParticipantId to, byte car, long emit) => new(
        Header(to, emit), new ParticipantId(car),
        new VehicleState(new Vector3(1.5f, -2.25f, 3f), new Quaternion(0.1f, -0.2f, 0.3f, 0.9f), new Vector3(10, 0, 1), new Vector3(0, 0.1f, 0), 7123.5f, 3),
        new CarControls(0.25f, 0.5f, 0f, -0.125f), default, 7u, 0);

    private static CarDescriptionMessage Description(ParticipantId to)
    {
        CarCollisionSphere[] spheres = [new(new Vector3(1, 0.5f, 0.25f), 0.3f, 0.4f, 0.1f), new(new Vector3(-1, 0.5f, 0.25f), 0.31f, 0.4f, 0.1f)];
        BodyResponseData response = new(new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(7, 8, 9), new Vector3(10, 11, 12), new Vector3(13, 14, 15), new Vector3(16, 17, 18));
        return new CarDescriptionMessage(Header(to), new ParticipantId(4), new CarDescription(spheres, in response, 2.5f, new Vector3(0.1f, 0f, -0.2f)));
    }

    private static readonly byte[] PayloadBytes = Enumerable.Range(0, 3000).Select(i => (byte)(i * 7)).ToArray();

    private static void PostAll(IRaceConnection from, ParticipantId to)
    {
        from.Post(Description(to));
        from.Post(State(to, 3, 1000));
        from.Post(new ContactMessage(Header(to), new ParticipantId(1), new ParticipantId(2), 900, 5, new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(7, 8, 9)));
        from.Post(new RaceEventMessage(Header(to), RaceEventKind.LapCompleted, new ParticipantId(2), 4));
        from.Post(new ClockMessage(Header(to), ClockKind.Ping, 77, 0));
        from.Post(new PayloadMessage(Header(to), PayloadKind.TrackCells, 1000, PayloadBytes.Length), PayloadBytes);
    }

    // Les trames du canal fiable, des états et de l'horloge (trois canaux) peuvent sortir de la pompe à des Drain voisins : le pas posé par le receveur est entre le premier et le dernier Drain.
    private static void AssertAll(Collector sink, ParticipantId expectedFrom, ParticipantId to, long firstStep, long lastStep)
    {
        Assert.Single(sink.Descriptions);
        Assert.Single(sink.States);
        Assert.Single(sink.Contacts);
        Assert.Single(sink.Events);
        Assert.Single(sink.Clocks);
        Assert.Single(sink.Payloads);
        Assert.Equal(2, sink.Descriptions[0].Description.SphereCount);
        Assert.Equal(new Vector3(1.5f, -2.25f, 3f), sink.States[0].State.PositionMeters);
        Assert.Equal(7123.5f, sink.States[0].State.EngineRpm);
        Assert.Equal(new Vector3(1, 2, 3), sink.Contacts[0].LinearImpulseNs);
        Assert.Equal(RaceEventKind.LapCompleted, sink.Events[0].Kind);
        Assert.Equal(77, sink.Clocks[0].ClientStep);
        Assert.Equal(PayloadBytes, sink.Payloads[0].Bytes);
        Assert.Equal(PayloadKind.TrackCells, sink.Payloads[0].Message.Kind);
        Assert.All(new[] { sink.Descriptions[0].Header, sink.States[0].Header, sink.Contacts[0].Header, sink.Events[0].Header, sink.Clocks[0].Header, sink.Payloads[0].Message.Header },
            h => { Assert.Equal(expectedFrom, h.From); Assert.Equal(to, h.To); Assert.InRange(h.DeliverAtStep, firstStep, lastStep); });
    }

    [Fact(DisplayName = "udp : un client se connecte, le serveur lui attribue l'adresse 128 puis 129")]
    public void ClientsGetAddresses()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient first = NewClient(host);
        using UdpRaceClient second = NewClient(host);
        Assert.True(host.WaitForPeers(2, WaitMs));
        Assert.Equal(UdpClientState.Connected, first.State);
        Assert.Equal(ParticipantId.Local, first.Local);
        Assert.Equal(ParticipantId.Server, host.Local);
        Assert.Equal(0, host.LatencySteps);
        Assert.True(host.IsConnected(new ParticipantId(128)));
        Assert.True(host.IsConnected(new ParticipantId(129)));
        Assert.False(host.IsConnected(new ParticipantId(130)));

        Collector atHost = new();
        long step = 0;
        first.Post(new ClockMessage(Header(ParticipantId.Server), ClockKind.Ping, 1, 0));
        Assert.True(Receive(host, atHost, () => atHost.Clocks.Count == 1, ref step));
        second.Post(new ClockMessage(Header(ParticipantId.Server), ClockKind.Ping, 2, 0));
        Assert.True(Receive(host, atHost, () => atHost.Clocks.Count == 2, ref step));
        Assert.Equal([128, 129], atHost.Clocks.Select(c => (int)c.Header.From.Value).ToArray());
    }

    [Fact(DisplayName = "udp : chaque type de message fait l'aller-retour, du client au serveur et du serveur au client")]
    public void EveryMessageRoundTrips()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient client = NewClient(host);
        Assert.True(host.WaitForPeers(1, WaitMs));
        Collector atHost = new(), atClient = new();
        long hostStep = 40, clientStep = 90, hostFirst = hostStep, clientFirst = clientStep;

        PostAll(client, ParticipantId.Server);
        Assert.True(Receive(host, atHost, () => atHost.Total == 6, ref hostStep));
        AssertAll(atHost, new ParticipantId(128), ParticipantId.Server, hostFirst, hostStep - 1);

        PostAll(host, new ParticipantId(128));
        Assert.True(Receive(client, atClient, () => atClient.Total == 6, ref clientStep));
        AssertAll(atClient, ParticipantId.Local, new ParticipantId(128), clientFirst, clientStep - 1);
        Assert.Equal(0, host.Dropped + client.Dropped);
        Assert.Equal(0, host.Malformed + client.Malformed);
    }

    [Fact(DisplayName = "udp : une diffusion du serveur arrive à deux clients, un message adressé à un seul n'arrive qu'à lui")]
    public void BroadcastReachesBothClients()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient a = NewClient(host);
        using UdpRaceClient b = NewClient(host);
        Assert.True(host.WaitForPeers(2, WaitMs));
        Collector atA = new(), atB = new();
        long stepA = 0, stepB = 0;

        host.Post(new RaceEventMessage(Header(ParticipantId.Broadcast), RaceEventKind.Started, ParticipantId.Server, 0));
        host.Post(State(ParticipantId.Broadcast, 5, 2000));
        host.Post(new RaceEventMessage(Header(new ParticipantId(129)), RaceEventKind.Joined, new ParticipantId(2), 1));
        Assert.True(Receive(a, atA, () => atA.Events.Count >= 1 && atA.States.Count >= 1, ref stepA));
        Assert.True(Receive(b, atB, () => atB.Events.Count >= 2 && atB.States.Count >= 1, ref stepB));
        Assert.Single(atA.Events);
        Assert.Equal(2, atB.Events.Count);
        Assert.Equal(RaceEventKind.Joined, atB.Events[1].Kind);
        Assert.Equal(0, host.Dropped);

        host.Post(new RaceEventMessage(Header(new ParticipantId(40)), RaceEventKind.Started, ParticipantId.Server, 0));
        Assert.Equal(1, host.Dropped);
    }

    [Fact(DisplayName = "udp : le neuvième client est refusé, les huit premiers gardent leurs adresses")]
    public void NinthClientIsRefused()
    {
        using UdpRaceHost host = NewHost();
        List<UdpRaceClient> clients = [];
        try
        {
            for (int i = 0; i < 8; i++) clients.Add(NewClient(host));
            Assert.True(host.WaitForPeers(8, WaitMs));
            using UdpRaceClient ninth = new("127.0.0.1", host.Port);
            Assert.True(UdpPump.WaitUntil(() => ninth.State != UdpClientState.Connecting, WaitMs));
            Assert.Equal(UdpClientState.Disconnected, ninth.State);
            Assert.Equal(8, host.PeerCount);
        }
        finally
        {
            foreach (UdpRaceClient client in clients) client.Dispose();
        }
    }

    [Fact(DisplayName = "udp : un état plus ancien que le dernier livré pour la même voiture est ignoré")]
    public void OlderStateIsIgnored()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient client = NewClient(host);
        Assert.True(host.WaitForPeers(1, WaitMs));
        Collector atHost = new();
        long step = 0;

        client.Post(State(ParticipantId.Server, 3, 500));
        Assert.True(Receive(host, atHost, () => atHost.States.Count == 1, ref step));
        client.Post(State(ParticipantId.Server, 3, 400));
        Assert.True(Receive(host, atHost, () => host.Stale == 1, ref step));
        client.Post(State(ParticipantId.Server, 4, 100));
        client.Post(State(ParticipantId.Server, 3, 600));
        Assert.True(Receive(host, atHost, () => atHost.States.Count == 3, ref step));
        Assert.Equal(1, host.Stale);
        Assert.Equal([500L, 100L, 600L], atHost.States.Select(s => s.Header.EmitStep).ToArray());
    }

    [Fact(DisplayName = "udp : un état qui revendique la voiture d'un autre pair ne rend pas ses états périmés (revue 140)")]
    public void ForgedStateDoesNotMuteAnotherPeer()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient honest = NewClient(host);
        using UdpRaceClient forger = NewClient(host);
        Assert.True(host.WaitForPeers(2, WaitMs));
        Collector atHost = new();
        long step = 0;

        // Les états ne sont pas signés : n'importe quel pair connecté peut en poster un au nom de la voiture 5, avec un pas d'émission énorme.
        forger.Post(State(ParticipantId.Server, 5, 1_000_000_000));
        Assert.True(Receive(host, atHost, () => atHost.States.Count == 1, ref step));
        honest.Post(State(ParticipantId.Server, 5, 20));
        honest.Post(State(ParticipantId.Server, 5, 30));
        Assert.True(Receive(host, atHost, () => atHost.States.Count == 3, ref step));
        Assert.Equal(0, host.Stale);
        Assert.Equal([20L, 30L], atHost.States.Skip(1).Select(x => x.Header.EmitStep).ToArray());
    }

    private static (byte[] Token, byte[] SessionKey) Keys(byte seed) =>
        (Enumerable.Range(0, 16).Select(i => (byte)(i + seed)).ToArray(), Enumerable.Repeat((byte)0xFF, 16).ToArray());

    [Fact(DisplayName = "udp : les trames fiables sont signées ; une trame signée d'une autre clé est ignorée (BadSignature)")]
    public void ForgedFrameIsIgnored()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient good = NewClient(host);
        using UdpRaceClient forger = NewClient(host);
        Assert.True(host.WaitForPeers(2, WaitMs));
        (byte[] token, byte[] session) = Keys(0);
        (byte[] otherToken, _) = Keys(9);
        host.UseKeys(new ParticipantId(128), token, session);
        host.UseKeys(new ParticipantId(129), token, session);
        good.UseKeys(new ParticipantId(0), token, session);
        forger.UseKeys(new ParticipantId(1), otherToken, session);
        Assert.Equal(new ParticipantId(0), good.Local);

        Collector atHost = new(), atGood = new();
        long step = 0, goodStep = 0;
        forger.Post(new RaceEventMessage(Header(ParticipantId.Server), RaceEventKind.Warning, new ParticipantId(1), 1));
        good.Post(new RaceEventMessage(Header(ParticipantId.Server), RaceEventKind.Warning, new ParticipantId(0), 2));
        forger.Post(State(ParticipantId.Server, 1, 10));
        Assert.True(Receive(host, atHost, () => atHost.Events.Count == 1 && atHost.States.Count == 1, ref step));
        Assert.True(UdpPump.WaitUntil(() => { host.Drain(step++, atHost); return host.BadSignature == 1; }, WaitMs));
        Assert.Equal(2, atHost.Events[0].Value);
        Assert.Equal(new ParticipantId(128), atHost.Events[0].Header.From);
        Assert.Equal(1, host.BadSignature);

        host.Post(new RaceEventMessage(Header(new ParticipantId(128)), RaceEventKind.Warning, new ParticipantId(0), 3));
        Assert.True(Receive(good, atGood, () => atGood.Events.Count == 1, ref goodStep));
        Assert.Equal(3, atGood.Events[0].Value);
        Assert.Equal(0, good.BadSignature);
    }

    [Fact(DisplayName = "udp : la déconnexion d'un client libère son adresse, la suivante est reprise par le client suivant")]
    public void DisconnectFreesAddress()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient stays = NewClient(host);
        UdpRaceClient leaves = NewClient(host);
        Assert.True(host.WaitForPeers(2, WaitMs));
        Assert.True(host.IsConnected(new ParticipantId(129)));
        leaves.Dispose();
        Assert.True(UdpPump.WaitUntil(() => !host.IsConnected(new ParticipantId(129)), WaitMs));
        Assert.True(host.IsConnected(new ParticipantId(128)));

        using UdpRaceClient newcomer = NewClient(host);
        Assert.True(host.WaitForPeers(2, WaitMs));
        Collector atHost = new();
        long step = 0;
        newcomer.Post(new ClockMessage(Header(ParticipantId.Server), ClockKind.Ping, 9, 0));
        Assert.True(Receive(host, atHost, () => atHost.Clocks.Count == 1, ref step));
        Assert.Equal(new ParticipantId(129), atHost.Clocks[0].Header.From);
    }

    [Fact(DisplayName = "udp : 0 octet alloué sur le thread appelant Post et Drain après 1 s (états et messages signés)")]
    public void StepThreadDoesNotAllocate()
    {
        using UdpRaceHost host = NewHost();
        using UdpRaceClient client = NewClient(host);
        Assert.True(host.WaitForPeers(1, WaitMs));
        (byte[] token, byte[] session) = Keys(0);
        host.UseKeys(new ParticipantId(128), token, session);
        client.UseKeys(new ParticipantId(0), token, session);
        NullSink sink = new();
        long step = 0;
        RaceEventMessage eventMessage = new(Header(new ParticipantId(128)), RaceEventKind.LapCompleted, new ParticipantId(2), 4);
        RaceEventMessage eventToServer = eventMessage with { Header = Header(ParticipantId.Server) };
        CarStateMessage toClient = State(new ParticipantId(128), 3, 0), toServer = State(ParticipantId.Server, 3, 0);

        void Round()
        {
            step++;
            host.Post(toClient with { Header = toClient.Header with { EmitStep = step } });
            client.Post(toServer with { Header = toServer.Header with { EmitStep = step } });
            if (step % 8 == 0) { host.Post(eventMessage); client.Post(eventToServer); }
            host.Drain(step, sink);
            client.Drain(step, sink);
        }

        // Une seconde de chauffe (connexions, tampons, premiers appels), puis la mesure.
        UdpPump.WaitUntil(() => { Round(); return false; }, 1000);
        GC.Collect();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) Round();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        UdpPump.WaitUntil(() => { Round(); return sink.Count > 100; }, 3000);
        Assert.True(sink.Count > 100, $"messages reçus : {sink.Count}");
        Assert.Equal(0, allocated);
        Assert.Equal(0, host.BadSignature + client.BadSignature);
    }

    private sealed class NullSink : IRaceMessageSink
    {
        public int Count;
        public void OnCarDescription(in CarDescriptionMessage m) => Count++;
        public void OnCarState(in CarStateMessage m) => Count++;
        public void OnContact(in ContactMessage m) => Count++;
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) => Count++;
        public void OnClock(in ClockMessage m) => Count++;
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) => Count++;
    }
}
