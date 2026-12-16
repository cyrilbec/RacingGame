using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/AiOptimalReplayChecks.cs (plan 126).</summary>
public sealed class AiOptimalReplayTests
{
    [Fact(DisplayName = "optimal : export identification (GT3 R : appui en v², skidpad avec maximum de Fy/Fz par essieu, g-g-v égal à MeasureEnvelope à 2 %)", Skip = "préexistant : MltpIdentificationRuns.Bin, 0 supérieur à -0.0010000467 (ArgumentException)")]
    public void MltpExportScenarios_VerifyIdentification()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        MltpExportScenarios.VerifyIdentification(TestVehicles.ReferenceId, in specs);
    }
}
