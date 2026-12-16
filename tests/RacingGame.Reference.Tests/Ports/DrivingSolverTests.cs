using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/DrivingSolverChecks.cs (plan 127) : Contrôles du solveur sur piste.</summary>
public sealed class DrivingSolverTests
{
    [Fact(DisplayName = "assemblage partagé de la piste et de la pose de départ")]
    public void StageSetupScenarios_Verify()
    {
        StageSetupScenarios.Verify(TestPaths.VehicleManifest, SebringFixture.Stage.Value);
    }

    [Fact(DisplayName = "terrain : requête par emprise identique au bit et majorant des hauteurs (sondes de caisse)")]
    public void TerrainRegionScenarios_Verify()
    {
        TerrainRegionScenarios.Verify(SebringFixture.Stage.Value);
    }
}
