using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/AeroChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class AeroAllocationsTests
{
    [Fact(DisplayName = "aérodynamique : sillage, 0 allocation par pas avec 32 voitures")]
    public void AeroWakeScenarios_NoAllocation32()
    {
        AeroWakeScenarios.NoAllocation32(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
