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

/// <summary>Contrôles d'ABS, de glisse et de retournement, de calibrage, de vibreurs et de bosses.</summary>
internal static class RolloverKerbChecks
{
    public static void Register(SuiteContext c)
    {
        c.RunTuned("ABS et antipatinage comparés à la même voiture sans aides (Porsche 992)", () =>
            CalibrationScenarios.VerifyDriverAids("Porsche 992 GT3 R", c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("glisse avant de se retourner : cercle de 35 m à vitesse croissante, inclinaison sous 12° (quatre voitures)", () =>
        {
            foreach (string id in new[] { "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup", c.ReferenceVehicle })
                RolloverScenarios.SlidesBeforeRolling(id, c.LoadSpecs(c.VehicleManifest(id)));
        });
        c.Run("glisse avant de se retourner : replay du joueur, IndyCar au virage 6 de Long Beach (commandes rejouées, inclinaison sous 12°)", () =>
            RolloverScenarios.PlayerReplay("indycar_2026_road", c.LoadConfiguration(c.VehicleManifest("indycar_2026_road")), c.LoadStage("long_beach"),
                Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "..", "replays", "indycar-long-beach-virage6-retournement.rgreplay")));
        c.Run("virage à grand rayon avec appui aéro (Porsche 992)", () =>
            DynamicsScenarios.DownforceCornering("Porsche 992 GT3 R", c.LoadSpecs(c.PorscheConfigPath)));
        c.RunTuned("calibrage Mercedes-AMG GT3 : ABS et antipatinage comparés à la même voiture sans aides", () =>
            CalibrationScenarios.VerifyDriverAids("Mercedes-AMG GT3", c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        // Bandes E1, E2, E4 : targets/mercedes_amg_gt3.json (groupe straight).
        c.RunTuned("calibrage Mercedes-AMG GT3 : accélération, freinage 200-0, vitesse atteinte et points de passage des rapports", () =>
            CalibrationScenarios.VerifyPerformance("Mercedes-AMG GT3", c.LoadSpecs(c.VehicleManifest(c.SecondVehicle)),
                CalibrationScenarios.PerformanceBands.From(c.SecondVehicle)));
        c.Run("virage à grand rayon avec appui aéro (Mercedes-AMG GT3)", () =>
            DynamicsScenarios.DownforceCornering("Mercedes-AMG GT3", c.LoadSpecs(c.VehicleManifest("mercedes_amg_gt3"))));
        c.Run("sondes de caisse au repos : aucune au contact (Porsche 992 et Mercedes-AMG GT3)", () =>
        {
            DynamicsScenarios.RestingChassisClearance("Porsche 992 GT3 R", c.LoadSpecs(c.PorscheConfigPath));
            DynamicsScenarios.RestingChassisClearance("Mercedes-AMG GT3", c.LoadSpecs(c.VehicleManifest("mercedes_amg_gt3")));
        });
        c.Run("vibreurs : Porsche sur le premier vibreur en ligne droite de Sebring", () =>
        {
            StageSetup sebring = c.Sebring();
            VehicleSpecs baseline = c.LoadSpecs(c.PorscheConfigPath);
            foreach (float damping in new[] { 1f, .6f, 1.6f })
                foreach (float spring in new[] { 1f, .75f })
                {
                    VehicleSpecs v = baseline;
                    v.FrontSuspension = baseline.GetSuspension(true) with { DampingNsPerMeter = baseline.GetSuspension(true).DampingNsPerMeter * damping, SpringRateNPerMeter = baseline.GetSuspension(true).SpringRateNPerMeter * spring };
                    v.RearSuspension = baseline.GetSuspension(false) with { DampingNsPerMeter = baseline.GetSuspension(false).DampingNsPerMeter * damping, SpringRateNPerMeter = baseline.GetSuspension(false).SpringRateNPerMeter * spring };
                    Console.WriteLine($"  -- amortisseur ×{damping}, ressorts ×{spring}");
                    KerbScenarios.KerbCrossing(v, sebring.Terrain, sebring.Course.Road, .15f);
                }
        });
        c.Run("bosses : balayage de mesure (Porsche 992)", () =>
        {
            VehicleSpecs baseline = c.LoadSpecs(c.PorscheConfigPath);
            Console.WriteLine($"  débattement {baseline.GetSuspension(true).TravelMeters * 1000f:F0} mm, avant {baseline.GetSuspension(true).EstimateStaticCompressionMeters(baseline.MassKg * 9.80665f * .22f) * 1000f:F0} mm statique");
            BumpScenarios.Sweep("base", baseline);
            VehicleSpecs stop = baseline;
            stop.FrontSuspension = baseline.GetSuspension(true) with { HydraulicDampers = new(6500, 6500, 6500, .65f, 25000f, 2f) };
            stop.RearSuspension = baseline.GetSuspension(false) with { HydraulicDampers = new(6500, 6500, 6500, .65f, 25000f, 2f) };
            BumpScenarios.Sweep("butée", stop);
            VehicleSpecs soft = baseline;
            soft.FrontSuspension = baseline.GetSuspension(true) with { HydraulicDampers = new(6500, 3500, 8000, .65f, 25000f, 2f) };
            soft.RearSuspension = baseline.GetSuspension(false) with { HydraulicDampers = new(6500, 3500, 8000, .65f, 25000f, 2f) };
            BumpScenarios.Sweep("blow-off+butée", soft);
        });
    }
}
