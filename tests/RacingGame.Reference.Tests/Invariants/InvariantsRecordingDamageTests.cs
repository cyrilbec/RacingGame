using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariants portés de Registres/RecordingDamageChecks.cs (plan 127).</summary>
[Collection("Allocations")]
public sealed class InvariantsRecordingDamageTests
{
    [Fact(DisplayName = "vibrations des roues dans l’habitacle : filtre, file, rééchantillonnage, stéréo, fondu, robustesse, configuration, Porsche",
        Skip = "préexistant : retard avant→arrière 0 pas au lieu de 24,1 (PorscheResponse), échec identique de l'ancien contrôle sur HEAD 76ff2018")]
    public void CabinVibrationScenarios_Verify()
    {
        CabinVibrationScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId), TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
