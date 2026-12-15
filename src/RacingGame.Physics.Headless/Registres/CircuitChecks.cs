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

/// <summary>Contrôles propres à un circuit livré (franchissements, rejeu, bancs et IA sur Sebring).</summary>
internal static class CircuitChecks
{
    public static void Register(SuiteContext c, string stageId)
    {
            c.SetStage(stageId);
            Lazy<StageSetup> stage = stageId == "sebring" ? c.SebringStage : new(() => c.LoadStage(stageId));
            c.Run($"{stageId} : franchissements chronométrés et rejeu de la spéciale", () =>
            {
                StageSetup setup = stage.Value;
                Console.WriteLine($"  {stageId} : {setup.Course.Road.Length:F1} m, {setup.Terrain.Triangles.Count} triangles");
                StageReplayScenarios.Verify(setup.Course);
            });
            foreach (bool loaded in new[] { false, true })
                c.Bench($"banc bord de piste {stageId} 1000 Hz {(loaded ? "chargé" : "référence")}",
                    () => RealtimeBench.TracksidePilot(c.LoadSpecs(c.PorscheConfigPath), stage.Value, 1000, loaded, stageId));
            c.Bench($"banc barrières {stageId} 2 000 Hz : cadence et coût de AdvanceTireBarriers, à l'arrêt puis en roulant", () => RealtimeBench.TireBarrierCost(c.LoadSpecs(c.PorscheConfigPath), stage.Value, stageId, 2000));
            if (stageId == "sebring")
                c.Run("vent : IA par orage (tour complet de Sebring en Storm de travers, sans sortie ni abandon)",
                    () => WindScenarios.VerifyAiStorm(stage.Value, c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
            if (stageId != "sebring") return;
            c.Run("gomme Sebring : carte de référence et distribution", () => RubberBaselineScenarios.VerifySebringMap(c.Sebring(), c.LoadSpecs(c.PorscheConfigPath)));
            c.RunTuned("Sebring : chemins, vibreurs, stands et tour à 400 Hz",
                () => SebringScenarios.Verify(c.Sebring(), c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
            c.Run("IA : tour de Sebring piloté par le module d’IA",
                () => AiDriverScenarios.VerifySebring(c.Sebring(), c.ReferenceVehicle, c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
            c.Run("IA : continuité du braquage à Sebring (vibreurs et bosses compris)",
                () => AiDriverScenarios.VerifySebringSteering(c.Sebring(), c.ReferenceVehicle, c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
            c.RunTuned("fiche cible comportementale : g latéral établi, freinage 250 à 80 km/h (Porsche 992, bandes estimées)", () =>
                TireTargetSheetScenarios.VerifyGripAndBraking("Porsche 992 GT3 R", c.LoadSpecs(c.PorscheConfigPath)));
            c.RunTuned("fiche cible comportementale : tour de Sebring (Porsche 992, bandes estimées)", () =>
                TireTargetSheetScenarios.VerifySebringLap("Porsche 992 GT3 R", c.LoadSpecs(c.PorscheConfigPath), c.Sebring(), c.ReferenceVehicle));
            c.Run("Sebring : vibrations de l’habitacle sur le premier vibreur en ligne droite", () =>
                CabinVibrationScenarios.Curb(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle)), c.Sebring().Terrain, c.Sebring().Course.Road, c.VehicleManifest(c.ReferenceVehicle)));
            c.Run("support de caméra capot : vibreur de Sebring", () =>
                CabinVibrationScenarios.HoodMountCurb(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle)), c.Sebring().Terrain, c.Sebring().Course.Road));
    }
}
