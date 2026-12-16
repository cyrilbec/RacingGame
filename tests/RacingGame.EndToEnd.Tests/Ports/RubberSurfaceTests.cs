using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/RubberSurfaceChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class RubberSurfaceTests
{
    [Fact(DisplayName = "autobloquant à rampes : manifeste")]
    public void RampLsdScenarios_Manifest()
    {
        RampLsdScenarios.Manifest(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }
}
