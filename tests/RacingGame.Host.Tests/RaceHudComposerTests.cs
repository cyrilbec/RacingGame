using System.Runtime.CompilerServices;
using System.Text;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Plan 137, prompt 05 : textes du HUD de course composés par l'hôte.</summary>
public sealed class RaceHudComposerTests
{
    private const int Hz = 1000;

    private static VehicleInfo Named(string name) =>
        ((VehicleInfo)RuntimeHelpers.GetUninitializedObject(typeof(VehicleInfo))) with { DisplayName = name };

    private static string Text(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }

    private static RaceStatus Status(RacePhase phase, int count, int playerIndex = 0, long step = 20_000, byte laps = 5)
    {
        RaceStatus s = RaceStatus.Initial;
        s.Active = true; s.Phase = phase; s.Count = (byte)count; s.TotalLaps = laps; s.Step = step;
        for (int i = 0; i < count; i++)
        {
            byte participant = i == playerIndex ? (byte)0 : (byte)(i < playerIndex ? i + 1 : i);
            s.Entries[i] = new StandingsEntry { Participant = participant, Position = (byte)(i + 1) };
        }
        return s;
    }

    private static RaceHudComposer Make() => new([Named("Porsche 992 GT3 R"), Named("Audi")], Hz);

    [Fact(DisplayName = "HUD course : position, tour, écart devant et pénalités")]
    public void Basic_texts()
    {
        RaceStatus s = Status(RacePhase.Racing, 9, playerIndex: 2);
        s.Entries[2].LapsCompleted = 1;
        s.Entries[2].GapAheadMs = 1234;
        s.Entries[2].PenaltyMs = 5000;
        s.Entries[2].Warnings = 5;
        RaceHudComposer c = Make();
        c.Compose(in s, true);
        Assert.True(c.Visible);
        Assert.Equal("P3/9", Text(c.Position));
        Assert.Equal("Tour 2/5", Text(c.Lap));
        Assert.Equal("Devant +1,2 s", Text(c.GapAhead));
        Assert.Equal("Pénalités +5 s · limites 2/3", Text(c.Penalty));
    }

    [Fact(DisplayName = "HUD course : « +1 tour », « +2 tours », vide en tête, tour plafonné")]
    public void Gaps_in_laps_and_leader()
    {
        RaceStatus s = Status(RacePhase.Racing, 3, playerIndex: 1);
        s.Entries[1].GapAheadLaps = 1;
        s.Entries[1].LapsCompleted = 9;
        RaceHudComposer c = Make();
        c.Compose(in s, true);
        Assert.Equal("Devant +1 tour", Text(c.GapAhead));
        Assert.Equal("Tour 5/5", Text(c.Lap));
        s.Entries[1].GapAheadLaps = 2;
        c.Compose(in s, true);
        Assert.Equal("Devant +2 tours", Text(c.GapAhead));
        RaceStatus lead = Status(RacePhase.Racing, 3, playerIndex: 0);
        c.Compose(in lead, true);
        Assert.Equal("", Text(c.GapAhead));
        Assert.Equal("", Text(c.Penalty));
    }

    [Fact(DisplayName = "HUD course : joueur arrivé, « Arrivée » et bandeau blanc")]
    public void Finished_player()
    {
        RaceStatus s = Status(RacePhase.Finishing, 3, playerIndex: 0);
        s.PlayerFinishOrder = 1;
        s.LocalFlags = (byte)RaceFlags.Chequered;
        RaceHudComposer c = Make();
        c.Compose(in s, true);
        Assert.Equal("Arrivée", Text(c.Lap));
        Assert.Equal("ARRIVÉE — P1", Text(c.Banner));
        Assert.True(c.BannerVisible);
        Assert.Equal(255, c.BannerColor.R);
        Assert.Equal(255, c.BannerColor.B);
    }

