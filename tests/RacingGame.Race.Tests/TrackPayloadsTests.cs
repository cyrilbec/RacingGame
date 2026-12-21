using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 139, prompt 02 (contrat-piste.md, sections 4 et 5) : formats TrackJournals et TrackCells, découpage et balayage des cellules.</summary>
[Collection("Allocations")]
public sealed class TrackPayloadsTests
{
    private const float Length = 1000f, Half = 8f;

    private sealed class Capture : IRaceMessageSink
    {
        public readonly List<(PayloadKind Kind, long Step, byte[] Bytes)> Seen = [];
        public void OnCarDescription(in CarDescriptionMessage m) { }
        public void OnCarState(in CarStateMessage m) { }
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) { }
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) => Seen.Add((m.Kind, m.Step, payload.ToArray()));
    }

    private static RoadAlignment Road()
    {
        List<RoadFrame> frames = [];
        const int points = 200;
        float station = 0f;
        Vector3 previous = default;
        float radius = Length / MathF.Tau;
        for (int i = 0; i < points; i++)
        {
            float angle = MathF.Tau * i / points;
            Vector3 center = new(radius * MathF.Cos(angle), radius * MathF.Sin(angle), 0f);
            if (i > 0) station += Vector3.Distance(previous, center);
            previous = center;
            frames.Add(new RoadFrame(station, center, new Vector2(-MathF.Sin(angle), MathF.Cos(angle)), 0f, 1f / radius));
        }
        return new RoadAlignment(frames, []);
    }

    private static TrackRubberState NewRubber(RoadAlignment road) => new(road, new RubberGrid(road.Length, Half), new RubberSettings());

    // The same writes of a car, as many times as asked, into a journal.
    private static RubberDepositJournal Journal(int entries, int seed)
    {
        RubberDepositJournal journal = new(entries);
        Random random = new(seed);
        for (int i = 0; i < entries; i++)
        {
            float station = 20f + random.NextSingle() * 400f, offset = (random.NextSingle() - .5f) * 8f;
            switch (i % 3)
            {
                case 0: journal.AddWheel(station, offset, random.NextSingle() - .5f, 20_000f * random.NextSingle(), 4000f, .3f, .001f, .3f, i % 2 == 0); break;
                case 1: journal.AddDebris(station, offset, random.NextSingle()); break;
                default: journal.AddThrow(station, offset, 3000f * random.NextSingle()); break;
            }
        }
        return journal;
    }

    private static bool SameGrids(TrackRubberState a, TrackRubberState b)
    {
        for (int i = 0; i < a.CellCount; i++)
        {
            RubberCell x = a.ReadCell(i), y = b.ReadCell(i);
            if (BitConverter.SingleToInt32Bits(x.Rubber) != BitConverter.SingleToInt32Bits(y.Rubber)
                || BitConverter.SingleToInt32Bits(x.Marbles) != BitConverter.SingleToInt32Bits(y.Marbles)
                || BitConverter.SingleToInt32Bits(x.Debris) != BitConverter.SingleToInt32Bits(y.Debris)) return false;
        }
        return true;
    }

    private static (long Messages, Capture Log) SendJournals(WheelVolumeJournal[] water, RubberDepositJournal[] rubber, int firstCar, long flushStep)
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        TrackJournalWriter writer = new();
        int sent = writer.Send(link.Server, ParticipantId.Server, ParticipantId.Local, 7, flushStep, firstCar, water, rubber);
        Capture log = new();
        link.Client(ParticipantId.Local).Drain(100, log);
        Assert.Equal(sent, log.Seen.Count);
        Assert.Equal(sent, writer.Messages);
        Assert.Equal(log.Seen.Sum(m => (long)m.Bytes.Length), writer.Bytes);
        return (sent, log);
    }

    [Fact(DisplayName = "TrackJournals : format de l'eau (pas, voitures, volumes, passes) et aller-retour de la gomme")]
    public void TrackJournalsFormatAndRoundTrip()
    {
        WheelVolumeJournal water = new(8);
        water.Add(1.5e-6); water.Add(-2.25e-7);
        water.AddPass(120.5f, -1.25f, .31f, 44.5f, .001f);
        water.AddPass(121f, 1.25f, .32f, 45.5f, .002f);
        RubberDepositJournal rubber = Journal(60, 1);
        (long messages, Capture log) = SendJournals([water], [rubber], 5, 4242);
        Assert.Equal(1, messages);
        Assert.Equal(PayloadKind.TrackJournals, log.Seen[0].Kind);

        PayloadReader reader = new(log.Seen[0].Bytes);
        Assert.Equal(4242, reader.ReadInt64());
        Assert.Equal(1, reader.ReadByte());
        Assert.Equal(5, reader.ReadByte());
        Assert.Equal(2, reader.ReadInt32());
        Assert.Equal(1.5e-6, reader.ReadDouble());
        Assert.Equal(-2.25e-7, reader.ReadDouble());
        Assert.Equal(2, reader.ReadInt32());
        Assert.Equal([120.5f, -1.25f, .31f, 44.5f, .001f], [reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()]);
        Assert.Equal([121f, 1.25f, .32f, 45.5f, .002f], [reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()]);
        Assert.Equal(60, reader.ReadInt32());
        Assert.Equal(60 * TrackPayloads.RubberEntryBytes, reader.Remaining);

        RoadAlignment road = Road();
        TrackRubberState direct = NewRubber(road), relayed = NewRubber(road);
        direct.ReplayJournal(Journal(60, 1));
        Assert.True(new TrackJournalReader().Apply(log.Seen[0].Bytes, -1, null, relayed, out long flush));
        Assert.Equal(4242, flush);
        Assert.True(SameGrids(direct, relayed));
        Assert.True(Enumerable.Range(0, direct.CellCount).Any(i => direct.ReadCell(i) != new RubberCell(0f, 0f, 0f)), "le journal écrit bien dans la grille");
    }

    [Fact(DisplayName = "TrackJournals : plusieurs messages de suite au-delà de 64 Kio, même pas, gomme rejouée à l'identique")]
    public void TrackJournalsSplitInSeveralMessages()
    {
        const int entries = 6000;
        WheelVolumeJournal water = new(5000);
        for (int i = 0; i < 5000; i++) water.AddPass(i, 0, .3f, 40f, .001f);
        (long messages, Capture log) = SendJournals([water, new WheelVolumeJournal(1)], [Journal(entries, 2), new RubberDepositJournal(1)], 1, 99);
        Assert.True(messages >= 3, $"{messages} messages");
        Assert.All(log.Seen, m =>
        {
            Assert.True(m.Bytes.Length <= PayloadMessage.MaxPayloadBytes);
            Assert.Equal(99, BitConverter.ToInt64(m.Bytes, 0));
        });

        RoadAlignment road = Road();
        TrackRubberState direct = NewRubber(road), relayed = NewRubber(road);
        direct.ReplayJournal(Journal(entries, 2));
        TrackJournalReader reader = new();
        foreach ((PayloadKind _, long _, byte[] bytes) in log.Seen) Assert.True(reader.Apply(bytes, -1, null, relayed, out _));
        Assert.True(SameGrids(direct, relayed));
    }

    [Fact(DisplayName = "TrackJournals : les journaux de la voiture ignorée ne sont pas rejoués, une charge utile tronquée est refusée")]
    public void TrackJournalsIgnoredCarAndTruncated()
    {
        (long _, Capture log) = SendJournals([new WheelVolumeJournal(1), new WheelVolumeJournal(1)], [Journal(30, 3), Journal(30, 4)], 3, 1);
        RoadAlignment road = Road();
        TrackRubberState both = NewRubber(road), withoutFirst = NewRubber(road), onlySecond = NewRubber(road);
        byte[] bytes = log.Seen[0].Bytes;
        Assert.True(new TrackJournalReader().Apply(bytes, -1, null, both, out _));
        Assert.True(new TrackJournalReader().Apply(bytes, 3, null, withoutFirst, out _));
        onlySecond.ReplayJournal(Journal(30, 4));
        Assert.True(SameGrids(withoutFirst, onlySecond));
        Assert.False(SameGrids(both, withoutFirst));
        Assert.False(new TrackJournalReader().Apply(bytes.AsSpan(0, bytes.Length - 5), -1, null, NewRubber(road), out _));
        Assert.False(new TrackJournalReader().Apply(bytes.AsSpan(0, 4), -1, null, NewRubber(road), out _));
    }

    [Fact(DisplayName = "TrackCells : aller-retour des cellules de gomme et d'eau, message plein, charge utile mal formée")]
    public void TrackCellsRoundTrip()
    {
        TrackCellsBuilder builder = new();
        builder.Begin(77, TrackPayloads.LayerRubber);
        builder.AddRubber(5, new RubberCell(.25f, .5f, .75f));
        builder.AddRubber(123_456, new RubberCell(1f, 0f, .125f));
        byte[] rubber = builder.Finish().ToArray();
        Assert.Equal(TrackPayloads.CellsHeaderBytes + 2 * TrackPayloads.RubberCellBytes, rubber.Length);
        builder.Begin(78, TrackPayloads.LayerWater);
        builder.AddWater(9, new WaterCell(.0123f));
        byte[] water = builder.Finish().ToArray();
        Assert.Equal(TrackPayloads.CellsHeaderBytes + TrackPayloads.WaterCellBytes, water.Length);

        int[] indices = new int[TrackPayloads.MaxCellsPerMessage];
        RubberCell[] rubberCells = new RubberCell[TrackPayloads.MaxCellsPerMessage];
        WaterCell[] waterCells = new WaterCell[TrackPayloads.MaxCellsPerMessage];
        Assert.Equal(2, TrackCellsReader.Read(rubber, out long step, out byte layers, indices, rubberCells, waterCells));
        Assert.Equal((77L, TrackPayloads.LayerRubber), (step, layers));
        Assert.Equal([5, 123_456], indices[..2]);
        Assert.Equal([new RubberCell(.25f, .5f, .75f), new RubberCell(1f, 0f, .125f)], rubberCells[..2]);
        Assert.Equal(1, TrackCellsReader.Read(water, out step, out layers, indices, rubberCells, waterCells));
        Assert.Equal((78L, TrackPayloads.LayerWater), (step, layers));
        Assert.Equal((9, new WaterCell(.0123f)), (indices[0], waterCells[0]));
        Assert.Equal(-1, TrackCellsReader.Read(rubber.AsSpan(0, rubber.Length - 1), out _, out _, indices, rubberCells, waterCells));
        Assert.Equal(-1, TrackCellsReader.Read(rubber, out _, out _, indices.AsSpan(0, 1), rubberCells, waterCells));

        builder.Begin(1, TrackPayloads.LayerRubber);
        int fits = 0;
        while (!builder.IsFull) { builder.AddRubber(fits++, default); }
        Assert.Equal((PayloadMessage.MaxPayloadBytes - TrackPayloads.CellsHeaderBytes) / TrackPayloads.RubberCellBytes, fits);
        Assert.True(builder.Finish().Length <= PayloadMessage.MaxPayloadBytes);
        builder.Begin(1, TrackPayloads.LayerWater);
        Assert.Equal(0, builder.Finish().Length);
    }

    [Fact(DisplayName = "TrackCells : au plus 16 messages par pas du serveur, balayage en tourniquet, chaque cellule changée envoyée une fois")]
    public void TrackCellsAtMostSixteenMessagesPerStep()
    {
        RoadAlignment road = Road();
        TrackRubberState rubber = NewRubber(road);
        ServerTrack track = new(null, rubber, 1);
        int cells = rubber.CellCount;
        Assert.True(cells > 16 * TrackPayloads.MaxCellsPerMessage / 2, $"{cells} cellules");
        rubber.Grid.Rubber.Fill(.5f);

        InMemoryRaceLink link = new(new RaceLinkOptions());
        Capture log = new();
        long sentBefore = 0;
        for (long step = 1; track.CellsSent < cells; step++)
        {
            track.Sweep(link.Server, step + 1000);
            link.Client(ParticipantId.Local).Drain(long.MaxValue, log);
            Assert.True(track.CellMessages - sentBefore <= ServerTrack.MaxCellMessagesPerStep, $"{track.CellMessages - sentBefore} messages au pas {step}");
            sentBefore = track.CellMessages;
            Assert.True(step < 50, "le balayage n'avance pas");
        }
        Assert.Equal(cells, track.CellsSent);
        Assert.True(track.CellBacklogSteps > 0);
        Assert.Equal(0, link.Server.Dropped);
        // Chaque cellule exactement une fois, valeurs de la piste.
        bool[] seen = new bool[cells];
        int[] indices = new int[TrackPayloads.MaxCellsPerMessage];
        RubberCell[] values = new RubberCell[TrackPayloads.MaxCellsPerMessage];
        WaterCell[] none = new WaterCell[TrackPayloads.MaxCellsPerMessage];
        foreach ((PayloadKind kind, long _, byte[] bytes) in log.Seen)
        {
            Assert.Equal(PayloadKind.TrackCells, kind);
            int n = TrackCellsReader.Read(bytes, out _, out byte layers, indices, values, none);
            Assert.Equal(TrackPayloads.LayerRubber, layers);
            for (int i = 0; i < n; i++)
            {
                Assert.False(seen[indices[i]]);
                seen[indices[i]] = true;
                Assert.Equal(.5f, values[i].Rubber);
            }
        }
        Assert.All(seen, s => Assert.True(s));
        // Plus rien à envoyer : un balayage complet de plus ne poste rien.
        long messages = track.CellMessages;
        for (long step = 100; step < 104; step++) track.Sweep(link.Server, step + 1000);
        Assert.Equal(messages, track.CellMessages);
    }

    [Fact(DisplayName = "TrackCells : une cellule qui vient de recevoir un effet n'est pas envoyée avant 0,5 s, la gomme sous le seuil ne l'est jamais")]
    public void TrackCellsQuietAndEpsilon()
    {
        RoadAlignment road = Road();
        TrackRubberState rubber = NewRubber(road);
        ServerTrack track = new(null, rubber, 100);
        InMemoryRaceLink link = new(new RaceLinkOptions());
        Capture log = new();
        void SweepAll(long from) { for (long s = from; s < from + 100; s++) track.Sweep(link.Server, s); link.Client(ParticipantId.Local).Drain(long.MaxValue, log); }

        // Sous ε : jamais envoyée. Au-dessus : envoyée une fois.
        rubber.Grid.Rubber[10] = ServerTrack.RubberEpsilon * .9f;
        rubber.Grid.Rubber[11] = ServerTrack.RubberEpsilon * 1.5f;
        SweepAll(1000);
        Assert.Equal(1, track.CellsSent);
        SweepAll(1100);
        Assert.Equal(1, track.CellsSent);

        // Une cellule touchée par un journal à ce pas : retenue pendant 0,5 s (50 pas), puis envoyée.
        RubberDepositJournal journal = new(4);
        journal.AddDebris(Length / 4, 0f, 1e6f);
        TrackEffectsBatch batch = new(1, 4);
        journal.AppendTo(batch.Rubber[0]);
        track.Apply(batch, 2000);
        long before = track.CellsSent;
        for (long s = 2000; s < 2049; s++) track.Sweep(link.Server, s);
        Assert.Equal(before, track.CellsSent);
        for (long s = 2049; s < 2200; s++) track.Sweep(link.Server, s);
        Assert.True(track.CellsSent > before);
    }
}
