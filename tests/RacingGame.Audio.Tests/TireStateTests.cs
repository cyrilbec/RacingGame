using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles portés de Registres/TireStateChecks.cs (plan 126).</summary>
public sealed class TireStateTests
{
    [Fact(DisplayName = "déformations de pneus : visual.tireDeformation du vehicle.json (bloc complet, absent, clé inconnue, bornes)")]
    public void TireDeformationScenarios_Configuration()
    {
        TireDeformationScenarios.Configuration(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }
}
