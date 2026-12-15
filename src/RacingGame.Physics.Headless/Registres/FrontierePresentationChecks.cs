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

/// <summary>Contrôles de fonctionnalités, d'équivalences, de vent, de présentation et de scène.</summary>
internal static class FrontierePresentationChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("fonctionnalités : désactivées (adversaires, eau, saisons, billes, oiseaux, audio, traces, dégâts éteints : aucun module composé, 0 octet par Tick, blocs à default, solveur identique à la session aux modules de présentation allumés)", FonctionnalitesDesactiveesScenarios.Verify);
        c.Run("fonctionnalités complètes (chaque entrée de HostFeatures.All : données, lecture Godot ou dérogation motivée, scénario et ancre de documentation existants ; registre incomplet refusé)", FonctionnalitesRegistreScenarios.Verify);
        c.Run("frontière : équivalence chargement véhicule(VehicleInfo contre VehicleSpecs, zones de dégâts, pose de départ Godot, section visuelle)", FrontiereChargementScenarios.Verify);
        c.Run("frontière : équivalence chargement piste (longueur, points de contrôle, grilles de gomme et d'eau, maillage de superposition, météo programmée, composé)", FrontiereChargementPisteScenarios.Verify);
        c.Run("frontière : équivalence caisse (vitesse angulaire et carrossage des roues, mouvement de caisse, drapeaux, hub, repli sans vitesse mesurée ; 600 images)", () => FrontiereCaisseScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath)));
        c.RunTuned("frontière : équivalence pneus (six vecteurs, 96 cellules, masque de présence, formes et profils du HUD, émissions cumulées, aéro active ; 600 images)", () => FrontierePneusScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("frontière : équivalence tableau de bord (29 signaux et masque, identifiants jumeaux par réflexion, chrono, entrées ; 600 images)", () => FrontiereTableauScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("frontière : équivalence dégâts et essuie-glaces (poids de zone, becquet et aileron, quatre lames ; 200 images)", FrontiereDegatsScenarios.Verify);
        c.Run("frontière : dégâts lus par tous les clients (bloc Damage, décisions en attente)", FrontiereDegatsClientsScenarios.VerifyRead);
        c.Run("frontière : dégâts des adversaires (non calculés par la session, documentés)", FrontiereDegatsClientsScenarios.VerifyOpponents);
        c.Run("frontière : équivalence configuration et tableau de bord (essuie-glaces, écrans, noms de pages ; Porsche et AMG)", () => FrontiereConfigurationScenarios.Verify(c.PorscheConfigPath, c.VehicleManifest(c.SecondVehicle)));
        c.Run("frontière : équivalence gomme et eau (textures publiées contre FoldRubber et FoldWater, taille et format, maillage prêt, Tick sans allocation)", FrontiereGommeScenarios.Verify);
        c.Run("frontière : équivalence météo (aspect lissé, débit, tendance, état de piste en piste et hors piste, composé ; 3 chronologies, 20 s)", FrontiereMeteoScenarios.Verify);
        c.Run("vent : modèle (moyennes, direction, rafales bornées, calme, reproductibilité au bit, 0 allocation)", WindScenarios.VerifyModel);
        c.Run("vent : souffle (8 voitures rapides les plus proches lues dans FrameView, compte nul à l'arrêt, ordre, 0 allocation)", WindScenarios.VerifyWake);
        c.Run("vent : publié (axes Godot et Unreal pour 45°, Calm et sans Wind nuls, ActsOnCar faux publié, défilement figé en pause, 0 allocation)", WindScenarios.VerifyPublished);
        c.Run("frontière : meteo publiee(nuages et température de WeatherView, interpolés à t = 50 s ; 0,2 et 20 sans chronologie)", FrontiereMeteoScenarios.VerifyPublished);
        c.Run("frontière : équivalence caméra et rejeu (vues, siège, regard arrière, caméra libre en orbite et en vol, statut du rejeu)", FrontiereCameraScenarios.Verify);
        c.Run("frontière : équivalence entrées (actions, caméra libre, ancrages, pose affichée, vitesse, rejeu, file d'événements, jumelles par réflexion ; 0 octet par appel)", () => FrontiereEntreesScenarios.Verify());
        c.Run("frontière : équivalence réglages et menus (météo, gomme, simulation, importation, réglages du véhicule, conditions de session, jumelles par réflexion)", FrontiereReglagesScenarios.Verify);
        c.Run("frontière : équivalence simulations (corps du pilote, peluche, filet de vitre, eau du pare-brise, voyants ; hachés des bits, 1 200 pas)", FrontiereSimulationsScenarios.Verify);
        c.Run("frontière : rejeu refusé au lancement (erreur rendue par la session, aucun processus démarré)", FrontiereRejeuScenarios.LancementRefuse);
        c.Run("frontière : équivalence rejeu et catalogues (véhicules, spéciales, scène visuelle, repère de Godot, verdicts de rejeu : exact, 2 avertissements, 2 refus, 5 erreurs)", FrontiereRejeuScenarios.Verify);
        c.Run("frontière : équivalence pilote et vue (torse, tête, angles et ViewMotionPercent à 0, 100 et 200 % contre DriverBodyDynamics)", FrontierePariteScenarios.VerifyDriverAndView);
        c.Run("frontière : équivalence abri de pluie (caméra dedans, au bord et dehors d'un passage synthétique)", FrontierePariteScenarios.VerifyShelter);
        c.Run("frontière : équivalence surface (état de surface, disques, film d'eau : repos, 50 m/s, gravier, pluie, bitume mouillé, marche arrière, freinage, rayures, Reset)", FrontierePresentationScenarios.Surface);
        c.Run("frontière : équivalence HUD (textes, essence, volant, pneus et bandes, météo, rejeu)", FrontierePresentationScenarios.Hud);
        c.Run("frontière : équivalence écrans (créneaux de l'écran de bord : temps, écart, prédit, vitesse, rapport, essence)", FrontierePresentationScenarios.Ecrans);
        c.Run("frontière : équivalence météo de présentation (mirage, pluie et vitesse de caméra, nuages, couverture lissée)", FrontierePresentationScenarios.MeteoPresentation);
        c.Run("frontière : équivalence émissions (compteurs en particules, plafonds, reliquat, styles de sol)", FrontierePresentationScenarios.Emissions);
        c.Run("particules : pneus (genres, nombres, enveloppes)", ParticuleScenarios.Pneus);
        c.Run("particules : repères Godot et Unreal", ParticuleScenarios.Reperes);
        c.Run("particules : gerbes (proue et jet, toutes voitures, portée)", ParticuleScenarios.Gerbes);
        c.Run("particules : déterminisme, capacité, reset, sans allocation", ParticuleScenarios.Etat);
        c.Run("particules : apparences (table de l'hôte)", ParticuleScenarios.Apparences);
        c.Run("frontière : équivalence caméras (plan de rejeu, poursuite, cap lissé, embarquée)", FrontierePresentationScenarios.Cameras);
        c.Run("frontière : réglages d'image par moteur (look.render : quatre circuits, bornes, clés absentes)", FrontiereSceneScenarios.VerifyRenderLook);
        c.Run("frontière : matrices de couleur (cas de référence, bornes, clés absentes, quatre circuits)", FrontiereSceneScenarios.VerifyColorMatrices);
        c.Run("frontière : matrices de couleur sur les matériaux multicouches (calque RoadTone : shader Godot, maître et import Unreal)", FrontiereMulticoucheTonScenarios.VerifyMultilayerRoadTone);
        c.Run("frontière : équivalence scène de piste : matériaux et aspect (familles, look, passages couverts, rubans ; sebring, sebring, daytona)", FrontiereSceneScenarios.VerifyAppearance);
        c.Run("frontière : équivalence scène de piste : placement (hachages, herbe, plantes et bord de piste de Sebring)", FrontiereSceneScenarios.VerifyPlacement);
        c.Run("végétation : aucune couronne ne traverse un mur (long_beach)", () => VegetationMursScenarios.Verify("long_beach"));
        c.Run("frontière : densité de l'herbe (table publiée = loi de référence à 0,01 près, bornes et paliers, JSON de description)", () => GrassDensityScenarios.Verify(c.StagesDirectory));
        c.Run("frontière : équivalence scène de véhicule(œil du pilote, pivot du volant, nœuds de roue ; chaque voiture)", FrontiereSceneScenarios.VerifyVehicle);
    }
}
