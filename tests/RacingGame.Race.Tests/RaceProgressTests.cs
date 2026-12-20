using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

public sealed class RaceProgressTests
{
    private const int Hz = 400;

    private static long ToStart(RaceRig rig, params (int Car, double Progress)[] grid)
    {
        long start = rig.Director.StartStep;
        for (long s = 1; s <= start; s++) rig.Step(s, grid);
        return start;
    }

    [Fact(DisplayName = "progression : cas du contrat, départ en retrait, ligne, tour complet et recul sur la ligne")]
    public void Progress_ContractCases()
    {
        RaceRig rig = new(3, Hz);
        double length = rig.Length;
        long step = ToStart(rig, (1, -40));
        Assert.Equal(-40, rig.Director.ProgressOf(1), 0.05);
        Assert.Equal(0, rig.Director.LapsOf(1));

        void Go(double progress) => rig.Step(++step, (1, progress));
        Go(-0.1);
        Assert.Equal(-0.1, rig.Director.ProgressOf(1), 0.05);
        Go(0.1);
        Assert.Equal(0.1, rig.Director.ProgressOf(1), 0.05);
        Assert.Equal(0, rig.Director.LapsOf(1));
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.LapCompleted);

        for (double p = 0.1; p < length - 100; p += 100) Go(p);
        Go(length - 0.1);
        Assert.Equal(length - 0.1, rig.Director.ProgressOf(1), 0.05);
        Assert.Equal(0, rig.Director.LapsOf(1));
        Go(length + 0.2);
        Assert.Equal(1, rig.Director.LapsOf(1));
        Assert.Single(rig.Events, e => e.Kind == RaceEventKind.LapCompleted && e.Subject == 1 && e.Value == 1 && e.Step == step);

        Go(length - 0.2);
        Assert.Equal(length - 0.2, rig.Director.ProgressOf(1), 0.05);
        Assert.Equal(1, rig.Director.LapsOf(1));
        Go(length + 0.3);
        Assert.Single(rig.Events, e => e.Kind == RaceEventKind.LapCompleted);
    }

    [Fact(DisplayName = "progression : départ de l'autre côté de la couture, wrapHalf ramène la distance dans [-L/2, L/2]")]
    public void Progress_WrapHalfAcrossTheSeam()
    {
        RaceRig rig = new(3, Hz, startStation: 900f);
        // Une voiture à la station 100, la ligne à 900 : d = -800 donne L - 800 (200 pour L = 1 000).
        rig.Director.Observe(1, rig.At(rig.Length - 800));
        Assert.Equal(rig.Length - 800, rig.Director.ProgressOf(1), 0.05);
        rig.Director.Observe(1, rig.At(rig.Length - 800 + 300));
        Assert.Equal(rig.Length - 800 + 300, rig.Director.ProgressOf(1), 0.05);
    }

    [Fact(DisplayName = "progression : aucun tour compté avant les feux ni en partie libre")]
    public void Progress_NoLapsOutsideTheRace()
    {
        RaceRig rig = new(3, Hz);
        for (long s = 1; s <= 300; s++) rig.Step(s, (1, s % 2 == 0 ? 0.5 : rig.Length - 3));
        Assert.Equal(0, rig.Director.LapsOf(1));
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.LapCompleted);

        RaceRig free = new(0, Hz);
        for (long s = 1; s <= 1500; s++) free.Step(s, (1, s * 3.0));
        Assert.Null(free.Director.Standings);
        Assert.Equal(0, free.StandingsSeen);
        Assert.Equal([(RaceEventKind.Started, 1L, 255, 0)], free.Events);
    }

    [Fact(DisplayName = "repères : B atteint le repère de 200 m 1 250 ms après A à 1 000 Hz")]
    public void Marks_GapInMilliseconds()
    {
        RaceRig rig = new(3, 1000);
        long start = ToStart(rig, (1, -1), (2, -2));
        Assert.Equal(7000, start);
        for (long s = start + 1; s <= 11300; s++)
        {
            double a = s < 10000 ? -1 : s == 10000 ? 200.5 : 230;
            double b = s < 11250 ? -2 : 200.5;
            rig.Step(s, (1, a), (2, b));
        }
        RaceRig.Snapshot last = rig.Standings[^1];
        Assert.Equal(11300, last.Step);
        Assert.Equal(1, last.Entries[0].Participant);
        Assert.Equal(2, last.Entries[1].Participant);
        Assert.Equal(1250, last.Entries[1].GapAheadMs);
        Assert.Equal(1250, last.Entries[1].GapLeaderMs);
        Assert.Equal(0, last.Entries[1].GapAheadLaps);
    }

    [Fact(DisplayName = "repères : une voiture à plus d'un tour est donnée en tours, sans millisecondes")]
    public void Marks_LapsGap()
    {
        RaceRig rig = new(5, Hz);
        long start = ToStart(rig, (1, -1), (2, -2));
        double length = rig.Length;
        long step = start;
        double target = 1.3 * length;
        for (double p = 0; p < target; p += 0.4 * length) rig.Step(++step, (1, p), (2, 0.2 * length));
        rig.Step(++step, (1, target), (2, 0.2 * length));
        while (step % 40 != 0) rig.Step(++step, (1, target), (2, 0.2 * length));
        RaceRig.Snapshot last = rig.Standings[^1];
        Assert.Equal(1, last.Entries[1].GapAheadLaps);
        Assert.Equal(0, last.Entries[1].GapAheadMs);
        Assert.Equal(1, last.Entries[0].LapsCompleted);
    }
}
