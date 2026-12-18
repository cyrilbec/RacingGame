using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class FfbCupTests
{
    [Fact]
    public void CompareWheelRates() =>
        new FfbPhysicsScenarios(TestVehicles.Specs("porsche_992_gt3_cup"), null, 1000).CupComparison();
}
