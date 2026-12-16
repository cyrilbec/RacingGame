using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariants portés de Registres/FfbPhysicsChecks.cs (plan 127).</summary>
public sealed class InvariantsFfbPhysicsTests
{
    private static FfbPhysicsScenarios Porsche() => new(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400);

    [Fact(DisplayName = "Porsche 992 GT3 R : garde de pureté du FFB, consigne = NominalGain × T + mécanique de direction")]
    public void FfbPhysicsScenarios_PurityReport()
    {
        Porsche().PurityReport();
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : garde de pureté du FFB, linéarité des curseurs et consigne nulle à l’arrêt")]
    public void FfbPhysicsScenarios_PuritySliders()
    {
        Porsche().PuritySliders();
    }
}
