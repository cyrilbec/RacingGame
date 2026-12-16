using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/TerrainWildlifeChecks.cs (plan 126).</summary>
public sealed class TerrainWildlifeTests
{
    [Fact(DisplayName = "dents : revue (continuité à 22 mm, signe de la pente, cap en travers, cap dégénéré)")]
    public void KerbTeethReview_Verify()
    {
        KerbTeethReviewScenarios.Verify();
    }

    [Fact(DisplayName = "pneus pluie : composés par nom, fenêtre de température après 120 s d'appui (Porsche)")]
    public void WetTire_VerifyThermal()
    {
        WetTireScenarios.VerifyThermal("Porsche", TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "aquaplanage gradué : λ croît entre 0,5, 1,0 et 2,5 mm d'eau (saturation)")]
    public void AquaplaningDepth_Verify()
    {
        AquaplaningDepthScenarios.Verify();
    }
}
