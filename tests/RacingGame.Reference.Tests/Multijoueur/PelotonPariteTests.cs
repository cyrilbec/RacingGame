using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 136, mesure 2 (contrat-mesures.md) : peloton de 8 IA et d'un joueur piloté par l'IA, Porsche Cup, 1 000 Hz, sans contact. Les temps au tour
/// figés sont la référence de non-régression de tous les prompts suivants (±0,5 %). Les exécutions d'un cas tournent en parallèle, sans partage d'état.
/// </summary>
public sealed class PelotonPariteTests
{
    private const double Tolerance = .005;

    // Temps de chaque tour par voiture (0 : joueur, puis les 8 adversaires), en secondes.
    private static readonly double[][] OvalLaps =
    [
        [36.372, 33.164, 33.159], [36.803, 33.180, 33.175], [35.664, 33.182, 33.178],
        [35.454, 33.183, 33.180], [35.682, 33.171, 33.165], [36.804, 33.173, 33.171],
        [36.412, 33.180, 33.177], [35.451, 33.184, 33.180], [35.474, 33.181, 33.175],
    ];

    private static readonly double[][] SebringLaps =
    [
        [149.108, 144.130], [148.005, 143.922], [148.437, 143.758],
        [146.263, 144.105], [147.829, 144.080], [146.199, 144.133],
        [147.456, 144.207], [149.360, 144.062], [147.361, 144.253],
    ];

    private static (PelotonScenarios.Result First, PelotonScenarios.Result Second) Twice(Func<StageSetup> stage, int laps)
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        var configuration = HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
        StageSetup setup = stage();
        _ = AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs);
        Task<PelotonScenarios.Result> first = Task.Run(() => PelotonScenarios.Run(configuration, TestVehicles.ReferenceId, specs, setup, laps));
        Task<PelotonScenarios.Result> second = Task.Run(() => PelotonScenarios.Run(configuration, TestVehicles.ReferenceId, specs, setup, laps));
        return (first.GetAwaiter().GetResult(), second.GetAwaiter().GetResult());
    }

    private static readonly Lazy<(PelotonScenarios.Result First, PelotonScenarios.Result Second)> Oval = new(() => Twice(() => SyntheticStage.Oval(), 3));
    private static readonly Lazy<(PelotonScenarios.Result First, PelotonScenarios.Result Second)> Sebring = new(() => Twice(() => SebringFixture.Stage.Value, 2));

    private static void VerifyLaps(PelotonScenarios.Result result, double[][] expected)
    {
        Assert.Equal(0, result.CarContacts);
        Assert.Equal(expected.Length, result.LapSeconds.Length);
        for (int car = 0; car < expected.Length; car++)
        {
            Assert.Equal(expected[car].Length, result.LapSeconds[car].Length);
            for (int lap = 0; lap < expected[car].Length; lap++)
                Assert.True(Math.Abs(result.LapSeconds[car][lap] - expected[car][lap]) <= Tolerance * expected[car][lap],
                    $"voiture {car}, tour {lap + 1} : attendu {expected[car][lap]:F3} s ±0,5 %, obtenu {result.LapSeconds[car][lap]:F3} s");
        }
    }

    [Fact(DisplayName = "peloton : ovale, 3 tours, temps au tour de chaque voiture figés (±0,5 %), aucun contact")]
    public void Peloton_OvaleTempsAuTour() => VerifyLaps(Oval.Value.First, OvalLaps);

    [Fact(DisplayName = "peloton : ovale, deux exécutions identiques au bit près (poses de toutes les voitures à chaque pas)")]
    public void Peloton_OvaleReproductibleAuBit() => Assert.Equal(Oval.Value.First.Fingerprint, Oval.Value.Second.Fingerprint);

    [Fact(DisplayName = "peloton : Sebring, 2 tours, temps au tour de chaque voiture figés (±0,5 %), aucun contact")]
    public void Peloton_SebringTempsAuTour() => VerifyLaps(Sebring.Value.First, SebringLaps);

    [Fact(DisplayName = "peloton : Sebring, deux exécutions identiques au bit près (poses de toutes les voitures à chaque pas)")]
    public void Peloton_SebringReproductibleAuBit() => Assert.Equal(Sebring.Value.First.Fingerprint, Sebring.Value.Second.Fingerprint);
}
