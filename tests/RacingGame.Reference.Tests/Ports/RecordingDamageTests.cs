using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/RecordingDamageChecks.cs (plan 127) : Enregistrement et dégâts.</summary>
public sealed class RecordingDamageTests
{
    [Fact(DisplayName = "enregistrement : tour du joueur rejoué à l'identique")]
    public void RecordingScenarios_ReplayedIdentically()
    {
        RecordingScenarios.ReplayedIdentically(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : mode dans le rejeu v3, version 2 refusée, mode transmis au solveur")]
    public void DamageScenarios_ReplayMode()
    {
        DamageScenarios.ReplayMode(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }
}
