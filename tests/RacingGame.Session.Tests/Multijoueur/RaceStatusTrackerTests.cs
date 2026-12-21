using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 137, prompt 05 : le statut de course de la session copie le classement reçu et note les événements du joueur.</summary>
public sealed class RaceStatusTrackerTests
{
    private static MessageHeader Header(long step) => new(ParticipantId.Server, ParticipantId.Broadcast, step, step, 0);

    private static int Post(StandingsPool pool, RaceStatusTracker tracker, long step, RacePhase phase, int count)
    {
        int slot = pool.Rent();
        StandingsTable table = pool[slot];
        table.Phase = phase; table.Step = step; table.TotalLaps = 3; table.Count = (byte)count; table.LightsOn = 5; table.LocalFlags = 1;
        for (int i = 0; i < count; i++) table.Entries[i] = new StandingsEntry { Participant = (byte)i, Position = (byte)(i + 1), LapsCompleted = (short)(2 - i), GapLeaderMs = 1000 * i };
        tracker.OnStandings(new StandingsMessage(Header(step), step, slot));
        return slot;
    }

    private static (RaceStatusTracker, StandingsPool) Make()
    {
        StandingsPool pool = new(4);
        return (new RaceStatusTracker { PoolSource = () => pool }, pool);
    }

    [Fact(DisplayName = "Course : la table reçue est copiée champ à champ et son créneau rendu")]
    public void Copies_table_and_returns_slot()
    {
        (RaceStatusTracker tracker, StandingsPool pool) = Make();
        Post(pool, tracker, 700, RacePhase.Racing, 3);
        RaceStatus s = tracker.Status;
        Assert.True(s.Active);
        Assert.Equal(RacePhase.Racing, s.Phase);
        Assert.Equal(700, s.Step);
        Assert.Equal(3, s.Count);
        Assert.Equal(3, s.TotalLaps);
        Assert.Equal(5, s.LightsOn);
        Assert.Equal(1, s.LocalFlags);
        Assert.Equal(2000, s.Entries[2].GapLeaderMs);
        Assert.Equal(0, pool.Rent());
        Assert.Equal(0, pool.EmptyCount);
    }

    [Fact(DisplayName = "Course : le créneau du classement est rendu en rejet sans copie")]
    public void Discard_returns_slot_without_copy()
    {
        (RaceStatusTracker tracker, StandingsPool pool) = Make();
        tracker.Discard = true;
        Post(pool, tracker, 10, RacePhase.Grid, 2);
        Assert.False(tracker.Status.Active);
        for (int i = 0; i < pool.Count; i++) Assert.True(pool.Rent() >= 0);
    }

    [Fact(DisplayName = "Course : les champs « Last » suivent les événements du participant 0")]
    public void Last_fields_follow_player_events()
    {
        (RaceStatusTracker tracker, _) = Make();
        Assert.Equal(-1, tracker.Status.GreenStep);
        tracker.OnRaceEvent(new RaceEventMessage(Header(2800), RaceEventKind.LightsOut, ParticipantId.Server, 0));
        tracker.OnRaceEvent(new RaceEventMessage(Header(3000), RaceEventKind.Warning, new ParticipantId(0), 1));
        tracker.OnRaceEvent(new RaceEventMessage(Header(3100), RaceEventKind.Warning, new ParticipantId(2), 1));
        tracker.OnRaceEvent(new RaceEventMessage(Header(3200), RaceEventKind.FalseStart, new ParticipantId(0), 5000));
        tracker.OnRaceEvent(new RaceEventMessage(Header(3300), RaceEventKind.TrackLimitsPenalty, new ParticipantId(0), 5000));
        tracker.OnRaceEvent(new RaceEventMessage(Header(9000), RaceEventKind.Finished, new ParticipantId(0), 2));
        RaceStatus s = tracker.Status;
        Assert.Equal(2800, s.GreenStep);
        Assert.Equal(3000, s.LastWarningStep);
        Assert.Equal(3300, s.LastPenaltyStep);
        Assert.Equal(2, s.LastPenaltyKind);
        Assert.Equal(2, s.PlayerFinishOrder);
    }

    [Fact(DisplayName = "Course : Reset remet le statut inactif")]
    public void Reset_clears_status()
    {
        (RaceStatusTracker tracker, StandingsPool pool) = Make();
        Post(pool, tracker, 5, RacePhase.Grid, 2);
        tracker.OnRaceEvent(new RaceEventMessage(Header(6), RaceEventKind.Warning, new ParticipantId(0), 1));
        tracker.Reset();
        RaceStatus s = tracker.Status;
        Assert.False(s.Active);
        Assert.Equal(0, s.Count);
        Assert.Equal(-1, s.LastWarningStep);
        Assert.True(s.SameAs(RaceStatus.Initial));
    }

    [Fact(DisplayName = "Course : partie libre, aucun classement ni champ modifié")]
    public void Free_play_stays_inactive()
    {
        RaceStatusTracker tracker = new();
        RaceStatus before = tracker.Status;
        tracker.OnStandings(new StandingsMessage(Header(1), 1, 0));
        Assert.True(tracker.Status.SameAs(before));
        Assert.False(tracker.Status.Active);
    }

    [Fact(DisplayName = "Course : SameAs compare les lignes utiles du classement")]
    public void SameAs_compares_entries()
    {
        (RaceStatusTracker tracker, StandingsPool pool) = Make();
        Post(pool, tracker, 5, RacePhase.Racing, 2);
        RaceStatus a = tracker.Status, b = tracker.Status;
        Assert.True(a.SameAs(b));
        b.Entries[1].GapLeaderMs++;
        Assert.False(a.SameAs(b));
    }
}
