using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Session.Tests.Race;

/// <summary>Vue de course, anneau et écarts (contrat-vue.md, § 5 ; plan 142, scénario U1).</summary>
public sealed class RaceViewTests
{
    private static RaceViewCar At(float station) => new(true, false, station, 0f, 0f, 0f, 2.3f, 1f, 0f, 0f);

    private static RaceView Ring(float length, bool loop)
    {
        RaceView view = new(length, loop);
        view.Set(3, At(900f));
        view.Set(1, At(10f));
        view.Set(2, At(500f));
        view.Set(4, At(10f));
        view.Seal();
        return view;
    }

    [Fact(DisplayName = "vue de course : l'anneau se range par station, ex æquo par indice")]
    public void Seal_SortsByStationThenId()
    {
        RaceView view = Ring(1000f, true);
        Assert.Equal(4, view.Count);
        Assert.Equal([1, 4, 2, 3], new[] { view.IdAtRank(0), view.IdAtRank(1), view.IdAtRank(2), view.IdAtRank(3) });
        Assert.Equal(3, view.RankOf(3));
        Assert.Equal(1, view.IdAtRank(0));
        Assert.Equal(-1, view.RankOf(9));
        Assert.False(view.Car(9).Present);
        Assert.True(view.Car(3).Present);
    }

    [Fact(DisplayName = "vue de course : écarts modulo la longueur sur un circuit fermé")]
    public void GapAhead_WrapsOnALoop()
    {
        RaceView view = Ring(1000f, true);
        Assert.Equal(110f, view.GapAhead(3, 1), 1e-3f);
        Assert.Equal(-110f, view.GapAhead(1, 3), 1e-3f);
        Assert.Equal(-490f, view.GapAhead(2, 1), 1e-3f);
        Assert.Equal(490f, view.GapAhead(1, 2), 1e-3f);
        Assert.Equal(0f, view.GapAhead(1, 4), 1e-3f);
    }

    [Fact(DisplayName = "vue de course : à mi-tour l'écart vaut +L/2 dans les deux sens")]
    public void GapAhead_HalfALapIsPositiveBothWays()
    {
        RaceView view = new(1000f, true);
        view.Set(1, At(0f));
        view.Set(2, At(500f));
        view.Seal();
        Assert.Equal(500f, view.GapAhead(1, 2), 1e-3f);
        Assert.Equal(500f, view.GapAhead(2, 1), 1e-3f);
    }

    [Fact(DisplayName = "vue de course : parcours ouvert, différence simple")]
    public void GapAhead_OpenCourseIsPlainDifference()
    {
        RaceView view = Ring(1000f, false);
        Assert.Equal(-890f, view.GapAhead(3, 1), 1e-3f);
        Assert.Equal(890f, view.GapAhead(1, 3), 1e-3f);
    }

    [Fact(DisplayName = "vue de course : Clear vide la vue, les données de course et la phase")]
    public void Clear_EmptiesEverything()
    {
        RaceView view = Ring(1000f, true);
        view.SetRace(2, new RaceViewRace(RaceFlags.Yellow, 123.0, 2, true));
        view.Phase = RacePhase.Racing;
        view.BuiltAtStep = 40;
        Assert.Equal(2, view.Race(2).Position);
        view.Clear();
        Assert.Equal(0, view.Count);
        for (int i = 0; i < RaceView.Capacity; i++)
        {
            Assert.False(view.Car(i).Present);
            Assert.Equal(-1, view.RankOf(i));
            Assert.Equal(default, view.Race(i));
        }
        Assert.Equal(RacePhase.Free, view.Phase);
        Assert.Equal(-1, view.IdAtRank(0));
        Assert.Equal(40, view.BuiltAtStep);
    }

    [Fact(DisplayName = "vue de course : Set force la présence, BuiltAtStep vaut -1 au départ")]
    public void Set_ForcesPresence()
    {
        RaceView view = new(1000f, true);
        Assert.Equal(-1, view.BuiltAtStep);
        view.Set(5, At(1f) with { Present = false });
        Assert.True(view.Car(5).Present);
    }

    [Fact(DisplayName = "vue de course : la voisinée se lit par rang modulo le nombre de voitures")]
    public void Neighbours_AreReadByRankModuloCount()
    {
        RaceView view = Ring(1000f, true);
        int rank = view.RankOf(3);
        Assert.Equal(1, view.IdAtRank((rank + 1) % view.Count));
        Assert.Equal(2, view.IdAtRank((rank - 1 + view.Count) % view.Count));
    }

    [Fact(DisplayName = "vue de course : un nouveau Seal garde l'ordre précédent et range les dépassements")]
    public void Seal_AfterOvertake_SortsAgain()
    {
        RaceView view = Ring(1000f, true);
        view.Clear();
        view.Set(3, At(900f));
        view.Set(1, At(600f));
        view.Set(2, At(500f));
        view.Set(4, At(10f));
        view.Seal();
        Assert.Equal([4, 2, 1, 3], new[] { view.IdAtRank(0), view.IdAtRank(1), view.IdAtRank(2), view.IdAtRank(3) });
        view.Clear();
        view.Set(2, At(500f));
        view.Set(6, At(700f));
        view.Seal();
        Assert.Equal(2, view.Count);
        Assert.Equal(0, view.RankOf(2));
        Assert.Equal(1, view.RankOf(6));
    }

    [Fact(DisplayName = "vue de course : Set, Seal et lectures n'allouent pas")]
    public void SetSealAndReads_DoNotAllocate()
    {
        RaceView view = Ring(1000f, true);
        float sum = 0f;
        void Pass(int pass)
        {
            view.Clear();
            for (int id = 0; id < 20; id++) view.Set(id, At((id * 137 + pass) % 1000));
            view.SetRace(3, new RaceViewRace(RaceFlags.Green, 1.0, 1, false));
            view.Seal();
            sum += view.GapAhead(3, 7) + view.Car(2).StationMeters + view.RankOf(4) + view.IdAtRank(1) + view.Race(3).Position;
        }
        Pass(0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int pass = 1; pass <= 50; pass++) Pass(pass);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated == 0, $"allocation {allocated} o ({sum})");
    }
}
