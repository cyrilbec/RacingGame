using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 139, prompt 01 (contrat-piste.md, section 2) : le classement sérialisé relu égale la table écrite.</summary>
public sealed class RaceStandingsSerializedTests
{
    private static StandingsTable Table(int count)
    {
        StandingsTable table = new() { Phase = RacePhase.Racing, LightsOn = 5, LocalFlags = (byte)(RaceFlags.Green | RaceFlags.Blue), TotalLaps = 3, Count = (byte)count, Step = 123_456, ChequeredStep = -1 };
        Span<StandingsEntry> entries = table.Entries;
        for (int i = 0; i < count; i++)
            entries[i] = new StandingsEntry
            {
                Participant = (byte)(31 - i), Position = (byte)(i + 1), LapsCompleted = (short)(2 - i / 16), Finished = (byte)(i % 2), Warnings = (byte)(i % 3),
                GapAheadLaps = (short)i, GapAheadMs = 1000 * i + 7, GapLeaderLaps = (short)(i / 4), GapLeaderMs = -50 * i, PenaltyMs = 5000 * (i % 2), LapProgress01 = i / 32f,
            };
        return table;
    }

    private static void AssertSame(StandingsTable expected, StandingsTable actual)
    {
        Assert.Equal(expected.Phase, actual.Phase);
        Assert.Equal(expected.LightsOn, actual.LightsOn);
        Assert.Equal(expected.LocalFlags, actual.LocalFlags);
        Assert.Equal(expected.TotalLaps, actual.TotalLaps);
        Assert.Equal(expected.Count, actual.Count);
        Assert.Equal(expected.Step, actual.Step);
        Assert.Equal(expected.ChequeredStep, actual.ChequeredStep);
        for (int i = 0; i < expected.Count; i++) Assert.Equal(expected.Entries[i], actual.Entries[i]);
    }

    [Fact(DisplayName = "RaceStandings sérialisé : table de 32 entrées aller-retour, SerializedBytes")]
    public void FullTableRoundTrip()
    {
        StandingsTable table = Table(32);
        byte[] buffer = new byte[StandingsTable.SerializedBytes + 8];
        PayloadWriter writer = new(buffer);
        table.Write(ref writer);
        Assert.Equal(StandingsTable.SerializedBytes, writer.Position);
        Assert.Equal(22 + 32 * 26, StandingsTable.SerializedBytes);
        StandingsTable copy = new();
        PayloadReader reader = new(writer.Written);
        copy.Read(ref reader);
        Assert.Equal(0, reader.Remaining);
        AssertSame(table, copy);
    }

    [Fact(DisplayName = "RaceStandings sérialisé : table partielle, longueur proportionnelle à Count")]
    public void PartialTable()
    {
        StandingsTable table = Table(5);
        Assert.Equal(StandingsTable.HeaderBytes + 5 * StandingsTable.EntryBytes, table.SerializedLength);
        byte[] buffer = new byte[StandingsTable.SerializedBytes];
        PayloadWriter writer = new(buffer);
        table.Write(ref writer);
        Assert.Equal(table.SerializedLength, writer.Position);
        StandingsTable copy = Table(32);
        PayloadReader reader = new(writer.Written);
        copy.Read(ref reader);
        AssertSame(table, copy);
        Assert.Equal(default, copy.Entries[7]);
    }
}
