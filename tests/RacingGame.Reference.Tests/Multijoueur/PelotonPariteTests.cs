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
        [36.373, 32.996, 32.990], [36.797, 33.020, 33.020], [35.648, 33.024, 33.018],
        [35.429, 33.013, 33.009], [35.648, 32.998, 32.995], [36.783, 33.013, 33.011],
        [36.399, 33.023, 33.020], [35.428, 33.013, 33.007], [35.431, 33.009, 33.005],
    ];

    private static readonly double[][] SebringLaps =
    [
        [147.610, 142.515], [146.764, 142.406], [146.936, 142.629],
        [145.000, 142.549], [146.728, 142.580], [144.820, 142.405],
        [146.588, 142.509], [147.550, 142.498], [146.316, 142.542],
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
