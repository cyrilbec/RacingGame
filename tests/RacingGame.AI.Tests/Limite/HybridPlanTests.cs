using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Déploiement hybride du pilote à la limite, sur un anneau de synthèse.</summary>
public sealed class HybridPlanTests
{
    private static readonly DrivableCorridor Corridor = new(SyntheticStage.Oval(), new CorridorOptions { EdgeMarginMeters = 1f });
    private static readonly LimitUse Use = new(.7f, .6f, 1f);
    private static VehicleSpecs Car(string id) => TestVehicles.Specs(id);

    [Fact(DisplayName = "Hybride : l'énergie d'un tour reste sous le plafond et part à la remise des gaz, pas avant le freinage")]
    public void Energy_goes_to_the_exits()
    {
        VehicleSpecs specs = Car("indycar_2026_road");
        LimitPath path = new(RacingLine.Constant(Corridor, 0f));
        LimitEnvelope envelope = LimitFixtures.Envelope();
        float[] speed = LimitProfile.Compute(path, envelope, Use), boost = HybridPlan.Boost(path, envelope, Use, speed, in specs, 100f);
        double joules = 0;
        for (int i = 0; i < speed.Length; i++)
            if (boost[i] > 0f)
            {
                joules += 1000 * specs.Hybrid!.Value.MotorMaxPowerKw / specs.Hybrid.Value.DeployEfficiency * path.StepMeters / speed[i];
                Assert.True(speed[(i + 1) % speed.Length] > speed[i], "déploiement en freinant ou à vitesse établie");
            }
        Assert.InRange(joules, 60_000, 100_000);
        float slowest = speed.Where((_, i) => boost[i] > 0f).Max(), top = speed.Max();
        Assert.True(slowest < top - 3f, $"déploiement jusqu'à {slowest} m/s pour une pointe à {top} m/s");
        Assert.True(LimitProfile.LapSeconds(LimitProfile.Compute(path, envelope, Use, default, default, boost), path.StepMeters) < LimitProfile.LapSeconds(speed, path.StepMeters) - .05f);
    }

    [Theory(DisplayName = "Hybride : bouton jamais pressé sans moteur électrique ou sans énergie accordée")]
    [InlineData("porsche_992_gt3_cup", 245f)]
    [InlineData("indycar_2026_road", 0f)]
    public void Nothing_without_a_motor_or_a_budget(string car, float kilojoules)
    {
        VehicleSpecs specs = Car(car);
        LimitPath path = new(RacingLine.Constant(Corridor, 0f));
        LimitEnvelope envelope = LimitFixtures.Envelope();
        Assert.All(HybridPlan.Boost(path, envelope, Use, LimitProfile.Compute(path, envelope, Use), in specs, kilojoules), a => Assert.Equal(0f, a));
    }
}
