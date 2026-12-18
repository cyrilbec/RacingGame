using RacingGame.Physics.Configuration;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class FfbIndyTests
{
    [Fact]
    public void CompareCasterAndBalance()
    {
        var config = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest("indycar_2026_road")).Physics;
        var specs = config.ToVehicleSpecs(fuelLoadKg: 20f * .790f, tireCompound: "alternate");
        new FfbPhysicsScenarios(specs, null, 1000).IndyComparison();
    }
}
