using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/RealtimeAdversaireChecks.cs (plan 127).</summary>
public sealed class RealtimeAdversaireTests
{
    [Fact(DisplayName = "trafic : contenu (joueur puis adversaires), nouvel essai et file pleine comptée")]
    public void WildlifeTrafficScenarios_ContentAndRetry()
    {
        WildlifeTrafficScenarios.ContentAndRetry(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "adversaires : solo identique (0 adversaire, liste vide, empreinte et état de la session)")]
    public void AdversairesScenarios_SoloIdentical()
    {
        AdversairesScenarios.SoloIdentical(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }

    [Fact(DisplayName = "adversaires parallèles : identiques au bit à la série (30 adversaires IA, circuit, gomme et eau sous pluie, 2 000 Hz, 3 s)")]
    public void ParallelismeScenarios_BitIdentical()
    {
        ParallelismeScenarios.BitIdentical(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }

    [Fact(DisplayName = "adversaires parallèles : identiques au bit à la série (31 adversaires IA dont un hors route, série forcée, mêmes conditions)")]
    public void ParallelismeScenarios_BitIdenticalOffRoad()
    {
        ParallelismeScenarios.BitIdenticalOffRoad(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }
}
