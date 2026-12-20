using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

[Collection("Allocations")]
public sealed class SimulatedNetworkTests
{
    private sealed class Log : IRaceMessageSink
    {
        private readonly SimulatedNetwork _network;
        public readonly List<(string Kind, long Emit, long Deliver)> Seen = [];
        public Log(SimulatedNetwork network) => _network = network;
        private void Add(string kind, in MessageHeader h) => Seen.Add((kind, h.EmitStep, _network.LastDeliverMicros));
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

    private static CarStateMessage State(ParticipantId from, ParticipantId to, long step, ParticipantId car) =>
        new(Header(from, to, step), car, default, default, default, 0);

    private static RaceEventMessage Event(ParticipantId from, ParticipantId to, long step) =>
        new(Header(from, to, step), RaceEventKind.Warning, from, 0);

    [Fact]
    public void Latence_de_dix_ms_livre_a_dix_mille_microsecondes_et_pas_avant()
    {
        SimulatedNetwork net = new(new NetworkConditions(10, 0, 0, 0, 1), 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        client.Post(Event(ParticipantId.Local, ParticipantId.Server, 0));
        Counter sink = new();
        serverClock.NowMicros = 9_999;
        Assert.Equal(0, server.Drain(9, sink));
        serverClock.NowMicros = 10_000;
        Assert.Equal(1, server.Drain(10, sink));
    }

    [Fact]
    public void Reference_etats_perte_et_delais_dans_les_bornes()
    {
        SimulatedNetwork net = new(NetworkConditions.Reference with { StateRateHz = 0 }, 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        const int count = 100_000;
        double sum = 0, min = double.MaxValue, max = 0;
        int received = 0;
        CarStateSink sink = null!;
        sink = new CarStateSink((emit, deliver) =>
        {
            double delay = deliver - emit * 1000d;
            sum += delay; received++;
            min = Math.Min(min, delay); max = Math.Max(max, delay);
        }, net);
        for (int k = 0; k < count; k++)
        {
            clientClock.NowMicros = k * 1000L;
            client.Post(State(ParticipantId.Local, ParticipantId.Server, k, ParticipantId.Local));
            serverClock.NowMicros = k * 1000L;
            server.Drain(k, sink);
        }
        serverClock.NowMicros = long.MaxValue / 2;
        server.Drain(count, sink);
        double loss = net.Lost / (double)count;
        Assert.InRange(loss, 0.019, 0.021);
        Assert.Equal(count, net.Lost + received + net.Stale);
        Assert.InRange(min, 80_000, 120_000);
        Assert.InRange(max, 80_000, 120_000);
        Assert.InRange(net.DelaySumMicros / (double)net.DelayedCount, 99_700, 100_300);
    }

    private sealed class CarStateSink(Action<long, long> onState, SimulatedNetwork net) : IRaceMessageSink
    {
        public void OnCarDescription(in CarDescriptionMessage m) { }
        public void OnCarState(in CarStateMessage m) => onState(m.Header.EmitStep, net.LastDeliverMicros);
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) { }
    }

    [Fact]
    public void Fiable_tous_livres_dans_l_ordre_avec_retransmissions()
    {
        SimulatedNetwork net = new(NetworkConditions.Reference, 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        Log log = new(net);
        const int count = 10_000;
        for (int k = 0; k < count; k++)
        {
            clientClock.NowMicros = k * 1000L;
            client.Post(Event(ParticipantId.Local, ParticipantId.Server, k));
            serverClock.NowMicros = k * 1000L;
            server.Drain(k, log);
        }
        serverClock.NowMicros = long.MaxValue / 2;
        server.Drain(count, log);
        Assert.Equal(count, log.Seen.Count);
        for (int k = 0; k < count; k++) Assert.Equal(k, log.Seen[k].Emit);
        Assert.InRange(net.Retransmitted, 150, 250);
        Assert.Equal(0, client.Dropped);
    }

    [Fact]
    public void Limite_des_etats_un_sur_dix_sept_a_mille_hertz()
    {
        SimulatedNetwork net = new(new NetworkConditions(1, 0, 0, 60, 1), 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        Log log = new(net);
        for (int k = 0; k < 1700; k++)
        {
            clientClock.NowMicros = k * 1000L;
            client.Post(State(ParticipantId.Local, ParticipantId.Server, k, ParticipantId.Local));
        }
        serverClock.NowMicros = 10_000_000;
        server.Drain(0, log);
        Assert.Equal(100, log.Seen.Count);
        Assert.Equal(1600, net.Decimated);
        for (int i = 0; i < log.Seen.Count; i++) Assert.Equal(i * 17L, log.Seen[i].Emit);
    }

    [Fact]
    public void Limite_des_etats_est_independante_par_voiture()
    {
        SimulatedNetwork net = new(new NetworkConditions(1, 0, 0, 60, 1), 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        client.Post(State(ParticipantId.Local, ParticipantId.Server, 0, new ParticipantId(1)));
        client.Post(State(ParticipantId.Local, ParticipantId.Server, 0, new ParticipantId(2)));
        Assert.Equal(0, net.Decimated);
    }

    private static List<(string, long, long)> Run(ulong seed)
    {
        SimulatedNetwork net = new(NetworkConditions.Reference with { Seed = seed, StateRateHz = 0 }, 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        Log log = new(net);
        for (int k = 0; k < 2000; k++)
        {
            clientClock.NowMicros = k * 1000L;
            client.Post(State(ParticipantId.Local, ParticipantId.Server, k, ParticipantId.Local));
            client.Post(Event(ParticipantId.Local, ParticipantId.Server, k));
            serverClock.NowMicros = k * 1000L;
            server.Drain(k, log);
        }
        serverClock.NowMicros = long.MaxValue / 2;
        server.Drain(0, log);
        return log.Seen;
    }

    [Fact]
    public void Meme_graine_meme_suite_graine_differente_suite_differente()
    {
        Assert.Equal(Run(7), Run(7));
        Assert.NotEqual(Run(7), Run(8));
    }

    [Fact]
    public void Aucune_allocation_apres_la_premiere_passe()
    {
        SimulatedNetwork net = new(NetworkConditions.Reference, 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        Counter sink = new();
        CarStateMessage state = State(ParticipantId.Local, ParticipantId.Server, 0, ParticipantId.Local);
        RaceEventMessage ev = Event(ParticipantId.Server, ParticipantId.Broadcast, 0);
        for (int k = 0; k < 500; k++) Cycle(k);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 500; k < 10_500; k++) Cycle(k);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(0, client.Dropped + server.Dropped);

        void Cycle(long k)
        {
            clientClock.NowMicros = serverClock.NowMicros = k * 1000L;
            client.Post(state with { Header = state.Header with { EmitStep = k } });
            server.Post(ev with { Header = ev.Header with { EmitStep = k } });
            server.Drain(k, sink);
            client.Drain(k, sink);
        }
    }

    [Fact]
    public void Broadcast_chaque_client_recoit_sa_copie_avec_pertes_independantes()
    {
        SimulatedNetwork net = new(new NetworkConditions(5, 0, 0.3, 0, 99), 1000);
        ManualClock serverClock = new(), c1 = new(), c2 = new();
        IRaceConnection server = net.Server(serverClock);
        IRaceConnection a = net.Connect(new ParticipantId(1), c1), b = net.Connect(new ParticipantId(2), c2);
        Log la = new(net), lb = new(net);
        const int count = 2000;
        for (int k = 0; k < count; k++)
        {
            serverClock.NowMicros = k * 1000L;
            server.Post(State(ParticipantId.Server, ParticipantId.Broadcast, k, new ParticipantId(3)));
        }
        c1.NowMicros = c2.NowMicros = 100_000_000;
        a.Drain(0, la);
        b.Drain(0, lb);
        Assert.NotEmpty(la.Seen);
        Assert.NotEmpty(lb.Seen);
        Assert.True(la.Seen.Count < count && lb.Seen.Count < count);
        Assert.NotEqual(la.Seen.Select(s => s.Emit), lb.Seen.Select(s => s.Emit));
        Assert.Equal(count, net.Lost + la.Seen.Count + lb.Seen.Count - count);
    }

    [Fact]
    public void Message_adresse_a_un_client_ne_va_qu_a_lui()
    {
        SimulatedNetwork net = new(new NetworkConditions(1, 0, 0, 0, 1), 1000);
        ManualClock serverClock = new(), c1 = new(), c2 = new();
        IRaceConnection server = net.Server(serverClock);
        IRaceConnection a = net.Connect(new ParticipantId(1), c1), b = net.Connect(new ParticipantId(2), c2);
        server.Post(Event(ParticipantId.Server, new ParticipantId(2), 0));
        c1.NowMicros = c2.NowMicros = 10_000;
        Counter sink = new();
        Assert.Equal(0, a.Drain(0, sink));
        Assert.Equal(1, b.Drain(0, sink));
    }

    [Fact]
    public void Bypass_livre_tout_sans_delai_ni_perte()
    {
        SimulatedNetwork net = new(new NetworkConditions(500, 0, 0.9, 10, 1), 1000) { Bypass = true };
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        for (int k = 0; k < 100; k++) client.Post(State(ParticipantId.Local, ParticipantId.Server, k, ParticipantId.Local));
        Counter sink = new();
        Assert.Equal(100, server.Drain(0, sink));
        Assert.Equal(0, net.Lost + net.Decimated + net.Stale);
    }

    [Fact]
    public void Remise_a_zero_en_bypass_oublie_l_ordre_et_la_cadence_de_la_tentative_precedente()
    {
        SimulatedNetwork net = new(new NetworkConditions(10, 0, 0, 60, 1), 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        Counter sink = new();
        // Une tentative longue : le dernier état transmis et le dernier message fiable sont loin dans le temps.
        clientClock.NowMicros = 5_000_000;
        client.Post(State(ParticipantId.Local, ParticipantId.Server, 5000, ParticipantId.Local));
        client.Post(Event(ParticipantId.Local, ParticipantId.Server, 5000));
        serverClock.NowMicros = 6_000_000;
        server.Drain(6000, sink);
        // Remise à zéro : le pas et l'horloge repartent de zéro.
        net.Bypass = true;
        server.Drain(long.MaxValue, sink);
        net.Bypass = false;
        clientClock.NowMicros = 0;
        serverClock.NowMicros = 0;
        sink.Count = 0;
        client.Post(State(ParticipantId.Local, ParticipantId.Server, 1, ParticipantId.Local));
        client.Post(Event(ParticipantId.Local, ParticipantId.Server, 1));
        serverClock.NowMicros = 10_000;
        Assert.Equal(2, server.Drain(10, sink));
        Assert.Equal(0, net.Decimated + net.Stale);
    }

    [Fact]
    public void Etat_livre_plus_vieux_que_le_dernier_est_ignore()
    {
        SimulatedNetwork net = new(new NetworkConditions(10, 5, 0, 0, 3), 1000);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        Log log = new(net);
        for (int k = 0; k < 1000; k++)
        {
            clientClock.NowMicros = k * 100L;
            client.Post(State(ParticipantId.Local, ParticipantId.Server, k, ParticipantId.Local));
        }
        serverClock.NowMicros = 10_000_000;
        server.Drain(0, log);
        Assert.True(net.Stale > 0);
        Assert.Equal(1000, log.Seen.Count + net.Stale);
        for (int i = 1; i < log.Seen.Count; i++) Assert.True(log.Seen[i].Emit > log.Seen[i - 1].Emit);
    }

    [Fact]
    public void Plein_compte_dropped()
    {
        SimulatedNetwork net = new(new NetworkConditions(1, 0, 0, 0, 1), 1000, capacityPerDirection: 4);
        ManualClock serverClock = new(), clientClock = new();
        IRaceConnection server = net.Server(serverClock), client = net.Connect(ParticipantId.Local, clientClock);
        for (int k = 0; k < 6; k++) client.Post(Event(ParticipantId.Local, ParticipantId.Server, k));
        Assert.Equal(2, client.Dropped);
    }
}
