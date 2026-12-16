using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles portés de Registres/TracksideChecks.cs (plan 126).</summary>
public sealed class TracksideTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "barrières pneus : manifeste et repli")]
    public void TireBarrierScenarios_Manifest()
    {
        TireBarrierScenarios.Manifest(Path.Combine(Stages, "sebring"));
    }

    [Fact(DisplayName = "barrières pneus : couverture dernier virage Sebring")]
    public void TireBarrierCoverageScenarios_SebringLastTurn()
    {
        TireBarrierCoverageScenarios.SebringLastTurn(Path.Combine(Stages, "sebring"));
    }

    [Fact(DisplayName = "barrières pneus : aucun rejet au chargement")]
    public void TireBarrierCoverageScenarios_NoRejectedEntry()
    {
        TireBarrierCoverageScenarios.NoRejectedEntry(Stages);
    }

    [Fact(DisplayName = "choc pneus : ChocPneus")]
    public void ChocPneusScenarios_Run()
    {
        ChocPneusScenarios.Run(Path.Combine(Stages, "sebring"), HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "barrières pneus : TireBarrierCullingFingerprint")]
    public void TireBarrierCullingScenarios_Fingerprint()
    {
        TireBarrierCullingScenarios.Fingerprint(Stages, HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "barrières pneus : TireBarrierOptionOff")]
    public void TireBarrierOptionScenarios_Off()
    {
        TireBarrierOptionScenarios.Off(Path.Combine(Stages, "sebring"), HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "barrières pneus : cycle passif et jonction")]
    public void TireBarrierScenarios_CycleAndJunction()
    {
        TireBarrierScenarios.CycleAndJunction();
    }

    [Fact(DisplayName = "barrières pneus : TireBarrierHysteresisCases")]
    public void TireBarrierHysteresisScenarios_Cases()
    {
        TireBarrierHysteresisScenarios.Cases();
    }

    [Fact(DisplayName = "barrières pneus : TireBarrierHysteresisPassive")]
    public void TireBarrierHysteresisScenarios_Passive()
    {
        TireBarrierHysteresisScenarios.Passive();
    }

    [Fact(DisplayName = "barrières pneus : TireBarrierHysteresisLegacy")]
    public void TireBarrierHysteresisScenarios_Legacy()
    {
        TireBarrierHysteresisScenarios.Legacy();
    }

    [Fact(DisplayName = "bord de piste : PanneauIntactLent")]
    public void BordDePisteScenarios_PanneauIntactLent()
    {
        BordDePisteScenarios.PanneauIntactLent(Path.Combine(Stages, "sebring"));
    }
}

/// <summary>Contrôles à mesure d'allocation de Registres/TracksideChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class TracksideAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "mobiles bord de piste : état commun et impulsions")]
    public void MobileObjectScenarios_SharedContact()
    {
        MobileObjectScenarios.SharedContact();
    }

    [Fact(DisplayName = "mobiles bord de piste : balayage et contact entre objets")]
    public void MobileObjectScenarios_FastAndObjectContact()
    {
        MobileObjectScenarios.FastAndObjectContact();
    }

    [Fact(DisplayName = "mobiles bord de piste : manifeste et repli")]
    public void MobileObjectScenarios_Manifest()
    {
        MobileObjectScenarios.Manifest(Path.Combine(Stages, "sebring"));
    }

    [Fact(DisplayName = "mobiles bord de piste : PublicationTousCircuits")]
    public void MobileObjectScenarios_PublicationTousCircuits()
    {
        MobileObjectScenarios.PublicationTousCircuits(Stages, HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "mobiles bord de piste : PublicationTousCircuitsSansPlafond")]
    public void MobileObjectScenarios_PublicationTousCircuitsSansPlafond()
    {
        MobileObjectScenarios.PublicationTousCircuitsSansPlafond();
    }
}
