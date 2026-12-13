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

/// <summary>Contrôles de retour de force, de temps réel, de commandes, de tableau de bord, de cockpit et d'essence.</summary>
internal static class ControlsCockpitChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("traitement, rejeu et cycle de vie du retour de force", FfbProcessingScenarios.Verify);
        c.Run("FFB : processeur remplaçable (catalogue, repli, équivalence au bit)", FfbProcessorCatalogScenarios.Verify);
        c.Run("FFB : processeur injecté (runtime simulé, profil, repli)", FfbProcessorCatalogScenarios.VerifyInjected);
        c.Run("runtime DirectInput : cadence configurée, statut et arrêt du travailleur", DirectInputRuntimeScenarios.VerifySimulatedLifecycle);
        c.Bench("boucle pilote : retard des axes par l'image", PilotAxisDelayBench.AxisDelayThroughImage);
        c.Run("axes rapides : équivalence avec la résolution de l'image, canal sans allocation", PilotLoopScenarios.FastAxesMatchImage);
        c.Bench("boucle pilote : retard des axes rapides", PilotAxisDelayBench.AxisDelayThroughFastChannel);
        c.Run("axes rapides : priorités", PilotLoopScenarios.FastAxisPriorities);
        c.Run("temps réel : zéro allocation sur le thread de simulation (session complète)", RealtimeAllocationScenarios.SimulationThread);
        c.Run("temps réel : zéro allocation du worker FFB", RealtimeAllocationScenarios.ForceFeedbackWorker);
        c.Run("temps réel : zéro allocation de la boucle sur la minuterie réelle", () => RealtimeAllocationScenarios.RealDeadlineWaiter(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("temps réel : zéro allocation du support de caméra capot (session sans puis avec ConfigureHoodMount)", () => RealtimeAllocationScenarios.HoodMountSession(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("temps réel : peloton de 31 adversaires, tous du mode nouveau, 1 000 Hz, sec puis pluie et gomme, série et 2 travailleurs", () => RealtimeBench.Peloton(c.PackagesDirectory, c.Sebring()));
        c.Bench("temps réel : pire cas du retard à 1 000 Hz", () => RealtimeBench.WorstCaseLateness(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("Fréquences temps réel par défaut : physique 1 000 Hz et FFB 360 Hz", () => FfbRateBench.DefaultRealtimeRates(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("Fréquence FFB temps réel : 2 000/1 000 Hz un envoi par lot, 400/360 Hz sans lot sauté", () => FfbRateBench.RealtimeFfbRate(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("profils, affectations, calibration et reconnexion simulée", ControlsScenarios.Verify);
        c.Run("contrôles : banque d'échantillons sans allocation", ControlsScenarios.VerifySampleBank);
        c.Run("réglages utilisateur par véhicule : FOV, siège, magasin et migration", VehicleSettingsScenarios.Verify);
        c.Run("commandes hors client : réglages du véhicule", CommandMappingScenarios.VehicleSettings);
        c.Run("commandes hors client : commande de conduite", CommandMappingScenarios.DrivingCommand);
        c.Run("tableau de bord : logique des LED, config invalide et config fictive", DashboardScenarios.Logic);
        c.Run("tableau de bord : LED du package Porsche", () => DashboardScenarios.Packages(c.PorscheConfigPath));
        c.Run("tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3", () => DashboardScenarios.AmgPackage(c.VehicleManifest("mercedes_amg_gt3")));
        c.Run("tableau de bord : écran gt3 de la 992 Cup", () => DashboardScenarios.CupPackage(c.VehicleManifest("porsche_992_gt3_cup")));
        c.Run("tableau de bord : signaux solveur, présentation et mémorisation ABS/TC", () => DashboardScenarios.SignalPath(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("point de passage optimal selon la courbe de couple", () => DashboardScenarios.UpshiftPoint(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("tableau de bord : seuils de l'état de piste et tendance de pluie", () => DashboardScenarios.RainHudThresholds());
        c.Run("limiteur de vitesse de stand", () => DashboardScenarios.PitLimiter(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("tableau de bord : signal rainLight", () => DashboardScenarios.RainLightSignal(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("cockpit : niveaux d’aides, répartition de freinage et signaux", () =>
        {
            CockpitScenarios.Levels();
            CockpitScenarios.PorscheConfiguration(c.PorscheConfigPath);
            CockpitScenarios.Signals(c.LoadSpecs(c.PorscheConfigPath));
        });
        c.Run("cockpit : 992 Cup sans ABS ni TC", () => CockpitScenarios.CupWithoutAids(c.VehicleManifest("porsche_992_gt3_cup")));
        c.Run("cockpit : section cockpit, écran et chrono de la Mercedes-AMG GT3", () => CockpitScenarios.AmgConfiguration(c.VehicleManifest(c.SecondVehicle)));
        c.Run("cockpit : ABS et antipatinage réglables (Mercedes-AMG GT3)", () => CockpitScenarios.Aids(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.RunTuned("cockpit : modulateur ABS à cycles (Mercedes-AMG GT3)", () => AbsModulatorScenarios.Verify(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle)), c.VehicleManifest(c.SecondVehicle), cycleRateTolerance: .25f));
        c.Run("cockpit : répartition de freinage (Mercedes-AMG GT3)", () => CockpitScenarios.BrakeBias(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("cockpit : cartographie de pédale (Mercedes-AMG GT3)", () => CockpitScenarios.ThrottleShape(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("cockpit : cartographies moteur (Mercedes-AMG GT3)", () => CockpitScenarios.EngineMaps(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("cockpit : signaux (Mercedes-AMG GT3)", () => CockpitScenarios.Signals(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("tableau de bord : signaux, point de passage optimal, limiteur de stand, carburant et températures (Mercedes-AMG GT3)", () =>
        {
            VehicleSpecs amgSpecs = c.LoadSpecs(c.VehicleManifest(c.SecondVehicle));
            DashboardScenarios.SignalPath(amgSpecs);
            DashboardScenarios.UpshiftPoint(amgSpecs);
            DashboardScenarios.PitLimiter(amgSpecs);
            DashboardScenarios.Fuel(amgSpecs, c.LoadConfiguration(c.VehicleManifest(c.SecondVehicle)));
            DashboardScenarios.EngineThermal(amgSpecs);
        });
        c.Run("cockpit : ABS et antipatinage réglables (Porsche 992)", () => CockpitScenarios.Aids(c.LoadSpecs(c.PorscheConfigPath)));
        c.RunTuned("cockpit : modulateur ABS à cycles (Porsche 992)", () => AbsModulatorScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath), c.PorscheConfigPath, cycleRateTolerance: .17f)); // Porsche guidée par cinématique : mesuré 16,4 %, tolérance ±17 %
        c.Run("cockpit : répartition de freinage (Porsche 992)", () => CockpitScenarios.BrakeBias(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("cockpit : cartographie de pédale (Porsche 992)", () => CockpitScenarios.ThrottleShape(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("cockpit : cartographies moteur (Porsche 992)", () => CockpitScenarios.EngineMaps(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("cockpit : commandes, réglages par véhicule et transmission au solveur", CockpitScenarios.ControlsAndSettings);
        c.Run("consommation de carburant et voyant de réserve", () => DashboardScenarios.Fuel(c.LoadSpecs(c.PorscheConfigPath), c.LoadConfiguration(c.PorscheConfigPath)));
        (string, VehicleConfiguration)[] FuelCars() => [("Porsche", c.LoadConfiguration(c.PorscheConfigPath)), ("Mercedes-AMG GT3", c.LoadConfiguration(c.VehicleManifest(c.SecondVehicle)))];
        c.Run("essence : charge par défaut au demi-plein", () => FuelScenarios.DefaultLoad(FuelCars()));
        c.Run("essence : FuelTankSpecs.At cohérent avec Combine", () => FuelScenarios.TankMatchesCombine(FuelCars()));
        c.Run("essence : charge variable, pilote combiné et refus", () => FuelScenarios.VariableLoad(FuelCars()));
        c.RunTuned("essence : masses de la Porsche à vide et à plein", () => FuelScenarios.Porsche(FuelCars()[0].Item2));
        c.RunTuned("essence : masses de la Mercedes-AMG GT3 à vide et à plein", () => FuelScenarios.Amg(FuelCars()[1].Item2));
        c.Run("températures moteur et alarme", () => DashboardScenarios.EngineThermal(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("delta chrono par rapport à la meilleure spéciale", () => DashboardScenarios.LapDelta(c.Sebring().Course));
    }
}
