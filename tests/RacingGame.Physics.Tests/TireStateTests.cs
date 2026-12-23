using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/TireStateChecks.cs (plan 126).</summary>
public sealed class TireStateTests
{
    [Fact(DisplayName = "échauffement de la bande au freinage et en virage (Porsche 992)")]
    public void TireThermalScenarios_BrakingAndCorneringHeat()
    {
        TireThermalScenarios.BrakingHeat(TestVehicles.Specs(TestVehicles.ReferenceId));
        TireThermalScenarios.CorneringHeat(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "thermique pneu : hystérésis (cas de référence 2787,5 W)")]
    public void TireThermalModelScenarios_Hysteresis()
    {
        TireThermalModelScenarios.Hysteresis();
    }

    [Fact(DisplayName = "thermique pneu : l'hystérésis de l'IndyCar ne dépasse pas la résistance au roulement")]
    public void TireThermalModelScenarios_IndyCarHysteresisBalance()
    {
        TireThermalModelScenarios.IndyCarHysteresisBalance();
    }

    [Fact(DisplayName = "composés : surcharge du modèle par essieu, bloc thermal champ par champ")]
    public void TireThermalModelScenarios_CompoundAxleOverrides()
    {
        TireThermalModelScenarios.CompoundAxleOverrides();
    }

    [Fact(DisplayName = "thermique pneu : pas à trois nœuds (cas de référence du contrat)")]
    public void TireThermalModelScenarios_ThreeNodeStep()
    {
        TireThermalModelScenarios.ThreeNodeStep();
    }

    [Fact(DisplayName = "thermique pneu : couvertures (départ à 80 °C, pression 1,893928 bar)")]
    public void TireThermalModelScenarios_Blankets()
    {
        TireThermalModelScenarios.Blankets();
    }

    [Fact(DisplayName = "thermique pneu : sans bloc identique (l'ancien chemin ignore l'hystérésis)")]
    public void TireThermalModelScenarios_NoBlockIdentical()
    {
        TireThermalModelScenarios.NoBlockIdentical();
    }

    [Fact(DisplayName = "courbes du modèle de pneu à brosses : Fy, Mz, glissement combiné (Porsche 992)")]
    public void TireBrushScenarios_Curves()
    {
        TireBrushScenarios.Curves(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "brosse discrétisée : adhérence stationnaire et chasse")]
    public void BrosseDiscretiseeScenarios_StationaryAndTrail()
    {
        BrosseDiscretiseeScenarios.StationaryAndTrail();
    }

    [Fact(DisplayName = "brosse discrétisée : cadences 400 à 4 000 Hz")]
    public void BrosseDiscretiseeScenarios_RateConsistency()
    {
        BrosseDiscretiseeScenarios.RateConsistency();
    }

    [Fact(DisplayName = "brosse discrétisée : marche arrière")]
    public void BrosseDiscretiseeScenarios_Reverse()
    {
        BrosseDiscretiseeScenarios.Reverse();
    }

    [Fact(DisplayName = "brosse discrétisée : cas de référence du prototype")]
    public void BrosseDiscretiseeScenarios_PrototypeCases()
    {
        BrosseDiscretiseeScenarios.PrototypeCases();
    }

    [Fact(DisplayName = "brosse discrétisée : finitude")]
    public void BrosseDiscretiseeScenarios_Finiteness()
    {
        BrosseDiscretiseeScenarios.Finiteness();
    }

    [Fact(DisplayName = "brosse discrétisée : ondulation de Mz")]
    public void BrosseDiscretiseeScenarios_MomentRipple()
    {
        BrosseDiscretiseeScenarios.MomentRipple();
    }

    [Fact(DisplayName = "brosse discrétisée : copie d'état au bit")]
    public void BrosseDiscretiseeScenarios_BitwiseStateCopy()
    {
        BrosseDiscretiseeScenarios.BitwiseStateCopy();
    }

