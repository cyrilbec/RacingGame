using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Drapeaux calculés pour chaque participant et données de course de la vue (contrat-course.md, § 6 ; plan 144).</summary>
public sealed class RaceFlagsParParticipantTests
{
    private const int Hz = 400;

    private static long ToStart(RaceRig rig, params (int Car, double Progress)[] grid)
    {
        long start = rig.Director.StartStep;
        for (long s = 1; s <= start; s++) rig.Step(s, grid);
        return start;
    }

    // Le joueur à 0 roule, la voiture 2 est arrêtée 100 m devant lui, la voiture 1 roule 200 m devant lui (donc devant la voiture 2).
    private static (RaceRig Rig, long Last) YellowScene()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (0, 0), (1, 200), (2, 100));
        long s = start;
        for (int k = 0; k < 3 * Hz; k++) rig.StepFull(++s, (0, 0, 30f, 0f), (1, 200, 30f, 0f), (2, 100, 0f, 0f));
        return (rig, s);
    }

    [Fact(DisplayName = "drapeaux par participant : le jaune est pour la voiture qui suit l'arrêtée, pas pour celle qui la précède")]
    public void Yellow_IsSeenByTheCarsBehindTheStoppedOne()
    {
        (RaceRig rig, _) = YellowScene();
        Assert.Equal(RaceFlags.Yellow, rig.Director.FlagsOf(0) & RaceFlags.Yellow);
        Assert.Equal(RaceFlags.None, rig.Director.FlagsOf(1) & RaceFlags.Yellow);
        Assert.Equal(RaceFlags.None, rig.Director.FlagsOf(2) & RaceFlags.Yellow);
    }

    [Fact(DisplayName = "drapeaux par participant : celui du participant 0 est celui du classement")]
    public void ParticipantZero_MatchesTheStandings()
    {
        (RaceRig rig, long last) = YellowScene();
        rig.Standings.Clear();
        // The standings are published at a lower rate than the steps: one second is enough for the next one.
        for (int k = 1; k <= Hz && rig.Standings.Count == 0; k++) rig.StepFull(last + k, (0, 0, 30f, 0f), (1, 200, 30f, 0f), (2, 100, 0f, 0f));
        Assert.NotEmpty(rig.Standings);
        Assert.Equal(rig.Standings[^1].Flags, (byte)rig.Director.FlagsOf(0));
    }

    [Fact(DisplayName = "vue de course : le directeur pose phase, drapeaux, distance, place et arrivée de chaque participant")]
    public void FillRaceView_WritesTheRaceOfEachParticipant()
    {
        (RaceRig rig, long last) = YellowScene();
        RaceView view = new(1000f, true);
        view.Set(0, new RaceViewCar(true, true, 0f, 0f, 0f, 0f, 2.3f, 1f, 0f, 0f));
        rig.Director.FillRaceView(view, last + 1);
        Assert.Equal(RacePhase.Racing, view.Phase);
        Assert.Equal(RaceFlags.Yellow, view.Race(0).Flags & RaceFlags.Yellow);
        Assert.Equal(RaceFlags.None, view.Race(1).Flags & RaceFlags.Yellow);
        Assert.Equal(rig.Director.ProgressOf(1), view.Race(1).ProgressMeters);
        Assert.Equal(1, view.Race(1).Position);
        Assert.Equal(2, view.Race(2).Position);
        Assert.Equal(3, view.Race(0).Position);
        Assert.False(view.Race(0).Finished);
        Assert.Equal(0, view.Race(5).Position);
    }
}
