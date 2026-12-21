using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 139, prompt 01 (contrat-piste.md, section 1) : messages à charge utile, écrivain, lecteur et arène des transports.</summary>
[Collection("Allocations")]
public sealed class PayloadTests
{
    private sealed class Log : IRaceMessageSink
    {
        public readonly List<(PayloadKind Kind, long Step, long Emit, byte[] Bytes)> Seen = [];
        public void OnCarDescription(in CarDescriptionMessage m) { }
        public void OnCarState(in CarStateMessage m) { }
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) { }
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) => Seen.Add((m.Kind, m.Step, m.Header.EmitStep, payload.ToArray()));
    }

    private sealed class Sum : IRaceMessageSink
    {
        public long Total;
        public int Count;
        public void OnCarDescription(in CarDescriptionMessage m) { }
        public void OnCarState(in CarStateMessage m) { }
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) { }
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) { Count++; Total += payload.Length + payload[0]; }
    }

    private static PayloadMessage Message(ParticipantId from, ParticipantId to, long step, int length = 0) =>
        new(new MessageHeader(from, to, step, 0, 0), PayloadKind.TrackCells, step, length);

    [Fact(DisplayName = "Payload : écriture puis lecture de chaque type")]
    public void RoundTrip()
    {
        byte[] buffer = new byte[64];
        PayloadWriter w = new(buffer);
        w.WriteByte(200);
        w.WriteInt16(-1234);
        w.WriteInt32(int.MinValue + 7);
        w.WriteInt64(long.MaxValue - 3);
        w.WriteSingle(1.25f);
        w.WriteDouble(-2.5e-9);
        Assert.Equal(1 + 2 + 4 + 8 + 4 + 8, w.Position);
        PayloadReader r = new(w.Written);
        Assert.Equal(200, r.ReadByte());
        Assert.Equal(-1234, r.ReadInt16());
        Assert.Equal(int.MinValue + 7, r.ReadInt32());
        Assert.Equal(long.MaxValue - 3, r.ReadInt64());
        Assert.Equal(1.25f, r.ReadSingle());
        Assert.Equal(-2.5e-9, r.ReadDouble());
        Assert.Equal(0, r.Remaining);
    }

    [Fact(DisplayName = "Payload : petit-boutiste, débordement = exception")]
    public void LittleEndianAndOverflow()
    {
        byte[] buffer = new byte[4];
        PayloadWriter w = new(buffer);
        w.WriteInt32(0x01020304);
        Assert.Equal([4, 3, 2, 1], buffer);
        bool threw = false;
        try { w.WriteByte(1); } catch (InvalidOperationException) { threw = true; }
        Assert.True(threw);
        threw = false;
        try { PayloadReader r = new(buffer.AsSpan(0, 3)); r.ReadInt32(); } catch (InvalidOperationException) { threw = true; }
        Assert.True(threw);
    }

    [Fact(DisplayName = "Payload : la copie à l'envoi isole la livraison de la source (liaison en mémoire)")]
    public void CopyOnPostInMemory()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        byte[] source = [1, 2, 3, 4];
        link.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 5), source);
        source[0] = 99;
        Log log = new();
        Assert.Equal(1, link.Client(ParticipantId.Local).Drain(10, log));
        Assert.Equal([1, 2, 3, 4], log.Seen[0].Bytes);
        Assert.Equal(4, log.Seen[0].Bytes.Length);
        Assert.Equal(PayloadKind.TrackCells, log.Seen[0].Kind);
    }

    [Fact(DisplayName = "Payload : la copie à l'envoi isole la livraison de la source (réseau simulé), client vers serveur et serveur vers client")]
    public void CopyOnPostSimulated()
    {
        SimulatedNetwork network = new(new NetworkConditions(10, 0, 0, 0, 0), 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = network.Server(serverClock);
        IRaceConnection client = network.Connect(ParticipantId.Local, clientClock);
        byte[] source = [7, 8, 9];
        server.Post(Message(ParticipantId.Server, ParticipantId.Broadcast, 1), source);
        source[1] = 0;
        client.Post(Message(ParticipantId.Local, ParticipantId.Server, 1), source);
        source[2] = 0;
        serverClock.NowMicros = clientClock.NowMicros = 1_000_000;
        Log toClient = new(), toServer = new();
        Assert.Equal(1, client.Drain(1000, toClient));
        Assert.Equal(1, server.Drain(1000, toServer));
        Assert.Equal([7, 8, 9], toClient.Seen[0].Bytes);
        Assert.Equal([7, 0, 9], toServer.Seen[0].Bytes);
        Assert.Equal(0, server.Dropped + client.Dropped);
    }

    [Fact(DisplayName = "Payload : charge trop longue ou arène pleine = Dropped")]
    public void DroppedWhenTooLongOrFull()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        byte[] max = new byte[PayloadMessage.MaxPayloadBytes];
        link.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 1), max);
        Assert.Equal(0, link.Server.Dropped);
        link.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 1), new byte[PayloadMessage.MaxPayloadBytes + 1]);
        Assert.Equal(1, link.Server.Dropped);

        // 8 Mio / 64 Kio = 128 charges maximales en vol : la 129e est ignorée, une livraison libère la place.
        InMemoryRaceLink full = new(new RaceLinkOptions(), 4096);
        for (int i = 0; i < 128; i++) full.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 1), max);
        Assert.Equal(0, full.Server.Dropped);
        full.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 1), max);
        Assert.Equal(1, full.Server.Dropped);
        Assert.Equal(128, full.Client(ParticipantId.Local).Drain(10, new Sum()));
        full.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 2), max);
        Assert.Equal(1, full.Server.Dropped);

        SimulatedNetwork network = new(new NetworkConditions(1, 0, 0, 0, 0), 1000);
        ManualClock clock = new();
        IRaceConnection server = network.Server(clock);
        network.Connect(ParticipantId.Local, clock);
        server.Post(Message(ParticipantId.Server, ParticipantId.Broadcast, 1), new byte[PayloadMessage.MaxPayloadBytes + 1]);
        Assert.Equal(1, server.Dropped);
        for (int i = 0; i < 128; i++) server.Post(Message(ParticipantId.Server, ParticipantId.Broadcast, 1), max);
        Assert.Equal(1, server.Dropped);
        server.Post(Message(ParticipantId.Server, ParticipantId.Broadcast, 1), max);
        Assert.Equal(2, server.Dropped);
    }

    [Fact(DisplayName = "Payload : la longueur maximale passe intacte")]
    public void MaxLengthDelivered()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        byte[] max = new byte[PayloadMessage.MaxPayloadBytes];
        for (int i = 0; i < max.Length; i++) max[i] = (byte)(i * 31);
        link.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, 1), max);
        Log log = new();
        link.Client(ParticipantId.Local).Drain(5, log);
        Assert.Equal(max, log.Seen[0].Bytes);
    }

    [Fact(DisplayName = "Payload : ClockedConnection décale Step comme EmitStep")]
    public void ClockedShift()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        ClockSync sync = new(1000);
        ClockedConnection clocked = new(link.Client(ParticipantId.Local), sync);
        clocked.Post(Message(ParticipantId.Local, ParticipantId.Server, 40), [1]);
        Log atServer = new();
        link.Server.Drain(100, atServer);
        Assert.Equal(40 + sync.StepOffset, atServer.Seen[0].Step);
        Assert.Equal(40 + sync.StepOffset, atServer.Seen[0].Emit);
    }

    [Fact(DisplayName = "Payload : 0 octet alloué par envoi et livraison après la première copie")]
    public void NoAllocation()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        SimulatedNetwork network = new(new NetworkConditions(1, 0, 0, 0, 0) { }, 1000);
        ManualClock clock = new();
        IRaceConnection server = network.Server(clock);
        IRaceConnection client = network.Connect(ParticipantId.Local, clock);
        byte[] data = new byte[1000];
        Sum sum = new();
        IRaceConnection memoryClient = link.Client(ParticipantId.Local);
        void Round(long step)
        {
            clock.NowMicros = step * 1000;
            link.Server.Post(Message(ParticipantId.Server, ParticipantId.Local, step), data);
            memoryClient.Drain(step + 1, sum);
            server.Post(Message(ParticipantId.Server, ParticipantId.Broadcast, step), data);
            client.Drain(step, sum);
        }
        for (int i = 1; i <= 20; i++) Round(i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 21; i <= 2000; i++) Round(i);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(sum.Count > 3000);
    }
}
