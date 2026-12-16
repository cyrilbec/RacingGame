using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/ControlsCockpitChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class ControlsCockpitAllocationsTests
{
    [Fact(DisplayName = "profils, affectations, calibration et reconnexion simulée")]
    public void ControlsScenarios_Verify()
    {
        ControlsScenarios.Verify();
    }
}
