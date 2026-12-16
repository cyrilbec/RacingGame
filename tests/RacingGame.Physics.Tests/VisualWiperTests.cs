using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/VisualWiperChecks.cs (plan 126).</summary>
public sealed class VisualWiperTests
{
    [Fact(DisplayName = "essuie-glace : repos, contact permanent sur la vitre, vent de travers, accélérations")]
    public void WiperScenarios_Verify()
    {
        WiperScenarios.ParkedAndStationary();
        WiperScenarios.StaysOnGlass();
        WiperScenarios.CrosswindAndLateralForce();
        WiperScenarios.BumpAndDeterminism();
    }
}
