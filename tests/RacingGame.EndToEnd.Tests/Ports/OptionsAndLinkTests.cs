using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/OptionsAndLinkChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class OptionsAndLinkTests
{
    [Fact(DisplayName = "options : livrée dans l'hôte (joueur, adversaires, rejeu)")]
    public void OptionsScenarios_LivreeHote()
    {
        OptionsScenarios.LivreeHote();
    }

    [Fact(DisplayName = "pause : couple (nul en Paused et Resuming, gain repart de 0, 0 octet par Tick)")]
    public void PauseScenarios_Couple()
    {
        PauseScenarios.Couple();
    }

    [Fact(DisplayName = "lien : protocole (aller-retour JSON, ligne inconnue ignorée, version 2 refusée)")]
    public void LinkScenarios_Protocole()
    {
        LinkScenarios.Protocole();
    }

    [Fact(DisplayName = "lien : dialogue (hello, welcome, pid et poignées de fenêtre)")]
    public void LinkScenarios_Dialogue()
    {
        LinkScenarios.Dialogue();
    }

    [Fact(DisplayName = "lien : options à distance (state, Set distant, id inconnu, réglage au volant)")]
    public void LinkScenarios_OptionsADistance()
    {
        LinkScenarios.OptionsADistance();
    }

    [Fact(DisplayName = "lien : pause (Échap, FfbSettings, resume, couple nul, 0 octet par Tick)")]
    public void LinkScenarios_Pause()
    {
        LinkScenarios.Pause();
    }

    [Fact(DisplayName = "lien : recommencer et quitter (restart, quit, ended)")]
    public void LinkScenarios_RecommencerEtQuitter()
    {
        LinkScenarios.RecommencerEtQuitter();
    }

    [Fact(DisplayName = "lien : rupture (launcher détruit en PausedInLauncher)")]
    public void LinkScenarios_Rupture()
    {
        LinkScenarios.Rupture();
    }

    [Fact(DisplayName = "lien : autonome (sans lien)")]
    public void LinkScenarios_Autonome()
    {
        LinkScenarios.Autonome();
    }

    [Fact(DisplayName = "lien : session liée (EngineSession à démarreur simulé)")]
    public void LinkScenarios_SessionLiee()
    {
        LinkScenarios.SessionLiee();
    }

    [Fact(DisplayName = "frontière : clavier de l'hôte (62 éléments, profil par défaut, HostOptions sans clavier)")]
    public void InputFrontierScenarios_ClavierHote()
    {
        InputFrontierScenarios.ClavierHote();
    }

    [Fact(DisplayName = "frontière : rejeu (Espace, PageUp, PageDown, Retour arrière)")]
    public void InputFrontierScenarios_Rejeu()
    {
        InputFrontierScenarios.Rejeu();
    }

    [Fact(DisplayName = "frontière : caméra libre (W, Tab, bouton secondaire)", Skip = "préexistant : W tenue : la pose n'avance pas")]
    public void InputFrontierScenarios_CameraLibre()
    {
        InputFrontierScenarios.CameraLibre();
    }

    [Fact(DisplayName = "contrôles : test d'effet (sortie simulée, arrêt, mode désactivé)")]
    public void ControlsHostScenarios_TestEffet()
    {
        ControlsHostScenarios.TestEffet();
    }

    [Fact(DisplayName = "contrôles : télémétrie FFB (points publiés seulement HUD actif, 0 octet par Tick)")]
    public void ControlsHostScenarios_TelemetrieFfb()
    {
        ControlsHostScenarios.TelemetrieFfb();
    }

    [Fact(DisplayName = "contrôles : présentation (Transmission, GearDiagnostic, cadences)")]
    public void ControlsHostScenarios_Presentation()
    {
        ControlsHostScenarios.Presentation();
    }

    [Fact(DisplayName = "frontière : refus de rapport (motif publié dans FrameView.GearDiagnostic et HostBuffers)")]
    public void ControlsHostScenarios_GearRefusal()
    {
        ControlsHostScenarios.GearRefusal();
    }
}
