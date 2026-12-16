using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariants portés de Registres/AeroChecks.cs (plan 127).</summary>
public sealed class InvariantsAeroTests
{
    [Fact(DisplayName = "aérodynamique : vol, écoulement transversal (563,5 N, vitesse limite 47,573 m/s, symétrie 0°/180°)")]
    public void AeroWakeScenarios_Crossflow()
    {
        AeroWakeScenarios.Crossflow(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
