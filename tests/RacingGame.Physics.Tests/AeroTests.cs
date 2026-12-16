using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/AeroChecks.cs (plan 126).</summary>
public sealed class AeroTests
{
    [Fact(DisplayName = "aérodynamique GT3 : loi quadratique, masses non suspendues et grip")]
    public void AeroScenarios_Loads()
    {
        AeroScenarios.Loads(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "aérodynamique : sillage, champ (tableau du contrat, combinaison, bornes x ≤ 0 et x > 150 m)")]
    public void AeroWakeScenarios_Field()
    {
        AeroWakeScenarios.Field();
    }

    [Fact(DisplayName = "aérodynamique : sillage, facteur d'élément s_e = 4 (appui × 0,74022)")]
    public void AeroWakeScenarios_Sensitivity()
    {
        AeroWakeScenarios.Sensitivity(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "aérodynamique : sillage, partage avant/arrière d'une carte")]
    public void AeroWakeScenarios_FrontRearShare()
    {
        AeroWakeScenarios.FrontRearShare(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "aérodynamique : sillage, air libre identique au bit")]
    public void AeroWakeScenarios_CleanAirBitwise()
    {
        AeroWakeScenarios.CleanAirBitwise(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "aérodynamique : roue libre A1 sur véhicule de test à S·Cx connu")]
    public void AeroWakeScenarios_Coastdown()
    {
        AeroWakeScenarios.Coastdown(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "aérodynamique : sillage, calibrage A5 2024_porsche_992_gt3_r")]
    public void AeroWakeCalibration_Check_Porsche992Gt3R()
    {
        AeroWakeCalibration.Check("2024_porsche_992_gt3_r", TestVehicles.Specs("2024_porsche_992_gt3_r"));
    }

    [Fact(DisplayName = "aérodynamique : sillage, calibrage A5 mercedes_amg_gt3")]
    public void AeroWakeCalibration_Check_MercedesAmgGt3()
    {
        AeroWakeCalibration.Check("mercedes_amg_gt3", TestVehicles.Specs("mercedes_amg_gt3"));
    }

    [Fact(DisplayName = "aérodynamique : sillage, calibrage A5 porsche_992_gt3_cup")]
    public void AeroWakeCalibration_Check_Porsche992Gt3Cup()
    {
        AeroWakeCalibration.Check("porsche_992_gt3_cup", TestVehicles.Specs("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "aérodynamique : sillage, calibrage A5 indycar_2026_road")]
    public void AeroWakeCalibration_Check_Indycar2026Road()
    {
        AeroWakeCalibration.Check("indycar_2026_road", TestVehicles.Specs("indycar_2026_road"));
    }

    [Fact(DisplayName = "vent : advection par voiture (origine, 50 m en aval, calme)")]
    public void AeroWakeScenarios_Advection()
    {
        AeroWakeScenarios.Advection();
    }

    [Fact(DisplayName = "aérodynamique : carte, cubique monotone (pente non nulle aux nœuds, bornes des nœuds voisins)")]
    public void AeroInterpolationScenarios_Cubic()
    {
        AeroInterpolationScenarios.Cubic();
    }

    [Fact(DisplayName = "aérodynamique : polaire de lacet de la carte, cubique monotone")]
    public void AeroInterpolationScenarios_Yaw()
    {
        AeroInterpolationScenarios.Yaw();
    }
}
