using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless.Registres;

/// <summary>Contrôles aérodynamiques (appui, sillage, roue libre, calibrage).</summary>
internal static class AeroChecks
{
    public static void Register(SuiteContext c)
    {
            c.Run("aérodynamique GT3 : loi quadratique, masses non suspendues et grip",
                () => AeroScenarios.Loads(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique GT3 : rake, décrochage, roulis, braquage et saut",
                () => AeroScenarios.GroundEffect(c.LoadSpecs(c.PorscheConfigPath)));
            c.RunTuned("aérodynamique active : DRS, reset, convergence et allocations",
                () => AeroScenarios.ActiveAndRealtime(c.LoadSpecs(c.PorscheConfigPath)));
            // Plan 110, prompt 01 : écrits avant le code, ils échouent tant que l'API des prompts 02 à 06 manque (API absente : …).
            c.Run("aérodynamique : sillage, champ (tableau du contrat, combinaison, bornes x ≤ 0 et x > 150 m)", AeroWakeScenarios.Field);
            c.Run("aérodynamique : sillage, facteur d'élément s_e = 4 (appui × 0,74022)", () => AeroWakeScenarios.Sensitivity(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : sillage, partage avant/arrière d'une carte", () => AeroWakeScenarios.FrontRearShare(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : sillage, air libre identique au bit", () => AeroWakeScenarios.CleanAirBitwise(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : sillage, grille de deux voitures identique en série et en parallèle", () => AeroWakeScenarios.TwoCarGrid(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : sillage, 0 allocation par pas avec 32 voitures", () => AeroWakeScenarios.NoAllocation32(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : vol, écoulement transversal (563,5 N, vitesse limite 47,573 m/s, symétrie 0°/180°)", () => AeroWakeScenarios.Crossflow(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : roue libre A1 sur véhicule de test à S·Cx connu", () => AeroWakeScenarios.Coastdown(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique : sillage, calibrage A5 2024_porsche_992_gt3_r", () => AeroWakeCalibration.Check("2024_porsche_992_gt3_r", c.LoadSpecs(c.VehicleManifest("2024_porsche_992_gt3_r"))));
            c.Run("aérodynamique : sillage, calibrage A5 mercedes_amg_gt3", () => AeroWakeCalibration.Check("mercedes_amg_gt3", c.LoadSpecs(c.VehicleManifest("mercedes_amg_gt3"))));
            c.Run("aérodynamique : sillage, calibrage A5 porsche_992_gt3_cup", () => AeroWakeCalibration.Check("porsche_992_gt3_cup", c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
            c.Run("aérodynamique : sillage, calibrage A5 indycar_2026_road", () => AeroWakeCalibration.Check("indycar_2026_road", c.LoadSpecs(c.VehicleManifest("indycar_2026_road"))));
            c.Run("vent : advection par voiture (origine, 50 m en aval, calme)", AeroWakeScenarios.Advection);
            c.Run("aérodynamique : carte, cubique monotone (pente non nulle aux nœuds, bornes des nœuds voisins)", AeroInterpolationScenarios.Cubic);
            c.Run("aérodynamique : polaire de lacet de la carte, cubique monotone", AeroInterpolationScenarios.Yaw);
    }
}
