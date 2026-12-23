using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Troisième ressort (« heave ») et amortisseurs à quatre pentes des voitures livrées (chantier ressenti, amortisseurs et plateforme).</summary>
public sealed class TroisiemeRessortTests
{
    private static readonly string[] Cars =
        [TestVehicles.ReferenceId, TestVehicles.SecondId, "porsche_992_gt3_cup", "indycar_2026_road"];

    [Fact(DisplayName = "troisième ressort : effort de roue = dérivée de l'énergie, libre sous le jeu, moitié de l'effort d'essieu")]
    public void HeaveSpring_ForceIsEnergyDerivative()
    {
        HeaveSpringSpecs heave = new() { RateNPerMeter = 60000f, DampingNsPerMeter = 800f, GapMeters = 0.004f };
        Assert.Equal(0f, heave.WheelForce(0.003f, 0.5f));
        Assert.Equal(0f, heave.WheelStiffness(0.003f));
        const float left = 0.014f, right = 0.006f, step = 1e-4f;
        double derivative = (heave.Energy(0.5f * (left + step + right)) - heave.Energy(0.5f * (left - step + right))) / (2.0 * step);
        Assert.True(Math.Abs(derivative - heave.WheelForce(0.5f * (left + right), 0f)) < 0.5);
        // En roulis pur la moyenne ne bouge pas : même effort sur les deux roues, quelle que soit l'amplitude.
        Assert.Equal(heave.WheelForce(0.5f * (0.02f + 0f), 0f), heave.WheelForce(0.5f * (0.012f + 0.008f), 0f));
        Assert.True(Math.Abs(0.5f * 800f * 0.2f - heave.WheelForce(0.004f + 1e-6f, 0.2f)) < 0.5f);
    }

    [Fact(DisplayName = "troisième ressort : lu par essieu, refusé hors plage")]
    public void HeaveSpring_IsReadAndValidated()
    {
        string path = TestPaths.VehicleManifest(TestVehicles.ReferenceId);
        JsonNode vehicle = JsonNode.Parse(File.ReadAllText(path))!;
        vehicle["physics"]!["suspension"]!["front"]!["heaveSpring"] =
            new JsonObject { ["rateNPerMeter"] = 30000f, ["dampingNsPerMeter"] = 500f, ["gapMeters"] = 0.002f };
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(vehicle.ToJsonString()))).Physics.ToVehicleSpecs();
        Assert.Equal(30000f, specs.GetSuspension(true).HeaveSpring!.Value.RateNPerMeter);
        Assert.Null(specs.GetSuspension(false).HeaveSpring);

        vehicle["physics"]!["suspension"]!["front"]!["heaveSpring"] = new JsonObject { ["rateNPerMeter"] = 0f };
        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(vehicle.ToJsonString()))));
        Assert.Contains("heaveSpring", error.Message);
    }

    [Fact(DisplayName = "voitures livrées : loi à quatre pentes dégressive, détente plus forte, butée tardive hors de l'assiette statique")]
    public void ShippedCars_DamperLawsAndBumpStops()
    {
        foreach (string id in Cars)
        {
            VehicleSpecs specs = TestVehicles.Specs(id);
            foreach (bool front in new[] { true, false })
            {
                AxleSuspensionSpecs axle = specs.GetSuspension(front);
                HydraulicDamperSpecs damper = axle.HydraulicDampers;
                Assert.True(damper.HasKnee, $"{id} {(front ? "AV" : "AR")} : loi sans genou");
                double Force(float v) => axle.GetDamperCoefficient(v) * v;
                double knee = damper.KneeSpeedMetersPerSecond;
                Assert.InRange(knee, 0.04, 0.06);
                Assert.True(Math.Abs(Force((float)knee * 1.0001f) - Force((float)knee * 0.9999f)) < 1.0, $"{id} : force discontinue au genou");
                Assert.InRange(damper.FastCompressionNsPerMeter / damper.SlowCompressionNsPerMeter, 0.35, 0.5);
                Assert.InRange(damper.ReboundNsPerMeter / damper.SlowCompressionNsPerMeter, 1.3, 1.6);
                Assert.True(-Force(-0.3f) > Force(0.3f), $"{id} : la détente doit dépasser la compression");
                float engagement = damper.BumpStopEngagementTravelFraction * axle.TravelMeters;
                Assert.True(damper.BumpStopForceN > 0f && specs.EstimateStaticRideHeight(front).SuspensionCompressionMeters < 0.5f * engagement,
                    $"{id} : la butée doit rester loin de l'assiette statique");
            }
        }
    }
}
