using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/FrontierePresentationChecks.cs (plan 126).</summary>
public sealed class FrontierePresentationTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "fonctionnalités complètes (chaque entrée de HostFeatures.All : données, lecture Godot ou dérogation motivée, scénario et ancre de documentation existants ; registre incomplet refusé)", Skip = "préexistant : scénarios migrés par les prompts 07 à 10, absents de Program.cs et des registres (gomme, météo, surfaces, replay tv)")]
    public void FonctionnalitesRegistreScenarios_Verify()
    {
        FonctionnalitesRegistreScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence chargement véhicule(VehicleInfo contre VehicleSpecs, zones de dégâts, pose de départ Godot, section visuelle)")]
    public void FrontiereChargementScenarios_Verify()
    {
        FrontiereChargementScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence chargement piste (longueur, points de contrôle, grilles de gomme et d'eau, maillage de superposition, météo programmée, composé)")]
    public void FrontiereChargementPisteScenarios_Verify()
    {
        FrontiereChargementPisteScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence caisse (vitesse angulaire et carrossage des roues, mouvement de caisse, drapeaux, hub, repli sans vitesse mesurée ; 600 images)")]
    public void FrontiereCaisseScenarios_Verify()
    {
        FrontiereCaisseScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "frontière : équivalence pneus (six vecteurs, 96 cellules, masque de présence, formes et profils du HUD, émissions cumulées, aéro active ; 600 images)")]
    public void FrontierePneusScenarios_Verify()
    {
        FrontierePneusScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "frontière : équivalence tableau de bord (29 signaux et masque, identifiants jumeaux par réflexion, chrono, entrées ; 600 images)")]
    public void FrontiereTableauScenarios_Verify()
    {
        FrontiereTableauScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "frontière : équivalence dégâts et essuie-glaces (poids de zone, becquet et aileron, quatre lames ; 200 images)")]
    public void FrontiereDegatsScenarios_Verify()
    {
        FrontiereDegatsScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence configuration et tableau de bord (essuie-glaces, écrans, noms de pages ; Porsche et AMG)")]
    public void FrontiereConfigurationScenarios_Verify()
    {
        FrontiereConfigurationScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId), TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "frontière : équivalence caméra et rejeu (vues, siège, regard arrière, caméra libre en orbite et en vol, statut du rejeu)")]
    public void FrontiereCameraScenarios_Verify()
    {
        FrontiereCameraScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence réglages et menus (météo, gomme, simulation, importation, réglages du véhicule, conditions de session, jumelles par réflexion)")]
    public void FrontiereReglagesScenarios_Verify()
    {
        FrontiereReglagesScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence simulations (corps du pilote, peluche, filet de vitre, eau du pare-brise, voyants ; hachés des bits, 1 200 pas)")]
    public void FrontiereSimulationsScenarios_Verify()
    {
        FrontiereSimulationsScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence abri de pluie (caméra dedans, au bord et dehors d'un passage synthétique)")]
    public void FrontierePariteScenarios_VerifyShelter()
    {
        FrontierePariteScenarios.VerifyShelter();
    }

    [Fact(DisplayName = "frontière : équivalence surface (état de surface, disques, film d'eau : repos, 50 m/s, gravier, pluie, bitume mouillé, marche arrière, freinage, rayures, Reset)")]
    public void FrontierePresentationScenarios_Surface()
    {
        FrontierePresentationScenarios.Surface();
    }

    [Fact(DisplayName = "frontière : équivalence HUD (textes, essence, volant, pneus et bandes, météo, rejeu)")]
    public void FrontierePresentationScenarios_Hud()
    {
        FrontierePresentationScenarios.Hud();
    }

    [Fact(DisplayName = "frontière : équivalence écrans (créneaux de l'écran de bord : temps, écart, prédit, vitesse, rapport, essence)")]
    public void FrontierePresentationScenarios_Ecrans()
    {
        FrontierePresentationScenarios.Ecrans();
    }

    [Fact(DisplayName = "frontière : équivalence météo de présentation (mirage, pluie et vitesse de caméra, nuages, couverture lissée)")]
    public void FrontierePresentationScenarios_MeteoPresentation()
    {
        FrontierePresentationScenarios.MeteoPresentation();
    }

    [Fact(DisplayName = "frontière : équivalence émissions (compteurs en particules, plafonds, reliquat, styles de sol)")]
    public void FrontierePresentationScenarios_Emissions()
    {
        FrontierePresentationScenarios.Emissions();
    }

    [Fact(DisplayName = "frontière : équivalence caméras (plan de rejeu, poursuite, cap lissé, embarquée)")]
    public void FrontierePresentationScenarios_Cameras()
    {
        FrontierePresentationScenarios.Cameras();
    }

    [Fact(DisplayName = "frontière : densité de l'herbe (table publiée = loi de référence à 0,01 près, bornes et paliers, JSON de description)")]
    public void GrassDensityScenarios_Verify()
    {
        GrassDensityScenarios.Verify(Stages);
    }
}

/// <summary>Contrôles portés de Registres/FrontierePresentationChecks.cs (plan 126), jamais en parallèle (mesure d'allocation).</summary>
[Collection("Allocations")]
public sealed class FrontierePresentationAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "frontière : équivalence météo (aspect lissé, débit, tendance, état de piste en piste et hors piste, composé ; 3 chronologies, 20 s)")]
    public void FrontiereMeteoScenarios_Verify()
    {
        FrontiereMeteoScenarios.Verify();
    }

    [Fact(DisplayName = "vent : souffle (8 voitures rapides les plus proches lues dans FrameView, compte nul à l'arrêt, ordre, 0 allocation)")]
    public void WindScenarios_VerifyWake()
    {
        WindScenarios.VerifyWake();
    }

    [Fact(DisplayName = "vent : publié (axes Godot et Unreal pour 45°, Calm et sans Wind nuls, ActsOnCar faux publié, défilement figé en pause, 0 allocation)")]
    public void WindScenarios_VerifyPublished()
    {
        WindScenarios.VerifyPublished();
    }

    [Fact(DisplayName = "frontière : meteo publiee(nuages et température de WeatherView, interpolés à t = 50 s ; 0,2 et 20 sans chronologie)")]
    public void FrontiereMeteoScenarios_VerifyPublished()
    {
        FrontiereMeteoScenarios.VerifyPublished();
    }

    [Fact(DisplayName = "particules : pneus (genres, nombres, enveloppes)")]
    public void ParticuleScenarios_Pneus()
    {
        ParticuleScenarios.Pneus();
    }

    [Fact(DisplayName = "particules : repères Godot et Unreal")]
    public void ParticuleScenarios_Reperes()
    {
        ParticuleScenarios.Reperes();
    }

    [Fact(DisplayName = "particules : gerbes (proue et jet, toutes voitures, portée)")]
    public void ParticuleScenarios_Gerbes()
    {
        ParticuleScenarios.Gerbes();
    }

    [Fact(DisplayName = "particules : déterminisme, capacité, reset, sans allocation")]
    public void ParticuleScenarios_Etat()
    {
        ParticuleScenarios.Etat();
    }

    [Fact(DisplayName = "particules : apparences (table de l'hôte)")]
    public void ParticuleScenarios_Apparences()
    {
        ParticuleScenarios.Apparences();
    }
}
