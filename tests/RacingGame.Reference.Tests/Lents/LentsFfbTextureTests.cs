using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Contrôles portés de Registres/FfbPhysicsChecks.cs (plan 126).</summary>
public sealed class LentsFfbTextureTests
{
    public static IEnumerable<object[]> FfbPhysics_CorpsCas() => new[] { "2024_porsche_992_gt3_r", "porsche_992_gt3_cup", "mercedes_amg_gt3", "indycar_2026_road" }.Select(id => new object[] { id });

    [Theory(DisplayName = "texture FFB : {0} : allègement, ripage et volant lâché (rapport)")]
    [MemberData(nameof(FfbPhysics_CorpsCas))]
    public void FfbPhysics_Corps(string textureVehicle)
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(textureVehicle), null, 1000).TextureReport();
    }
}
