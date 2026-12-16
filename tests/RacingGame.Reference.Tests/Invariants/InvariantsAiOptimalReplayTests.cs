using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariants portés de Registres/AiOptimalReplayChecks.cs (plan 127).</summary>
public sealed class InvariantsAiOptimalReplayTests
{
    [Fact(DisplayName = "optimal : export piste (Sebring : nœuds du couloir Curbs, courbure intégrée 2π à 1 %, left > right)")]
    public void MltpExportScenarios_VerifyTrack()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        MltpExportScenarios.VerifyTrack(SebringFixture.Stage.Value, "sebring", in specs);
    }
}
