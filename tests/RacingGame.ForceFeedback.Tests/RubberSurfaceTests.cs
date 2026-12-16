using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.ForceFeedback.Tests;

/// <summary>Contrôles portés de Registres/RubberSurfaceChecks.cs (plan 126).</summary>
public sealed class RubberSurfaceTests
{
    public static IEnumerable<object[]> FfbStickSlipScenarios_VerifyCas() => new[] { TestVehicles.ReferenceId, TestVehicles.SecondId, "porsche_992_gt3_cup" }.Select(id => new object[] { id });

    [Theory(DisplayName = "retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h (base simulée, codeur, retard d'envoi, filtre 0/10/25 Hz, {0})")]
    [MemberData(nameof(FfbStickSlipScenarios_VerifyCas))]
    public void FfbStickSlipScenarios_Verify(string stickVehicle)
    {
        FfbStickSlipScenarios.Verify(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(stickVehicle)));
    }

    [Fact(DisplayName = "retour de force : volant lâché stable à haute vitesse (0, 100, 150 et 200 km/h, filtre 0/10/25 Hz, indycar_2026_road)")]
    public void FfbStickSlipScenarios_VerifyHighSpeed()
    {
        FfbStickSlipScenarios.Verify(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest("indycar_2026_road")), 0f, 100f, 150f, 200f);
    }
}
