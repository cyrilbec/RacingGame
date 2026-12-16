using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/DrivingSolverChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class DrivingSolverTests
{
    [Fact(DisplayName = "composition de session : pilote, injection, rejeu et fabrique")]
    public void SessionCompositionScenarios_Verify()
    {
        SessionCompositionScenarios.Verify(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }
}
