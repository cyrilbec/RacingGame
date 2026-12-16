using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/DrivingSolverChecks.cs (plan 126).</summary>
public sealed class DrivingSolverTests
{
    [Fact(DisplayName = "calage moteur : rapport engagé, frein tenu, embrayage relâché, sans gaz (Porsche 992)")]
    public void EngineStallScenarios_BrakedWithClutchReleased()
    {
        EngineStallScenarios.BrakedWithClutchReleased(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
