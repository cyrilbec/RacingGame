using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/RolloverKerbChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class RolloverKerbAllocationsTests
{
    [Fact(DisplayName = "sondes de caisse au repos : aucune au contact (Porsche 992 et Mercedes-AMG GT3)")]
    public void Dynamics_RestingChassisClearance()
    {
        DynamicsScenarios.RestingChassisClearance("Porsche 992 GT3 R", TestVehicles.Specs(TestVehicles.ReferenceId));
        DynamicsScenarios.RestingChassisClearance("Mercedes-AMG GT3", TestVehicles.Specs("mercedes_amg_gt3"));
        
    }
}
