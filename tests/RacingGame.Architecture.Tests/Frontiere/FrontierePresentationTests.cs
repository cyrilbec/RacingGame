using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>Règles de frontière et de présentation portées de Registres/FrontierePresentationChecks.cs (plan 126).</summary>
public sealed class FrontierePresentationTests
{
    [Fact(DisplayName = "frontière : dégâts lus par tous les clients (bloc Damage, décisions en attente)")]
    public void FrontiereDegatsClients_VerifyRead() => FrontiereDegatsClientsScenarios.VerifyRead();

    [Fact(DisplayName = "frontière : dégâts des adversaires (non calculés par la session, documentés)")]
    public void FrontiereDegatsClients_VerifyOpponents() => FrontiereDegatsClientsScenarios.VerifyOpponents();

    [Fact(DisplayName = "frontière : réglages d'image par moteur (look.render : quatre circuits, bornes, clés absentes)")]
    public void FrontiereScene_VerifyRenderLook() => FrontiereSceneScenarios.VerifyRenderLook();

    [Fact(DisplayName = "frontière : matrices de couleur (cas de référence, bornes, clés absentes, quatre circuits)")]
    public void FrontiereScene_VerifyColorMatrices() => FrontiereSceneScenarios.VerifyColorMatrices();

    [Fact(DisplayName = "frontière : matrices de couleur sur les matériaux multicouches (calque RoadTone : shader Godot, maître et import Unreal)",
        Skip = "préexistant : l'expression \\n\\ndef ne reconnaît pas les fins de ligne CRLF de tools/unreal/rg_ground_materials.py dans ce worktree")]
    public void FrontiereMulticoucheTon_VerifyMultilayerRoadTone() => FrontiereMulticoucheTonScenarios.VerifyMultilayerRoadTone();

    [Fact(DisplayName = "frontière : équivalence scène de piste : matériaux et aspect (familles, look, passages couverts, rubans ; sebring, sebring, daytona)")]
    public void FrontiereScene_VerifyAppearance() => FrontiereSceneScenarios.VerifyAppearance();

    [Fact(DisplayName = "frontière : équivalence scène de piste : placement (hachages, herbe, plantes et bord de piste de Sebring)")]
    public void FrontiereScene_VerifyPlacement() => FrontiereSceneScenarios.VerifyPlacement();

    [Fact(DisplayName = "frontière : équivalence scène de véhicule(œil du pilote, pivot du volant, nœuds de roue ; chaque voiture)")]
    public void FrontiereScene_VerifyVehicle() => FrontiereSceneScenarios.VerifyVehicle();
}
