using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class FfbColumnTests
{
    [Theory]
    [InlineData("porsche_992_gt3_cup")]
    [InlineData("indycar_2026_road")]
    public void SignedColumnOnRampAndRelease(string id) =>
        new FfbPhysicsScenarios(TestVehicles.Specs(id), null, 1000).ColumnReport(id);
}
