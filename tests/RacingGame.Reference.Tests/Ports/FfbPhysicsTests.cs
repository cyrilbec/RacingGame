using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/FfbPhysicsChecks.cs (plan 127).</summary>
public sealed class FfbPhysicsTests
{
    [Fact(DisplayName = "Porsche 992 GT3 R : FFB en physique pure, partition exacte du couple (latéral, vertical, longitudinal)")]
    public void FfbPhysicalScenarios_TorquePartition()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).TorquePartition();
    }
}