    [Fact(DisplayName = "roulement : décélération en roue libre = Crr·g (point mort, sans aéro)")]
    public void RollingScenarios_FreeRollDeceleration()
    {
        RollingScenarios.FreeRollDeceleration(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "roulement : rayon de roulement effectif R − δ/3 en roulement libre")]
    public void RollingScenarios_EffectiveRollingRadius()
    {
        RollingScenarios.EffectiveRollingRadius(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "pression : lois MF 6.1")]
    public void BrosseDiscretiseeScenarios_PressureLaws()
    {
        BrosseDiscretiseeScenarios.PressureLaws();
    }

    [Fact(DisplayName = "pression : couple de colonne et pression (Porsche 992 GT3 R)")]
    public void BrosseDiscretiseeScenarios_ColumnTorqueAgainstPressure()
    {
        BrosseDiscretiseeScenarios.ColumnTorqueAgainstPressure(TestVehicles.Specs(TestVehicles.ReferenceId), null);
    }

    [Fact(DisplayName = "mouvement de caisse : repos, accélération et validité")]
    public void VehicleBodyMotionScenarios_RestAndAcceleration()
    {
        VehicleBodyMotionScenarios.RestAndAcceleration();
    }

    [Fact(DisplayName = "déformations de pneus : estimateur à brosses pur")]
    public void TireDeformationScenarios_BrushEstimator()
    {
        TireDeformationScenarios.BrushEstimator();
    }

    [Fact(DisplayName = "déformations de pneus : moteur visuel seul (géométrie, invariants, continuité, gains, bornes, lissage)")]
    public void TireDeformationScenarios_Visualizer()
    {
        TireDeformationScenarios.Visualizer();
    }

    [Fact(DisplayName = "déformations de pneus : contours du HUD (même Displace que le pneu 3D, magnification, bornes)")]
    public void TireDeformationScenarios_HudProfile()
    {
        TireDeformationScenarios.HudProfile();
    }
}

/// <summary>Effets locaux d'un plat profond : lecture sous l'empreinte, chaleur, brosse, roulage, instantané (ampleur, fréquence de roue, énergie, neutralité).</summary>
public sealed class TireFlatSpotLocalTests
{
    [Fact(DisplayName = "plat profond : lecture sous l'empreinte, sens, ampleur croissante, aucun repliement à 300 km/h")]
    public void Sampling() => TireFlatSpotLocalScenarios.Sampling();

    [Fact(DisplayName = "plat profond : chaleur locale, énergie conservée, refroidissement, indépendance du pas")]
    public void Heat() => TireFlatSpotLocalScenarios.Heat();

    [Fact(DisplayName = "plat profond : brosse sur un tour, ampleur selon la profondeur, neutralité sans plat, adhérence à chaud")]
    public void Brush() => TireFlatSpotLocalScenarios.Brush();

    [Fact(DisplayName = "plat profond : roulage à 1 000 Hz, efforts et couple à la fréquence de roue (Porsche 992)")]
    public void Rolling() => TireFlatSpotLocalScenarios.Rolling(TestVehicles.Specs(TestVehicles.ReferenceId), 1000);

    [Fact(DisplayName = "plat profond : blocage réel, instantané identique, zéro allocation, arrêt stable (Porsche 992)")]
    public void Snapshot() => TireFlatSpotLocalScenarios.Snapshot(TestVehicles.Specs(TestVehicles.ReferenceId));
}

/// <summary>Contrôles à mesure d'allocation de Registres/TireStateChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class TireStateAllocationsTests
{
    [Fact(DisplayName = "brosse discrétisée : zéro allocation")]
    public void BrosseDiscretiseeScenarios_ZeroAllocation()
    {
        BrosseDiscretiseeScenarios.ZeroAllocation();
    }

    [Fact(DisplayName = "plats de pneu : état, formation, absence de motif au roulement, lecture et validation")]
    public void TireFlatSpotScenarios_State()
    {
        TireFlatSpotScenarios.State();
    }
}
