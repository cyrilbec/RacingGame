using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/FrontierePresentationChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class FrontierePresentationAllocationsTests
{
    [Fact(DisplayName = "vent : modèle (moyennes, direction, rafales bornées, calme, reproductibilité au bit, 0 allocation)")]
    public void WindScenarios_VerifyModel()
    {
        WindScenarios.VerifyModel();
    }
}
