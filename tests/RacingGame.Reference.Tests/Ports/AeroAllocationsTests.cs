using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/AeroChecks.cs (plan 127).</summary>
[Collection("Allocations")]
public sealed class AeroAllocationsTests
{
    [Fact(DisplayName = "aérodynamique active : DRS, reset, convergence et allocations")]
    public void AeroScenarios_ActiveAndRealtime()
    {
        AeroScenarios.ActiveAndRealtime(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
