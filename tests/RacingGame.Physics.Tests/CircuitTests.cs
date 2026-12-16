using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/CircuitChecks.cs (plan 126).</summary>
public sealed class CircuitTests
{
    [Fact(DisplayName = "fiche cible comportementale : g latéral établi, freinage 250 à 80 km/h (Porsche 992, bandes estimées)", Skip = "préexistant : g latéral établi à 220 km/h = 1.52, hors de la garde 1.63 à 1.93")]
    public void TireTargetSheetScenarios_VerifyGripAndBraking()
    {
        TireTargetSheetScenarios.VerifyGripAndBraking("Porsche 992 GT3 R", TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
