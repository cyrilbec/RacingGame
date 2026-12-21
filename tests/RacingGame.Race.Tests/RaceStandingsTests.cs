using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

[Collection("Allocations")]
public sealed class RaceStandingsTests
{
    private const int Hz = 400;

    // Trois voitures sur deux tours ; les sauts restent sous L / 2. Retourne le pas du dernier pas joué.
    private static long PlayRace(RaceRig rig, long untilStep = long.MaxValue, Action<long>? before = null)
    {
        double l = rig.Length;
        (int, double)[] grid = [(0, -10), (1, -12), (2, -14)];
        long start = rig.Director.StartStep;
        for (long s = 1; s <= start; s++) rig.Step(s, grid);
        long S = start;
        (long Step, (int, double)[] Poses)[] plan =
        [
            (S + 1, [(1, .4 * l), (2, .3 * l), (0, .2 * l)]),
            (S + 2, [(1, .8 * l), (2, .6 * l), (0, .4 * l)]),
            (S + 3, [(1, 1.2 * l), (2, .9 * l), (0, .6 * l)]),
            (S + 4, [(1, 1.6 * l), (2, 1.3 * l), (0, .9 * l)]),
            (S + 5, [(1, 2.0 * l + 1), (2, 1.7 * l), (0, 1.2 * l)]),
            (S + 6, [(1, 2.0 * l + 2), (2, 2.05 * l), (0, 1.6 * l)]),
            (S + 7, [(1, 2.0 * l + 3), (2, 2.05 * l + 1), (0, 2.02 * l)]),
        ];
        foreach ((long step, (int, double)[] poses) in plan)
        {
            if (step > untilStep) break;
            before?.Invoke(step);
            rig.Step(step, poses);
        }
        return start + 7;
    }

    private static int[] Order(RaceRig.Snapshot snapshot) => [.. snapshot.Entries.Select(e => (int)e.Participant)];

    [Fact(DisplayName = "classement : en grille par progression décroissante, en course les arrivées d'abord, damier, arrivées et RaceOver")]
    public void Race_LiveStandingsAndFinish()
    {
        RaceRig rig = new(2, Hz);
        PlayRace(rig);

        long start = rig.Director.StartStep;
        Assert.Equal(2800, start);
        // Grille : P décroissant, 0 devant (-10), puis 1, puis 2.
        RaceRig.Snapshot grid = rig.Standings.First(s => s.Step == 2400);
        Assert.Equal(RacePhase.Lights, grid.Phase);
        Assert.Equal(5, grid.LightsOn);
        Assert.Equal([0, 1, 2], Order(grid));
        Assert.Equal(-1, grid.ChequeredStep);

        List<(RaceEventKind Kind, long Step, int Subject, int Value)> race = [.. rig.Events.Where(e => e.Step > start)];
        Assert.Equal(
        [
            (RaceEventKind.LapCompleted, (start + 3), 1, 1),
            (RaceEventKind.LapCompleted, (start + 4), 2, 1),
            (RaceEventKind.LapCompleted, (start + 5), 0, 1),
            (RaceEventKind.LapCompleted, (start + 5), 1, 2),
            (RaceEventKind.Chequered, (start + 5), 1, 0),
            (RaceEventKind.Finished, (start + 5), 1, 1),
            (RaceEventKind.LapCompleted, (start + 6), 2, 2),
            (RaceEventKind.Finished, (start + 6), 2, 2),
            (RaceEventKind.LapCompleted, (start + 7), 0, 2),
            (RaceEventKind.Finished, (start + 7), 0, 3),
            (RaceEventKind.RaceOver, (start + 7), 255, 0),
        ], race);

        RaceRig.Snapshot s704 = rig.Standings.Last(s => s.Step < start + 4);
        Assert.Equal(RacePhase.Racing, s704.Phase);
        RaceRig.Snapshot s705 = rig.Standings.Single(s => s.Step == start + 5);
        Assert.Equal(RacePhase.Finishing, s705.Phase);
        Assert.Equal(start + 5, s705.ChequeredStep);
        Assert.Equal([1, 2, 0], Order(s705));
        Assert.Equal(1, s705.Entries[0].Finished);
        Assert.Equal(0, s705.Entries[1].Finished);

        RaceRig.Snapshot final = rig.Standings.Single(s => s.Step == start + 7);
        Assert.Equal(RacePhase.Finished, final.Phase);
        Assert.Equal([1, 2, 0], Order(final));
        Assert.All(final.Entries, e => Assert.Equal(1, e.Finished));
        Assert.Equal(1, final.Entries[0].Position);
        Assert.Equal(2, final.Entries[0].LapsCompleted);
        // Écart à l'arrivée du leader : 1 pas à 100 Hz = 10 ms pour la deuxième, 20 ms pour la troisième.
        Assert.Equal(2, final.Entries[1].GapLeaderMs);
        Assert.Equal(5, final.Entries[2].GapLeaderMs);
        Assert.Equal(2, final.Entries[2].GapAheadMs);
        Assert.Equal(0, rig.Standings.Count(s => s.Step > start + 7));
    }

