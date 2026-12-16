using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/TireStateChecks.cs (plan 127).</summary>
[Collection("Allocations")]
public sealed class TireStateAllocationsTests
{
    [Fact(DisplayName = "température, pression, usure spatiale et allocations du modèle de pneu")]
    public void DynamicsScenarios_SpatialTireState()
    {
        DynamicsScenarios.SpatialTireState();
    }

    [Fact(DisplayName = "émissions : roue en l’air, reset, déterminisme et zéro allocation (Porsche 992)")]
    public void TireEmissionScenarios_State()
    {
        TireEmissionScenarios.State(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "plats de pneu : zéro allocation par pas à 4 000 Hz (Porsche 992)")]
    public void TireFlatSpotScenarios_StepAllocation()
    {
        TireFlatSpotScenarios.StepAllocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "mouvement caméra : hôte (décalage de pose par vue, intensité 0 au bit, habitacle stable sur terrain plat)")]
    public void CameraMotionScenarios_VerifyHost()
    {
        CameraMotionScenarios.VerifyHost();
    }
}
