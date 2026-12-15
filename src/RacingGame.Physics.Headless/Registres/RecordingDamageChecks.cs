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

/// <summary>Contrôles d'enregistrement, de dégâts, de synthèse des chocs et de vibrations.</summary>
internal static class RecordingDamageChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("enregistrement : tour du joueur rejoué à l'identique", () => RecordingScenarios.ReplayedIdentically(c.LoadConfiguration(c.PorscheConfigPath), c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("enregistrement : zéro allocation par pas", RecordingScenarios.ZeroAllocationPerStep);
        c.Run("enregistrement : réserve vide", RecordingScenarios.EmptyReserve);
        c.Run("enregistrement : hôte (essai de plus de 0,5 s écrit sous replays/, rechargé avec un verdict Exact)", RecordingScenarios.HostWritesLap);
        c.RunTuned("Dégâts : section Porsche (valeurs et zones des 16 sphères)", () => DamageScenarios.PorscheSpecs(c.PorscheConfigPath));
        c.Run("Dégâts : zone automatique d'une sphère sans champ", () => DamageScenarios.AutomaticZone(c.PorscheConfigPath));
        c.Run("Dégâts : manifeste sans section (Damage == null)", () => DamageScenarios.NoSection(c.PorscheConfigPath, c.VehicleManifest(c.SecondVehicle)));
        c.Run("Dégâts : mode dans le rejeu v3, version 2 refusée, mode transmis au solveur", () =>
            DamageScenarios.ReplayMode(c.LoadConfiguration(c.PorscheConfigPath), c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("Dégâts : choc frontal à 5, 30, 60 et 100 km/h (écrasement par zone, énergie dissipée bornée)", () => DamageScenarios.FrontalImpacts(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : glissade le long d'un mur et choc de coin avant gauche", () => DamageScenarios.SlideAndCorner(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : modes Off, VisualOnly et Full (trajectoire au bit près), reset, zéro allocation", () => DamageScenarios.ModesAndAllocation(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : roues faussées, direction, rupture et fuite de pneu", () => DamageScenarios.WheelsAndSteering(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : fuite de pneu en pression relative (baisse linéaire, 0 à plat, raideurs à plat, gaz parfaits absolus)", () => DamageScenarios.TirePressureLeak(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : déclenchement des fuites indépendant de la cadence (400, 1 000, 2 000 Hz, pic d'un pas)", () => DamageScenarios.LeakTriggerIndependentOfRate(c.LoadSpecs(c.PorscheConfigPath)));
        c.RunTuned("Dégâts : calibration Porsche (tour propre de Sebring mesuré sans verdict, à recalibrer ; atterrissage, écrasement frontal à 60 km/h)", () =>
            DamageScenarios.PorscheCalibration(c.Sebring(), c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
        c.RunTuned("Dégâts : calibration Mercedes-AMG GT3 (tour propre de Sebring mesuré sans verdict, à recalibrer ; frontal 60 km/h entre 0,20 et 0,45 m)", () =>
            DamageScenarios.PorscheCalibration(c.Sebring(), c.SecondVehicle, c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("Dégâts : deux chocs frontaux successifs à 30 km/h (géométrie de collision écrasée, second contact plus tard)", () => DamageScenarios.SuccessiveFrontalImpacts(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : aéro, refroidissement et moteur (appui, eau sur 60 s, surrégime, casse, moteur serré, VisualOnly)", () => DamageScenarios.AeroCoolingEngine(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Dégâts : tableau de bord damageWarning, force audio et réglage du mode", () => DamageScenarios.WarningAudioSetting(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("synthèse des chocs : déterminisme, niveaux, matières, vue, voix, allocations", ImpactSynthScenarios.Verify);
        c.Run("frottement contre un mur : silence, niveau, hauteur, déterminisme, allocations", ScrapeSynthScenarios.Verify);
        c.Run("branchement des chocs : filtrage par réglage, matière, gain, frottement, Studio muet", ImpactRoutingScenarios.Verify);
        c.Run("échantillons de choc : manifeste, paliers, variantes, fichiers absents", ImpactSampleScenarios.Verify);
        c.Run("champ acoustique : lecture, interpolation, matière, absences", AcousticFieldScenarios.Verify);
        c.Run("réverbération : modèle, lissage, réglages", ReverbScenarios.Verify);
        c.Run("réverbération appliquée : écouteur, vue, interrupteur, tentative", ReverbScenarios.VerifyApplied);
        c.Run("vibrations des roues dans l’habitacle : filtre, file, rééchantillonnage, stéréo, fondu, robustesse, configuration, Porsche", () => CabinVibrationScenarios.Verify(c.PorscheConfigPath, c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("vibrations des roues dans l’habitacle : configuration et réponse à la bosse de 30 mm (Mercedes-AMG GT3)", () =>
            CabinVibrationScenarios.Verify(c.VehicleManifest(c.SecondVehicle), c.LoadSpecs(c.VehicleManifest(c.SecondVehicle)), shared: false, delayToleranceSteps: 2f));
    }
}
