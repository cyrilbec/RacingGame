using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Frontend.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/TireStateChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class TireStateAllocationsTests
{
    [Fact(DisplayName = "mouvement caméra : calcul (repos, directions, choc, intensité, cadence, zéro allocation)")]
    public void CameraMotionScenarios_Verify()
    {
        CameraMotionScenarios.Verify();
    }
}
