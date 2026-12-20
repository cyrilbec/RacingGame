using RacingGame.Harness;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Piste;

/// <summary>Plan 136, prompt 06 : effets de piste des autres voitures livrés par la connexion (contrat-piste.md).</summary>
public sealed class EffetsPisteTests
{
    [Fact(DisplayName = "effets de piste : 8 IA sous la pluie, 20 s, effets appliqués, deux exécutions et la série identiques au bit près, sans débordement")]
    public void EffetsPiste_HuitIaSousLaPluie()
    {
        PisteEffetsScenarios.EightOpponentsRain(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId,
            TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }
}

/// <summary>Mesure d'allocation : jamais en parallèle avec un autre test.</summary>
[Collection("Allocations")]
public sealed class EffetsPisteAllocationsTests
{
    [Fact(DisplayName = "effets de piste : aucune allocation dans le pas avec 8 IA sous la pluie (livraisons et observateur compris)")]
    public void EffetsPiste_NoAllocation()
    {
        PisteEffetsScenarios.NoAllocation(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId,
            TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }
}
