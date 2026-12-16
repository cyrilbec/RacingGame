using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/TireStateChecks.cs (plan 126).</summary>
public sealed class TireStateTests
{
    [Fact(DisplayName = "gerbe : répartition")]
    public void SprayPlumeScenarios_Split()
    {
        SprayPlumeScenarios.Split();
    }

    [Fact(DisplayName = "gerbe : bouffées et concentration")]
    public void SprayPlumeScenarios_PuffsAndConcentration()
    {
        SprayPlumeScenarios.PuffsAndConcentration();
    }

    [Fact(DisplayName = "gerbe : pare-brise")]
    public void SprayPlumeScenarios_Windscreen()
    {
        SprayPlumeScenarios.Windscreen();
    }

    [Fact(DisplayName = "émissions : conversion des compteurs en particules (reste, plafond, remise de référence)")]
    public void PresentationScenarios_EmissionParticleBudget()
    {
        PresentationScenarios.EmissionParticleBudget();
    }

    [Fact(DisplayName = "mouvements de la tête du pilote : repos, freinage, virage, choc, bornes")]
    public void DriverBodyScenarios_RestAndDirectionsBumpLimitAndSafety()
    {
        DriverBodyScenarios.RestAndDirections();
        DriverBodyScenarios.BumpLimitAndSafety();
    }

    [Fact(DisplayName = "filet de vitre : repos, virage, oscillation, ondulation, bornes")]
    public void DriverBodyScenarios_WindowNetSway()
    {
        DriverBodyScenarios.WindowNetSway();
    }
}

/// <summary>Contrôles portés de Registres/TireStateChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class TireStateAllocationsTests
{
    [Fact(DisplayName = "gerbe : déterminisme et zéro allocation")]
    public void SprayPlumeScenarios_DeterminismAndAllocation()
    {
        SprayPlumeScenarios.DeterminismAndAllocation();
    }

    [Fact(DisplayName = "gerbe : publication des adversaires")]
    public void SprayPlumeScenarios_Publication()
    {
        SprayPlumeScenarios.Publication(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
