using RacingGame.Physics.Configuration;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class FfbDeliveryTests
{
    [Theory]
    [InlineData("porsche_992_gt3_cup")]
    [InlineData("indycar_2026_road")]
    public void PhysicalOutput(string id)
    {
        var specs = id == "indycar_2026_road"
            ? VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id)).Physics.ToVehicleSpecs(fuelLoadKg: 20f * .790f, tireCompound: "alternate")
            : TestVehicles.Specs(id);
        new FfbPhysicsScenarios(specs, null, 1000).DeliveryReport(id);
    }
}