    [Fact(DisplayName = "HUD course : priorités du bandeau")]
    public void Banner_priorities()
    {
        RaceHudComposer c = Make();
        RaceStatus s = Status(RacePhase.Racing, 3, playerIndex: 0, step: 20_000);
        s.Entries[0].Warnings = 4;
        s.LastWarningStep = 19_000;
        s.LastPenaltyStep = 19_500; s.LastPenaltyKind = 1;
        s.LocalFlags = (byte)(RaceFlags.Chequered | RaceFlags.Blue | RaceFlags.Yellow | RaceFlags.Green);

        c.Compose(in s, true);
        Assert.Equal("PÉNALITÉ +5 s — départ anticipé", Text(c.Banner));
        Assert.Equal(255, c.BannerColor.R); Assert.Equal(40, c.BannerColor.G);

        s.LastPenaltyKind = 2;
        c.Compose(in s, true);
        Assert.Equal("PÉNALITÉ +5 s — limites de piste", Text(c.Banner));

        s.LastPenaltyStep = 10_000; // plus de 3 s
        c.Compose(in s, true);
        Assert.Equal("LIMITES DE PISTE — AVERTISSEMENT 1/3", Text(c.Banner));

        s.LastWarningStep = 10_000;
        c.Compose(in s, true);
        Assert.Equal("DRAPEAU À DAMIER", Text(c.Banner));
        s.LocalFlags = (byte)(RaceFlags.Blue | RaceFlags.Yellow | RaceFlags.Green);
        c.Compose(in s, true);
        Assert.Equal("DRAPEAU BLEU", Text(c.Banner));
        s.LocalFlags = (byte)(RaceFlags.Yellow | RaceFlags.Green);
        c.Compose(in s, true);
        Assert.Equal("DRAPEAU JAUNE", Text(c.Banner));
        s.LocalFlags = (byte)RaceFlags.Green;
        c.Compose(in s, true);
        Assert.Equal("DRAPEAU VERT", Text(c.Banner));
        s.LocalFlags = 0;
        c.Compose(in s, true);
        Assert.False(c.BannerVisible);
        Assert.Equal("", Text(c.Banner));
    }

    [Fact(DisplayName = "HUD course : feux visibles en grille, pas de bandeau")]
    public void Lights_on_grid()
    {
        RaceStatus s = Status(RacePhase.Lights, 3);
        s.LightsOn = 3;
        s.LocalFlags = (byte)RaceFlags.Green;
        RaceHudComposer c = Make();
        c.Compose(in s, true);
        Assert.True(c.LightsVisible);
        Assert.Equal(3, c.LightsOn);
        Assert.False(c.BannerVisible);
        s.Phase = RacePhase.Racing;
        c.Compose(in s, true);
        Assert.False(c.LightsVisible);
        Assert.True(c.BannerVisible);
    }

    [Fact(DisplayName = "HUD course : tour du classement, noms, écarts, joueur surligné")]
    public void Standings_tower()
    {
        RaceStatus s = Status(RacePhase.Racing, 4, playerIndex: 1);
        s.Entries[1].GapLeaderMs = 12_345;
        s.Entries[2].GapLeaderLaps = 1;
        s.Entries[3].GapLeaderLaps = 2;
        RaceHudComposer c = Make();
        c.Compose(in s, true);
        Assert.True(c.StandingsVisible);
        Assert.Equal(4, c.StandingsCount);
        Assert.Equal(1, c.StandingsHighlight);
        Assert.Equal(" 1 Porsche 992 GT Tête", Text(c.StandingsLine(0)));
        Assert.Equal(" 2 Vous           +12,3 s", Text(c.StandingsLine(1)));
        Assert.Equal(" 3 Audi           +1 tour", Text(c.StandingsLine(2)));
        Assert.Equal(" 4 IA 3           +2 tours", Text(c.StandingsLine(3)));
        c.Compose(in s, false);
        Assert.False(c.StandingsVisible);
        Assert.Equal(255, c.StandingsHighlight);
    }

    [Fact(DisplayName = "HUD course : joueur au-delà de la 10e place, sa ligne remplace la dernière")]
    public void Player_beyond_tenth()
    {
        RaceStatus s = Status(RacePhase.Racing, 14, playerIndex: 12);
        RaceHudComposer c = Make();
        c.Compose(in s, true);
        Assert.Equal(10, c.StandingsCount);
        Assert.Equal(9, c.StandingsHighlight);
        Assert.StartsWith("13 Vous", Text(c.StandingsLine(9)));
        Assert.StartsWith(" 9 ", Text(c.StandingsLine(8)));
    }

    [Fact(DisplayName = "HUD course : partie libre, tout est vide")]
    public void Free_play_is_empty()
    {
        RaceHudComposer c = Make();
        RaceStatus s = RaceStatus.Initial;
        c.Compose(in s, true);
        Assert.False(c.Visible);
        Assert.Equal("", Text(c.Position));
        Assert.False(c.StandingsVisible);
        Assert.False(c.LightsVisible);
    }

    [Fact(DisplayName = "HUD course : composition sans allocation")]
    public void Compose_allocates_nothing()
    {
        RaceStatus s = Status(RacePhase.Racing, 14, playerIndex: 12);
        s.Entries[12].GapAheadMs = 4321; s.Entries[12].PenaltyMs = 5000; s.Entries[12].Warnings = 2;
        s.LocalFlags = (byte)RaceFlags.Yellow;
        RaceHudComposer c = Make();
        for (int i = 0; i < 20; i++) c.Compose(in s, true);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) c.Compose(in s, true);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated == 0, $"{allocated} octets alloués sur 1 000 compositions");
    }
}
