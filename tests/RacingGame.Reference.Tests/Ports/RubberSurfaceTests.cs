using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/RubberSurfaceChecks.cs (plan 127) : Gomme.</summary>
public sealed class RubberSurfaceTests
{
    [Fact(DisplayName = "gomme : tour enregistré et rejoué")]
    public void RubberDepositScenarios_ReplayLap()
    {
        RubberDepositScenarios.ReplayLap(TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
