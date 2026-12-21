using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/OptionsAndLinkChecks.cs (plan 126).</summary>
public sealed class OptionsAndLinkTests
{
    [Fact(DisplayName = "options : catalogue (ids, groupes, bornes, défauts)")]
    public void OptionsScenarios_Catalogue()
    {
        OptionsScenarios.Catalogue();
    }

    [Fact(DisplayName = "options : réseau simulé (session.netLatencyMs et session.netLossPercent jusqu'aux conditions de la composition)")]
    public void OptionsScenarios_ReseauSimule()
    {
        OptionsScenarios.ReseauSimule();
    }

    [Fact(DisplayName = "options : multijoueur (visibilités par mode, clé de partie relue identique)")]
    public void OptionsScenarios_Multijoueur()
    {
        OptionsScenarios.Multijoueur();
    }

    [Fact(DisplayName = "options : écriture (groupes session, weather, render, simulation)")]
    public void OptionsScenarios_Ecriture()
    {
        OptionsScenarios.Ecriture();
    }

    [Fact(DisplayName = "options : écriture du profil (groupes car, view, controls, ffb)")]
    public void OptionsScenarios_EcritureProfil()
    {
        OptionsScenarios.EcritureProfil();
    }

    [Fact(DisplayName = "options : groupe hud (commandes, hub de suspension, pneus)")]
    public void OptionsScenarios_Hud()
    {
        OptionsScenarios.Hud();
    }

    [Fact(DisplayName = "poids de la direction par voiture : manifeste, réglage joueur, magasin et processeur")]
    public void OptionsScenarios_PoidsDirectionParVoiture()
    {
        OptionsScenarios.PoidsDirectionParVoiture();
    }

    [Fact(DisplayName = "options : équivalence magasins (valeur relue par le magasin source)")]
    public void OptionsScenarios_Equivalence()
    {
        OptionsScenarios.Equivalence();
    }

    [Fact(DisplayName = "options : réglages graphiques (magasin, préréglage, valeur périmée)")]
    public void OptionsScenarios_ReglagesGraphiques()
    {
        OptionsScenarios.ReglagesGraphiques();
    }

    [Fact(DisplayName = "options : application en partie (car.abs et ffb.gain sur l'hôte headless)")]
    public void OptionsScenarios_EnPartie()
    {
        OptionsScenarios.EnPartie();
    }

    [Fact(DisplayName = "options : réglage au volant (FfbTune)")]
    public void OptionsScenarios_ReglageVolant()
    {
        OptionsScenarios.ReglageVolant();
    }

    [Fact(DisplayName = "options : dossier utilisateur (variable, dossiers par moteur, CopyMissing)")]
    public void OptionsScenarios_Dossier()
    {
        OptionsScenarios.Dossier();
    }

    [Fact(DisplayName = "options : commandes copiées (SeedControls)")]
    public void OptionsScenarios_Copiees()
    {
        OptionsScenarios.Copiees();
    }

    [Fact(DisplayName = "options : contenu hors moteur (DirectoryHostContent sur le client)")]
    public void OptionsScenarios_ContenuHorsMoteur()
    {
        OptionsScenarios.ContenuHorsMoteur();
    }

    [Fact(DisplayName = "options : requête de session (JSON, ApplyTo, version, LoadLast)")]
    public void OptionsScenarios_Requete()
    {
        OptionsScenarios.Requete();
    }

    [Fact(DisplayName = "options : livrée (choix, mémorisation, description de scène)")]
    public void OptionsScenarios_Livree()
    {
        OptionsScenarios.Livree();
    }

    [Fact(DisplayName = "options : verrou (TryAcquire, IsHeld, OwnsUserData)")]
    public void OptionsScenarios_Verrou()
    {
        OptionsScenarios.Verrou();
    }

    [Fact(DisplayName = "options : lecture seule (verrou tiers)")]
    public void OptionsScenarios_LectureSeule()
    {
        OptionsScenarios.LectureSeule();
    }

    [Fact(DisplayName = "options : lancement moteur (substitution des arguments)")]
    public void OptionsScenarios_LancementMoteur()
    {
        OptionsScenarios.LancementMoteur();
    }

    [Fact(DisplayName = "options : moteur Unreal (FindUnrealEditor, arguments -session et -link)")]
    public void OptionsScenarios_MoteurUnreal()
    {
        OptionsScenarios.MoteurUnreal();
    }

    [Fact(DisplayName = "options : réglages du launcher ramenés au dépôt courant")]
    public void OptionsScenarios_ReglagesLauncher()
    {
        OptionsScenarios.ReglagesLauncher();
    }

    [Fact(DisplayName = "options : partie lancée (EngineSession simulée)")]
    public void OptionsScenarios_PartieLancee()
    {
        OptionsScenarios.PartieLancee();
    }

    [Fact(DisplayName = "options : oiseaux (défaut, persistance, trois choix, requête)")]
    public void OptionsScenarios_Oiseaux()
    {
        OptionsScenarios.Oiseaux();
    }

    [Fact(DisplayName = "pause : arbitre (raisons Editing, Replay, User dans tous les ordres)")]
    public void PauseScenarios_Arbitre()
    {
        PauseScenarios.Arbitre();
    }

    [Fact(DisplayName = "pause : reprise (décompte de 3 s en conduite, immédiate en rejeu)")]
    public void PauseScenarios_Reprise()
    {
        PauseScenarios.Reprise();
    }

    [Fact(DisplayName = "contrôles : profils (duplication, nom pris, inconnu, lecture seule)")]
    public void ControlsHostScenarios_Profils()
    {
        ControlsHostScenarios.Profils();
    }

    [Fact(DisplayName = "contrôles : capture (mesure, Échap, périphérique débranché)")]
    public void ControlsHostScenarios_Capture()
    {
        ControlsHostScenarios.Capture();
    }

    [Fact(DisplayName = "contrôles : conflit (remplacer ou abandonner)")]
    public void ControlsHostScenarios_Conflit()
    {
        ControlsHostScenarios.Conflit();
    }

    [Fact(DisplayName = "contrôles : calibration (volant en 3 points, réglage hors plage)")]
    public void ControlsHostScenarios_Calibration()
    {
        ControlsHostScenarios.Calibration();
    }

    [Fact(DisplayName = "contrôles : équivalence écran (fichier égal à ControlsService.Apply)")]
    public void ControlsHostScenarios_EquivalenceEcran()
    {
        ControlsHostScenarios.EquivalenceEcran();
    }

    [Fact(DisplayName = "contrôles : suspension (verrou d'un autre moteur)")]
    public void ControlsHostScenarios_Suspension()
    {
        ControlsHostScenarios.Suspension();
    }

    [Fact(DisplayName = "contrôles : ffb par catalogue (ffb.gain suit le profil actif)")]
    public void ControlsHostScenarios_FfbParCatalogue()
    {
        ControlsHostScenarios.FfbParCatalogue();
    }
}
