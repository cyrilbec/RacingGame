using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

[Collection("Allocations")]
public sealed class InMemoryRaceLinkTests
{
    private sealed class Recorder : IRaceMessageSink
    {
        public readonly List<(string Kind, long Emit, long Deliver, uint Seq)> Seen = [];
        public int Count;
        private void Add(string kind, in MessageHeader h) { Count++; Seen.Add((kind, h.EmitStep, h.DeliverAtStep, h.Sequence)); }
        public void OnCarDescription(in CarDescriptionMessage m) => Add("desc", m.Header);
        public void OnCarState(in CarStateMessage m) => Add("state", m.Header);
        public void OnContact(in ContactMessage m) => Add("contact", m.Header);
        public void OnTrackEffects(in TrackEffectsMessage m) => Add("fx", m.Header);
        public void OnRaceEvent(in RaceEventMessage m) => Add("event", m.Header);
    }

    private sealed class Counter : IRaceMessageSink
    {
        public int Count;
        public void OnCarDescription(in CarDescriptionMessage m) => Count++;
        public void OnCarState(in CarStateMessage m) => Count++;
        public void OnContact(in ContactMessage m) => Count++;
        public void OnTrackEffects(in TrackEffectsMessage m) => Count++;
        public void OnRaceEvent(in RaceEventMessage m) => Count++;
    }

    private static MessageHeader Header(ParticipantId from, ParticipantId to, long step) => new(from, to, step, 0, 0);

    [Fact]
    public void Message_emis_au_pas_s_livre_a_s_plus_latence_et_pas_avant()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions(LatencyBatches: 2, SubStepsPerBatch: 3));
        IRaceConnection client = link.Client(ParticipantId.Local);
        Assert.Equal(6, client.LatencySteps);
        client.Post(new RaceEventMessage(Header(ParticipantId.Local, ParticipantId.Server, 10), RaceEventKind.Joined, ParticipantId.Local, 0));
        Recorder sink = new();
        Assert.Equal(0, link.Server.Drain(15, sink));
        Assert.Equal(1, link.Server.Drain(16, sink));
        Assert.Equal(16, sink.Seen[0].Deliver);
        Assert.Equal(0, link.Server.Drain(17, sink));
    }

    [Fact]
    public void Ordre_FIFO_entre_types_et_sequence_croissante()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        IRaceConnection client = link.Client(ParticipantId.Local);
        MessageHeader h(long s) => Header(ParticipantId.Local, ParticipantId.Server, s);
        client.Post(new RaceEventMessage(h(1), RaceEventKind.Started, ParticipantId.Local, 0));
        client.Post(new TrackEffectsMessage(h(1), 5, 2));
        client.Post(new ContactMessage(h(2), ParticipantId.Local, new ParticipantId(1), 2, 7, Vector3.One, Vector3.Zero, Vector3.Zero));
        client.Post(new RaceEventMessage(h(2), RaceEventKind.Left, ParticipantId.Local, 0));
        Recorder sink = new();
        Assert.Equal(2, link.Server.Drain(2, sink));
        Assert.Equal(2, link.Server.Drain(3, sink));
        Assert.Equal(["event", "fx", "contact", "event"], sink.Seen.Select(e => e.Kind));
        Assert.Equal(new uint[] { 0, 1, 2, 3 }, sink.Seen.Select(e => e.Seq));
        Assert.Equal(0, link.Dropped());
    }

    [Fact]
    public void Les_deux_sens_sont_independants()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        IRaceConnection client = link.Client(ParticipantId.Local);
        link.Server.Post(new RaceEventMessage(Header(ParticipantId.Server, ParticipantId.Local, 4), RaceEventKind.Joined, new ParticipantId(1), 0));
        Recorder toServer = new(), toClient = new();
        Assert.Equal(0, link.Server.Drain(100, toServer));
        Assert.Equal(1, client.Drain(5, toClient));
    }

    [Fact]
    public void Aucune_allocation_sur_10000_allers_retours()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        IRaceConnection client = link.Client(ParticipantId.Local);
        Counter sink = new();
        CarStateMessage state = new(Header(ParticipantId.Local, ParticipantId.Server, 0), ParticipantId.Local, default, default, default, 0);
        ContactMessage contact = new(Header(ParticipantId.Server, ParticipantId.Local, 0), ParticipantId.Server, ParticipantId.Local, 0, 0, Vector3.One, Vector3.Zero, Vector3.Zero);
        for (int step = 0; step < 100; step++) Cycle(step);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 100; step < 10_100; step++) Cycle(step);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Equal(0, client.Dropped + link.Server.Dropped);
        Assert.Equal(2 * 10_100 - 2, sink.Count); // latence d'un pas : le dernier message de chaque sens reste en file

        void Cycle(long step)
        {
            client.Post(state with { Header = state.Header with { EmitStep = step } });
            link.Server.Drain(step, sink);
            link.Server.Post(contact with { Header = contact.Header with { EmitStep = step } });
            client.Drain(step, sink);
        }
    }

    [Fact]
    public void Debordement_compte_sans_allocation()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions(), capacityPerDirection: 4);
        IRaceConnection client = link.Client(ParticipantId.Local);
        TrackEffectsMessage fx = new(Header(ParticipantId.Local, ParticipantId.Server, 0), 0, 0);
        for (int i = 0; i < 4; i++) client.Post(in fx);
        Assert.Equal(0, client.Dropped);
        long before = GC.GetAllocatedBytesForCurrentThread();
        client.Post(in fx);
        client.Post(in fx);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(2, client.Dropped);
        Counter sink = new();
        Assert.Equal(4, link.Server.Drain(10, sink));
    }
}

internal static class LinkExtensions
{
    public static long Dropped(this InMemoryRaceLink link) => link.Server.Dropped;
}
