using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Plan 141, prompt 01 : réglages optionnels qui gardent l'IA sur sa ligne (freinage en retrait, étranglements du couloir) ; les valeurs par défaut ne changent rien.</summary>
public sealed class AiRobustnessTests
{
    [Fact(DisplayName = "SpeedProfile : la fraction de freinage vaut un par défaut (profil identique au bit près), un profil plus prudent n'est jamais plus rapide")]
    public void BrakeFraction_default_is_unchanged_and_cautious_is_slower()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(SyntheticStage.Oval()), 0);
        float[] legacy = SpeedProfile.Compute(line, capability, .85f);
        float[] explicitOne = SpeedProfile.Compute(line, capability, .85f, null, 1f);
        float[] cautious = SpeedProfile.Compute(line, capability, .85f, null, SpeedProfile.RobustBrakeFraction);
        Assert.Equal(legacy, explicitOne);
        for (int i = 0; i < legacy.Length; i++) Assert.True(cautious[i] <= legacy[i], $"nœud {i}");
        Assert.Contains(Enumerable.Range(0, legacy.Length), i => cautious[i] < legacy[i] - .5f);
        Assert.Throws<ArgumentOutOfRangeException>(() => SpeedProfile.Compute(line, capability, .85f, null, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpeedProfile.Compute(line, capability, .85f, null, 1.1f));
    }

    [Fact(DisplayName = "DrivableCorridor : KeepPinches ne rend jamais le couloir plus large et resserre l'étranglement du mur des stands de Sebring (nœud 1110)")]
    public void KeepPinches_narrows_the_pit_wall_pinch_of_Sebring()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        StageSetup sebring = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), "sebring");
        DrivableCorridor smooth = new(sebring, TrackLimits.Curbs.ToCorridorOptions(in specs));
        DrivableCorridor kept = new(sebring, TrackLimits.Curbs.ToCorridorOptions(in specs, new CorridorOptions { KeepPinches = true }));
        Assert.Equal(smooth.Count, kept.Count);
        for (int i = 0; i < smooth.Count; i++)
        {
            Assert.True(kept.LowerOffset(i) >= smooth.LowerOffset(i) - 1e-5f, $"nœud {i} : limite basse");
            Assert.True(kept.UpperOffset(i) <= smooth.UpperOffset(i) + 1e-5f, $"nœud {i} : limite haute");
        }
        // Mesuré : mur à 1,55 m à gauche de l'axe au nœud 1110 ; la limite lissée laissait le centre de la voiture à -0,90 m, la limite gardée le retient près de -0,05 m.
        Assert.True(kept.LowerOffset(1110) - smooth.LowerOffset(1110) > .5f,
            $"limite basse au nœud 1110 : lissée {smooth.LowerOffset(1110):F2} m, gardée {kept.LowerOffset(1110):F2} m");
    }
}
