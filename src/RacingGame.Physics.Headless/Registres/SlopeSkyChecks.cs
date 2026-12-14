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

/// <summary>Contrôles de dévers, de frontend, de ciel, d'hôte et d'architecture.</summary>
internal static class SlopeSkyChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("dévers : A, sans drapeau, 31° en travers (hauteurs de bande)", () => TireContactSlopeScenarios.CaseA(c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
        c.Run("dévers : B, avec drapeau, 31° en travers (patch dans le plan tangent)", () => TireContactSlopeScenarios.CaseB(c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
        c.Run("dévers : C1, sans drapeau, 31° en long (hauteurs de bande)", () => TireContactSlopeScenarios.CaseC1(c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
        c.Run("dévers : C2, avec drapeau, 31° en long (patch dans le plan tangent)", () => TireContactSlopeScenarios.CaseC2(c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
        c.Run("dévers : D, 5° avec et sans drapeau (inchangé)", () => TireContactSlopeScenarios.CaseD(c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
        c.Run("dévers : E, marche sur sol plat avec et sans drapeau (inchangé)", () => TireContactSlopeScenarios.CaseE(c.LoadSpecs(c.VehicleManifest("porsche_992_gt3_cup"))));
        c.Run("json : configuration, empreintes des véhicules, des surfaces et des spéciales (identiques avant et après le JSON généré)", () => JsonContextScenarios.Verify(c.PackagesDirectory, c.StagesDirectory));
        c.Run("frontend : repères moteur (Godot, Unreal, Unity) : positions, directions, rotations, bits Godot et aller-retour", EngineCoordinatesScenarios.Verify);
        c.Run("frontend : caméra (cycle des vues, poursuite, convergence du lissage, FOV, zéro allocation)", CameraRigScenarios.Verify);
        c.Run("replay tv : postes (droite, virage à gauche, droite courte, sol relevé, TryLift)", ReplayTvScenarios.VerifyPosts);
        c.Run("replay tv : poses (hélicoptère, poste Tele et Ground, roue)", ReplayTvScenarios.VerifyPoses);
        c.Run("replay tv : montage (droite à 30 m/s, voiture arrêtée, saut, déterminisme, 0 allocation)", ReplayTvScenarios.VerifyEditing);
        c.Run("replay tv : hôte (droite de 600 m, plans 5, 1, 3, 1)", ReplayTvScenarios.VerifyHost);
        c.Run("mode photo : optique et état", PhotoModeScenarios.Verify);
        c.Run("frontend : météo et gomme (extrêmes sec et pluie maximale, lissage monotone, bande droite de 100 m)", FrontendWeatherScenarios.Verify);
        c.Run("ciel : éphéméride (temps sidéral, soleil, lune, phase, culminations, directions monde)", SkyEphemerisScenarios.Verify);
        c.Run("ciel : horloge du site (heure locale vers UTC, trou et répétition d'heure d'été, site.json)", () => SiteClockScenarios.Verify(c.StagesDirectory));
        c.Run("ciel : éclairage (disque, transmittance, ciel diffus, décalage d'exposition)", SkyLightScenarios.Verify);
        c.Run("ciel : nuit (lune, phase, étoiles, émissifs, rotation céleste, règle des phares)", NightSkyScenarios.Verify);
        c.Run("température de couleur : le cœur seul convertit K en couleur, contrat et JSON de description (1900, 4000, 5600, 6500 K)", () => ColorTemperatureScenarios.Verify(c.StagesDirectory));
        c.Run("ciel : climat (température du jour, interpolation mensuelle, préréglage proposé, brume, air chaud)", ClimateScenarios.Verify);
        c.Run("ciel : saisons (feuillage, couleurs d'automne, floraison, décalage en latitude, herbe)", SeasonScenarios.Verify);
        c.Run("ciel : horloge de séance (instant UTC accéléré, changement d'heure, pas de republication, rejeu)", SessionClockScenarios.Verify);
        c.Run("vue du ciel : blocs FrameView.Sky et FrameView.Season (mode Actuel, Road Atlanta à 13 h 30 en juin, saisons de janvier et d'octobre, site absent, zéro allocation)", () => SkyViewScenarios.Verify(c.StagesDirectory));
        c.Run("frontend : catalogues (véhicules et spéciales via DirectoryContentStore, identifiants et ordre)", FrontendContentScenarios.Verify);
        c.Run("frontend : réglages (aller-retour JSON, fichier absent et JSON corrompu ramenés aux défauts, bornes)", FrontendSettingsScenarios.Verify);
        c.Run("host : frameview (tailles, absence de référence, cas Unreal, ordre des roues, version, zéro allocation)", FrameViewScenarios.Verify);
        c.Run("host : gamehost (Create, Start, 120 Tick, zéro allocation, Dispose sans thread, empreinte au bit contre SessionComposer)", GameHostScenarios.Verify);
        c.Run("host : gamehost, peluche (volumes de contact renvoyés à chaque image : même état qu'après un envoi unique)", FrontiereClientScenarios.VerifyKeychainContactsResent);
        c.Run("architecture : dépendances des projets", ArchitectureScenarios.Verify);
        c.Run("architecture : composants (dossier = espace de noms)", ArchitectureScenarios.VerifyComponents);
        c.Run("garde-fous : builds négatifs de G1 à G7 et témoins conformes", GardeFousScenarios.Verify);
    }
}