    [Fact(DisplayName = "classement final : les pénalités injectées reclassent les arrivées de même tour")]
    public void Final_PenaltiesReorder()
    {
        RaceRig rig = new(2, Hz);
        PlayRace(rig, before: step =>
        {
            if (step == rig.Director.StartStep + 7)
            {
                rig.Director.AddPenaltyMs(1, 5000);
                rig.Director.AddWarning(1);
            }
        });
        RaceRig.Snapshot final = rig.Standings.Single(s => s.Step == rig.Director.StartStep + 7);
        // Arrivées aux pas S + 5 (1, plus 5 s), S + 6 (2) et S + 7 (0).
        Assert.Equal([2, 0, 1], Order(final));
        Assert.Equal(5000, final.Entries.Single(e => e.Participant == 1).PenaltyMs);
        Assert.Equal(1, final.Entries.Single(e => e.Participant == 1).Warnings);
    }

    [Fact(DisplayName = "classement final : plus de tours d'abord, puis les non-arrivées par progression")]
    public void Final_LapsThenProgress()
    {
        RaceRig rig = new(1, Hz);
        double l = rig.Length;
        (int, double)[] grid = [(0, -10), (1, -12), (2, -14), (3, -16)];
        for (long s = 1; s <= rig.Director.StartStep; s++) rig.Step(s, grid);
        long step = rig.Director.StartStep;
        // 1 prend le damier ; 2 finit au tour suivant ; 0 et 3 ne finissent pas avant la fin du délai.
        rig.Step(++step, (1, .4 * l), (2, .3 * l), (0, .2 * l), (3, .1 * l));
        rig.Step(++step, (1, .8 * l), (2, .6 * l), (0, .4 * l), (3, .2 * l));
        rig.Step(++step, (1, 1.1 * l), (2, .9 * l), (0, .6 * l), (3, .3 * l));
        Assert.Equal(RacePhase.Finishing, rig.Director.Phase);
        rig.Step(++step, (1, 1.1 * l), (2, 1.2 * l), (0, .6 * l), (3, .3 * l));
        Assert.Equal(RacePhase.Finishing, rig.Director.Phase);
        long chequered = rig.Events.Single(e => e.Kind == RaceEventKind.Chequered).Step;
        while (rig.Director.Phase == RacePhase.Finishing)
            rig.Step(++step, (1, 1.1 * l), (2, 1.2 * l), (0, .6 * l), (3, .3 * l));
        Assert.Equal(chequered + 120 * Hz, step);
        RaceRig.Snapshot final = rig.Standings.Last();
        Assert.Equal(RacePhase.Finished, final.Phase);
        Assert.Equal([1, 2, 0, 3], Order(final));
        Assert.Equal(1, rig.Events.Count(e => e.Kind == RaceEventKind.RaceOver));
    }

    [Fact(DisplayName = "classement : égalité de progression départagée par l'identifiant")]
    public void Standings_TieBreakById()
    {
        RaceRig rig = new(2, Hz);
        for (long s = 1; s <= 80; s++) rig.Step(s, (3, -10), (1, -10), (2, -10), (0, -10));
        Assert.Equal([0, 1, 2, 3], Order(rig.Standings[^1]));
    }

    [Fact(DisplayName = "classement : tri, remplissage et envoi sans allocation en course")]
    public void Standings_NoAllocationInTheStep()
    {
        RaceRig rig = new(3, 1000);
        System.Numerics.Vector2[] grid = [.. Enumerable.Range(0, 8).Select(i => rig.At(-5 - i))];
        System.Numerics.Vector2[] racing = [.. new double[] { 5, 4, 3, 2, 1, .5, .2, .1 }.Select(rig.At)];
        for (long s = 1; s <= 7000; s++) rig.StepRaw(s, grid);
        rig.Record = false;
        for (long s = 7001; s <= 7500; s++) rig.StepRaw(s, racing);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (long s = 7501; s <= 9500; s++) rig.StepRaw(s, racing);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(rig.StandingsSeen >= 20);
        Assert.True(allocated <= 0, $"{allocated} octets alloués");
    }
}
