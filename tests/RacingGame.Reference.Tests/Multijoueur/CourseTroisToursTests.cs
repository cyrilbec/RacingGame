using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 137, prompt 04 (contrat-directeur.md, « Tests ») : Sebring, 8 IA, 3 tours, 1 000 Hz, joueur piloté par <c>AiDriver</c>. Référence du chantier :
/// ni ce scénario ni ses seuils ne changent après ce prompt.
/// </summary>
public sealed class CourseTroisToursTests
{
    private static readonly Lazy<CourseTroisToursScenarios.Result> Race = new(() =>
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        var configuration = HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
        CourseTroisToursScenarios.Result result = CourseTroisToursScenarios.Run(configuration, TestVehicles.ReferenceId, specs, SebringFixture.Stage.Value);
        Report(result);
        return result;
    });

    private static void Report(CourseTroisToursScenarios.Result r)
    {
        double hz = r.Hz;
        Console.WriteLine($"  ~ COURSE 3 tours : départ au pas {r.StartStep}, RaceOver au pas {r.EndStep}, durée {(r.EndStep - r.StartStep) / hz:F1} s");
        Console.WriteLine($"  ~ ordre final : {string.Join(", ", r.Final.Select(e => $"{e.Participant} (+{e.PenaltyMs} ms)"))}");
        Console.WriteLine($"  ~ dérive de grille {r.MaxGridDriftMeters:F4} m, {r.AllocatedBytes} octet(s) alloué(s) entre S et la fin");
    }

    [Fact(DisplayName = "course 3 tours : aucune IA ne dépasse 0,01 m de sa pose de grille avant S + 1")]
    public void Grid_HeldUntilTheLightsGoOut() => Assert.True(Race.Value.MaxGridDriftMeters <= 0.01, $"dérive {Race.Value.MaxGridDriftMeters:F4} m");

    [Fact(DisplayName = "course 3 tours : feux aux pas 2 000 à 6 000, extinction au pas 7 000")]
    public void Lights_FollowTheContract()
    {
        CourseTroisToursScenarios.Result r = Race.Value;
        for (int k = 1; k <= 5; k++)
            Assert.Contains(r.Events, e => e.Kind == RaceEventKind.LightOn && e.Value == k && e.Step == 1000 * (k + 1));
        Assert.Contains(r.Events, e => e.Kind == RaceEventKind.LightsOut && e.Step == 7000);
        Assert.Equal(7000, r.StartStep);
    }

    [Fact(DisplayName = "course 3 tours : toutes les voitures arrivent, Finished émis une fois par voiture, ordre 1 à 9")]
    public void EveryCarFinishesOnce()
    {
        CourseTroisToursScenarios.Result r = Race.Value;
        var finished = r.Events.Where(e => e.Kind == RaceEventKind.Finished).ToArray();
        Assert.Equal(9, finished.Length);
        Assert.Equal(Enumerable.Range(0, 9), finished.Select(e => e.Subject).Order());
        Assert.Equal(Enumerable.Range(1, 9), finished.Select(e => e.Value));
        Assert.Single(r.Events, e => e.Kind == RaceEventKind.Chequered);
        Assert.Single(r.Events, e => e.Kind == RaceEventKind.RaceOver);
        for (int car = 0; car < 9; car++)
            Assert.Equal(3, r.Events.Count(e => e.Kind == RaceEventKind.LapCompleted && e.Subject == car));
    }

    [Fact(DisplayName = "course 3 tours : classement final trié par tours, puis par temps d'arrivée plus pénalités")]
    public void FinalOrder_FollowsTheRule()
    {
        CourseTroisToursScenarios.Result r = Race.Value;
        Assert.Equal(RacePhase.Finished, r.FinalPhase);
        Assert.Equal(9, r.Final.Length);
        double Key(StandingsEntry e) => r.Events.Single(x => x.Kind == RaceEventKind.Finished && x.Subject == e.Participant).Step / (double)r.Hz + e.PenaltyMs / 1000.0;
        for (int i = 0; i < r.Final.Length; i++)
        {
            Assert.Equal(i + 1, r.Final[i].Position);
            Assert.Equal(1, r.Final[i].Finished);
            if (i > 0) Assert.True(r.Final[i - 1].LapsCompleted > r.Final[i].LapsCompleted || Key(r.Final[i - 1]) <= Key(r.Final[i]),
                $"position {i} : {Key(r.Final[i - 1]):F3} s avant {Key(r.Final[i]):F3} s");
        }
    }

    [Fact(DisplayName = "course 3 tours : 0 octet alloué entre S et la fin, aucun classement perdu")]
    public void NoAllocationAfterTheStart()
    {
        Assert.Equal(0, Race.Value.AllocatedBytes);
        Assert.Equal(0, Race.Value.DroppedStandings);
    }
}
