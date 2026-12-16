using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/AeroChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class AeroAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "aérodynamique : sillage, grille de deux voitures identique en série et en parallèle")]
    public void AeroWakeScenarios_TwoCarGrid()
    {
        AeroWakeScenarios.TwoCarGrid(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
