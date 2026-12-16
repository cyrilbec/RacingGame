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

/// <summary>Contrôles de gomme, de surfaces, de sol meuble, de rampes, de banc et de calibrage réel.</summary>
internal static class RubberSurfaceChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("traces de glisse mode nouveau : voiture dont la saturation publiée est plafonnée à 1, mêmes règles (appui tenu sans trace, sortie large et roue bloquée marquent)", () => SkidMarkScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("gomme : dépôt et rejeu", RubberDepositScenarios.Verify);
        c.Run("gomme : tour enregistré et rejoué", () => RubberDepositScenarios.ReplayLap(c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("débris : retour sur piste et balayage", () => TrackDebrisScenarios.DepositAndSweep(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("débris : adhérence en virage", () => TrackDebrisScenarios.Cornering(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("débris : format et rejeu", () => TrackDebrisScenarios.FormatAndReplay(c.LoadSpecs(c.PorscheConfigPath)));
        // Les contrôles de surfaces et de carrossage mesurent le modèle de pneu, pas la suspension. Le premier prend un virage de 2,1 g demandé,
        // très au-delà de la limite, où l'issue (maintien ou tête-à-queue) dépend du moindre réglage de la voiture ; le second règle le carrossage par le modèle de pneu.
        // Ils tournent donc sur la Porsche à roue coulissante (LegacyPorsche), la voiture livrée est couverte par les autres contrôles.
        c.Run("gomme : adhérence en virage établi", () => RubberScenarios.Cornering(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("autobloquant à rampes : manifeste", () => RampLsdScenarios.Manifest(c.PorscheConfigPath));
        c.Run("autobloquant à rampes : virage lent en traction", () => RampLsdScenarios.SlowCornerUnderPower(c.PorscheConfigPath));
        c.Run("pont bloque : virage a rayon constant", () => SpoolDifferentialScenarios.ConstantRadiusCorner(c.LoadSpecs(c.VehicleManifest("2024_porsche_992_gt3_r"))));
        foreach (string benchVehicle in new[] { c.ReferenceVehicle, c.SecondVehicle, "porsche_992_gt3_cup" })
            c.Run($"banc réel : {benchVehicle}", () => HandlingBenchScenarios.Verify(c.LoadConfiguration(c.VehicleManifest(benchVehicle))));
        foreach (string stickVehicle in new[] { c.ReferenceVehicle, c.SecondVehicle, "porsche_992_gt3_cup" })
            c.Run($"retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h (base simulée, codeur, retard d'envoi, filtre 0/10/25 Hz, {stickVehicle})", () => FfbStickSlipScenarios.Verify(c.LoadConfiguration(c.VehicleManifest(stickVehicle))));
        c.Run("retour de force : volant lâché stable à haute vitesse (0, 100, 150 et 200 km/h, filtre 0/10/25 Hz, indycar_2026_road)", () => FfbStickSlipScenarios.Verify(c.LoadConfiguration(c.VehicleManifest("indycar_2026_road")), 0f, 100f, 150f, 200f));
    }
}
