using RacingGame.Harness;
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

/// <summary>Contrôles de chocs, d'audio, de suspension, de contrat de véhicule et de parc.</summary>
internal static class ImpactAudioChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("chocs de carrosserie : fenêtre, réfractaire, frottement, zones, 400 et 1000 Hz, allocations", ChassisImpactScenarios.Verify);
        c.Run("chocs de roue : butée, retombée, vibreur, réfractaire, 400 et 1000 Hz, allocations", WheelImpactScenarios.Verify);
        c.Run("conditionnement audio, surfaces, file d’événements et resets", AudioScenarios.Verify);
        c.Run("réglages audio : défauts, bornes, fichier absent ou invalide, aller-retour", AudioSettingsScenarios.Verify);
        c.Run("audio FMOD : DLL préchargées d’un autre dossier (hôte sous Unreal), une seule copie utilisée", FmodPreloadScenarios.Verify);
        c.Run("audio FMOD Studio : bornes des paramètres, rupteur, rapport unique, glissement, bascule de caméra, manifeste Porsche", () => StudioAudioScenarios.Verify(c.PorscheConfigPath));
        c.Run("audio FMOD Studio : son moteur (accélérateur vu par la combustion, un son par rapport, cap de la voiture, pétarades, turbo, antipatinage)", () =>
            StudioEngineSoundScenarios.Verify(c.VehicleManifest("porsche_992_gt3_cup")));
        c.Run("audio FMOD Studio : manifeste de la Mercedes-AMG GT3 (banque, vibration d’habitacle, rôles, mappage sur son profil)", () =>
            StudioAudioScenarios.Verify(c.VehicleManifest(c.SecondVehicle), "audio/rss_gtm_mercer_v8.bank", shared: false));
        c.RunTuned("composé de pneu par essieu : profils migrés à l’identique, compound arrière propre, valeurs refusées", () => TireCompoundScenarios.Verify(c.PorscheConfigPath));
        c.Run("cinématique de suspension : double triangle (parallélogramme, angles statiques, Ackermann, braquage induit, centre de roulis, leviers), dérivées, tables, zéro allocation", SuspensionKinematicsScenarios.Verify);
        c.Run("suspension guidée : réponse de la caisse et de la roue identique à 400, 1 000 et 2 000 Hz", () => SuspensionFrequenceScenarios.Verify(c.PorscheConfigPath));
        c.Run("butée de torsion : vitesse relative annulée par impulsions égales et opposées (poutre et pont rigide)", () => SuspensionFrequenceScenarios.VerifyTwistStop(c.PorscheConfigPath));
        c.Run("rugosité de la route : profil de hauteur par le pneu et la suspension, sans énergie injectée, même réponse à 400 et 2 000 Hz", () => SuspensionFrequenceScenarios.VerifyRoadProfile(c.PorscheConfigPath));
        c.RunTuned("rayon par essieu : hauteur de roue au repos, roue libre à 30 m/s, valeur par défaut et refus (Porsche 992 GT3 R)", () => WheelRadiusScenarios.Verify(c.PorscheConfigPath));
        c.RunTuned("rayon par essieu : frontière (SessionInfo avant 0,3175, vitesse angulaire publiée v/(R−δ/3) à 20 m/s, repli par essieu)", () => WheelRadiusScenarios.VerifyFrontier(c.PorscheConfigPath));
        c.Run("constantes physiques des pneus dans le manifeste : défauts à l’identique, surcharges, valeurs refusées", () => TireConstantsScenarios.Verify(c.PorscheConfigPath));
        c.Run("contrat des véhicules : chaque package se charge, se pose, accélère, freine, tourne, couple FFB borné", () => VehicleContractScenarios.Verify(c.PackagesDirectory));
        c.Run("contacts de caisse : roues dans l'enveloppe des sphères face à un mur, tous les véhicules", () => CouvertureRouesScenarios.Verify(c.PackagesDirectory));
        c.Run("véhicule IndyCar : charge et cohérence des unités et de la géométrie des roues", () => VehicleContractScenarios.VerifyIndyCarGeometry(c.PackagesDirectory));
        c.Run("véhicule IndyCar : banc des trois montes Firestone", () => VehicleContractScenarios.VerifyIndyCarTires(c.PackagesDirectory));
        c.Run("modèle obligatoire : manifeste sans physicsModel refusé, VehicleSpecs sans modèle refusé par le solveur", () => ModeleObligatoireScenarios.Verify(c.PackagesDirectory));
        c.Run("données du pneu : clés retirées refusées (radial à source unique, clés de composé sans effet)", () => DonneesPneuScenarios.Verify(c.PackagesDirectory));
        c.Run("carrossage : poussée active en mode physicsModel (quatre voitures, ΔFy avec et sans clés, anciennes clés refusées)", () => CarrossageScenarios.Verify(c.PackagesDirectory));
        foreach (string folder in VehiclePackages.PackageFolders(c.PackagesDirectory))
            c.Run($"Empreinte du mode nouveau au bit près : {Path.GetFileName(folder)}, 400 et 1 000 Hz, dix manœuvres", () => SolverFingerprintScenarios.VerifyNewModel(folder, c.UpdateFingerprints));
        foreach (ComponentCharacterizationScenarios.Variant variant in ComponentCharacterizationScenarios.Variants)
            c.Run($"Caractérisation des composants au bit près : {variant.Name}", () => ComponentCharacterizationScenarios.Verify(c.PackagesDirectory, variant.Name));
        PhysiqueModeleScenarios.Register(c.Run, c.PackagesDirectory, c.Sebring);
        ParcCouverture.Register(c.Run, c.PackagesDirectory);
        ParcIndyCar.Register(c.Run, c.RunTuned, c.PackagesDirectory);
    }
}
