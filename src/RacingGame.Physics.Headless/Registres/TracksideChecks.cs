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

/// <summary>Contrôles des barrières pneus, des mobiles, du bord de piste et de l'étude bord de piste.</summary>
internal static class TracksideChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("barrières pneus : contacts et butée", () => TireBarrierScenarios.Contact(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("barrières pneus : état partagé et reset", () => TireBarrierScenarios.SharedAndReset(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("barrières pneus : manifeste et repli", () => TireBarrierScenarios.Manifest(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("barrières pneus : couverture dernier virage Sebring", () => TireBarrierCoverageScenarios.SebringLastTurn(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("barrières pneus : aucun rejet au chargement", () => TireBarrierCoverageScenarios.NoRejectedEntry(c.StagesDirectory));
        c.Run("choc pneus : ChocPneus", () => ChocPneusScenarios.Run(Path.Combine(c.StagesDirectory, "sebring"), c.LoadConfiguration(c.VehicleManifest(c.ReferenceVehicle)), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("barrières pneus : TireBarrierCullingFingerprint", () => TireBarrierCullingScenarios.Fingerprint(c.StagesDirectory, c.LoadConfiguration(c.VehicleManifest(c.ReferenceVehicle)), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("barrières pneus : TireBarrierOptionOff", () => TireBarrierOptionScenarios.Off(Path.Combine(c.StagesDirectory, "sebring"), c.LoadConfiguration(c.VehicleManifest(c.ReferenceVehicle)), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("barrières pneus : empreinte sans configuration", () => TireBarrierScenarios.UnconfiguredFingerprint(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("barrières pneus : cycle passif et jonction", TireBarrierScenarios.CycleAndJunction);
        c.Run("barrières pneus : TireBarrierHysteresisCases", TireBarrierHysteresisScenarios.Cases);
        c.Run("barrières pneus : TireBarrierHysteresisPassive", TireBarrierHysteresisScenarios.Passive);
        c.Run("barrières pneus : TireBarrierHysteresisLegacy", TireBarrierHysteresisScenarios.Legacy);
        c.Run("mobiles bord de piste : état commun et impulsions", MobileObjectScenarios.SharedContact);
        c.Run("mobiles bord de piste : sommeil réveil et snapshot", MobileObjectScenarios.SleepWakeAndSnapshot);
        c.Run("mobiles bord de piste : balayage et contact entre objets", MobileObjectScenarios.FastAndObjectContact);
        c.Run("mobiles bord de piste : rupture et réinitialisation", MobileObjectScenarios.BreakingAndReset);
        c.Run("mobiles bord de piste : empreinte sans configuration", () => MobileObjectScenarios.UnconfiguredFingerprint(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("mobiles bord de piste : manifeste et repli", () => MobileObjectScenarios.Manifest(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("mobiles bord de piste : GrilleIdentiqueBoucle", () => MobileObjectScenarios.GrilleIdentiqueBoucle(Path.Combine(c.StagesDirectory, "sebring"), c.LoadConfiguration(c.VehicleManifest(c.ReferenceVehicle)), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("mobiles bord de piste : PublicationTousCircuits", () => MobileObjectScenarios.PublicationTousCircuits(c.StagesDirectory, c.LoadConfiguration(c.VehicleManifest(c.ReferenceVehicle)), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("mobiles bord de piste : PublicationTousCircuitsSansPlafond", MobileObjectScenarios.PublicationTousCircuitsSansPlafond);
        c.Run("bord de piste : ConeProjete", () => BordDePisteScenarios.ConeProjete(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("bord de piste : PlotPercuteParRoue", () => BordDePisteScenarios.PlotPercuteParRoue(Path.Combine(c.StagesDirectory, "sebring"), c.LoadSpecs(c.VehicleManifest("indycar_2026_road"))));
        c.Run("bord de piste : ReglageAbsentActif", BordDePisteScenarios.ReglageAbsentActif);
        c.Run("bord de piste : PanneauIntactLent", () => BordDePisteScenarios.PanneauIntactLent(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("bord de piste : PanneauCasseRapide", () => BordDePisteScenarios.PanneauCasseRapide(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("bord de piste : OptionCoupee", () => BordDePisteScenarios.OptionCoupee(Path.Combine(c.StagesDirectory, "sebring"), c.LoadConfiguration(c.VehicleManifest(c.ReferenceVehicle)), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("bord de piste : DebrisCasse", () => BordDePisteScenarios.DebrisCasse(Path.Combine(c.StagesDirectory, "sebring")));
        c.Run("bord de piste : DebrisAbsentSansObjet", BordDePisteScenarios.DebrisAbsentSansObjet);
        c.Run("bordpiste : table de liaison (rang, parent, famille, clip, liaisons)", TracksideBindingScenarios.Table);
        c.Run("bordpiste : mobiles racines à clé replace résoluble", TracksideBindingScenarios.RootsResolvable);
        foreach (int hz in new[] { 1000, 2000 })
            c.Bench($"barrières pneus : cadence chargée {hz} Hz", () => RealtimeBench.TireBarrierCadence(c.LoadSpecs(c.PorscheConfigPath), hz));
        c.Run("pilote Sebring : rejeu à 60 et 144 images/s", () => TracksidePilotScenarios.Replay(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        foreach (int hz in new[] { 1000, 2000 })
        foreach (bool loaded in new[] { false, true })
            c.Bench($"pilote Sebring {hz} Hz {(loaded ? "chargé" : "référence")}",
                () => RealtimeBench.TracksidePilot(c.LoadSpecs(c.PorscheConfigPath), c.Sebring(), hz, loaded));

        if (Environment.GetEnvironmentVariable("RG_TRACKSIDE_STUDY") is "1" or "reference")
        {
            foreach (float speed in new[] { 5f, 35f, 90f })
                c.Run($"étude bord de piste choc frontal {speed} m/s", () => TracksideStudy.Frontal(c.LoadSpecs(c.PorscheConfigPath), c.Sebring(), speed));
            c.Run("étude bord de piste réveil après repos", () => TracksideStudy.StrikeAgain(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
            c.Run("étude bord de piste deux voitures", () => TracksideStudy.TwoCars(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
            c.Run("étude bord de piste remise à zéro", () => TracksideStudy.ResetAttempt(c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
            foreach (int hz in new[] { 1000, 2000 })
            {
                c.Bench($"étude bord de piste coût du choc {hz} Hz", () => TracksideBench.ImpactCost(c.LoadSpecs(c.PorscheConfigPath), c.Sebring(), hz));
                foreach (bool prototype in new[] { false, true })
                foreach (int count in new[] { 0, 1, 32 })
                    c.Bench($"étude bord de piste {(prototype ? "prototype" : "référence")} {hz} Hz, {count} plots",
                        () => TracksideBench.Benchmark(c.LoadSpecs(c.PorscheConfigPath), c.Sebring(), hz, count, prototype));
            }
        }
    }
}
