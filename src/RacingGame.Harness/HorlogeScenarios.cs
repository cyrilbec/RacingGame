using RacingGame.Race.Protocol;

namespace RacingGame.Harness;

/// <summary>
/// Dérive des horloges (contrat-transport.md, section 5) : sans physique, un serveur qui répond aux Ping et deux clients à +200 et −200 ppm
/// dont seule la cadence est corrigée par <see cref="ClockSync"/>, sur le réseau de référence, 30 minutes vraies.
/// </summary>
public static class HorlogeScenarios
{
    public const int Hz = 1000;
    public const double Seconds = 1800;
    public const double SettleSeconds = 10;
    private const double PeriodMicros = 1e6 / Hz;

    /// <param name="MaxStepError">Par client : plus grand |pas serveur vrai − (pas local + StepOffset)| après <see cref="SettleSeconds"/>.</param>
    /// <param name="MaxAbsRate">Plus grand |Rate| lu à un instant quelconque, tous clients.</param>
    /// <param name="OffsetChanges">Par client : changements de StepOffset après la synchronisation initiale (attendu : 0).</param>
    /// <param name="SyncSeconds">Par client : temps vrai de la synchronisation initiale.</param>
    /// <param name="Checksum">Empreinte de toute la suite (pas, écarts, cadences, au bit près).</param>
    public sealed record Result(double[] MaxStepError, double MaxAbsRate, long[] OffsetChanges, double[] SyncSeconds, long[] Steps,
        long[] StepOffsets, ulong Checksum);

    private sealed class NullSink : IRaceMessageSink
    {
        public void OnCarDescription(in CarDescriptionMessage message) { }
        public void OnCarState(in CarStateMessage message) { }
        public void OnContact(in ContactMessage message) { }
        public void OnTrackEffects(in TrackEffectsMessage message) { }
        public void OnRaceEvent(in RaceEventMessage message) { }
    }

    private sealed class ServerSink(IRaceConnection link) : IRaceMessageSink
    {
        public long Step;
        public void OnCarDescription(in CarDescriptionMessage message) { }
        public void OnCarState(in CarStateMessage message) { }
        public void OnContact(in ContactMessage message) { }
        public void OnTrackEffects(in TrackEffectsMessage message) { }
        public void OnRaceEvent(in RaceEventMessage message) { }
        public void OnClock(in ClockMessage message)
        {
            if (message.Kind == ClockKind.Ping) link.Post(ClockSync.Reply(in message, Step));
        }
    }

    private sealed class Client
    {
        public readonly ManualClock Clock = new();
        public readonly ClockedConnection Link;
        public readonly double DriftPpm;
        public double Next;
        public long Steps, LastOffset, OffsetChanges;
        public double MaxError, SyncSeconds = -1;

        public Client(SimulatedNetwork network, int index, double driftPpm)
        {
            DriftPpm = driftPpm;
            Link = new ClockedConnection(network.Connect(new ParticipantId((byte)(index + 1)), Clock), new ClockSync(Hz));
        }
    }

    public static Result Derive() => Derive([200, -200], Seconds);

    public static Result Derive(double[] driftPpm, double seconds)
    {
        SimulatedNetwork network = new(NetworkConditions.Reference, Hz);
        ManualClock serverClock = new();
        IRaceConnection serverLink = network.Server(serverClock);
        ServerSink serverSink = new(serverLink);
        NullSink nullSink = new();
        Client[] clients = new Client[driftPpm.Length];
        for (int i = 0; i < clients.Length; i++)
        {
            clients[i] = new Client(network, i, driftPpm[i]);
            clients[i].Next = PeriodMicros;
        }
        return Run(network, serverClock, serverLink, serverSink, nullSink, clients, seconds);
    }

    private static Result Run(SimulatedNetwork network, ManualClock serverClock, IRaceConnection serverLink, ServerSink serverSink, NullSink nullSink,
        Client[] clients, double seconds)
    {
        _ = network;
        double end = seconds * 1e6, serverNext = PeriodMicros;
        long serverSteps = 0;
        double maxRate = 0;
        ulong checksum = 14695981039346656037UL;
        while (true)
        {
            double next = serverNext;
            Client? who = null;
            foreach (Client c in clients)
                if (c.Next < next) { next = c.Next; who = c; }
            if (next > end) break;
            long micros = (long)Math.Round(next);
            if (who is null)
            {
                serverClock.NowMicros = micros;
                serverSink.Step = ++serverSteps;
                serverLink.Drain(serverSteps, serverSink);
                serverNext = (serverSteps + 1) * PeriodMicros;
                continue;
            }
            who.Clock.NowMicros = micros;
            ClockSync sync = who.Link.Sync;
            bool wasSynchronized = sync.Synchronized;
            who.Steps++;
            who.Link.Drain(who.Steps, nullSink);
            if (sync.Synchronized)
            {
                if (!wasSynchronized) { who.SyncSeconds = next / 1e6; who.LastOffset = sync.StepOffset; }
                else if (sync.StepOffset != who.LastOffset) { who.OffsetChanges++; who.LastOffset = sync.StepOffset; }
            }
            double rate = sync.Rate;
            maxRate = Math.Max(maxRate, Math.Abs(rate));
            if (next >= SettleSeconds * 1e6)
            {
                long trueServerStep = (long)(next / PeriodMicros);
                double error = Math.Abs(trueServerStep - (who.Steps + sync.StepOffset));
                who.MaxError = Math.Max(who.MaxError, error);
            }
            checksum = (checksum ^ (ulong)who.Steps ^ (ulong)BitConverter.DoubleToInt64Bits(rate) ^ (ulong)sync.StepOffset) * 1099511628211UL;
            who.Next += PeriodMicros / ((1 + who.DriftPpm * 1e-6) * (1 + rate));
        }
        return new Result([.. clients.Select(c => c.MaxError)], maxRate, [.. clients.Select(c => c.OffsetChanges)],
            [.. clients.Select(c => c.SyncSeconds)], [.. clients.Select(c => c.Steps)], [.. clients.Select(c => c.Link.Sync.StepOffset)], checksum);
    }
}
