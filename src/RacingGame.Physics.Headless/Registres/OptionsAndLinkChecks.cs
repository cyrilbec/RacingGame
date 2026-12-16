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

/// <summary>Contrôles d'options, de pause, de lien et de frontière des commandes.</summary>
internal static class OptionsAndLinkChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("options : catalogue (ids, groupes, bornes, défauts)", OptionsScenarios.Catalogue);
        c.Run("options : écriture (groupes session, weather, render, simulation)", OptionsScenarios.Ecriture);
        c.Run("options : écriture du profil (groupes car, view, controls, ffb)", OptionsScenarios.EcritureProfil);
        c.Run("poids de la direction par voiture : manifeste, réglage joueur, magasin et processeur", OptionsScenarios.PoidsDirectionParVoiture);
        c.Run("options : équivalence magasins (valeur relue par le magasin source)", OptionsScenarios.Equivalence);
        c.Run("options : réglages graphiques (magasin, préréglage, valeur périmée)", OptionsScenarios.ReglagesGraphiques);
        c.Run("options : application en partie (car.abs et ffb.gain sur l'hôte headless)", OptionsScenarios.EnPartie);
        c.Run("options : réglage au volant (FfbTune)", OptionsScenarios.ReglageVolant);
        c.Run("options : dossier utilisateur (variable, dossiers par moteur, CopyMissing)", OptionsScenarios.Dossier);
        c.Run("options : commandes copiées (SeedControls)", OptionsScenarios.Copiees);
        c.Run("options : contenu hors moteur (DirectoryHostContent sur le client)", OptionsScenarios.ContenuHorsMoteur);
        c.Run("options : requête de session (JSON, ApplyTo, version, LoadLast)", OptionsScenarios.Requete);
        c.Run("options : livrée (choix, mémorisation, description de scène)", OptionsScenarios.Livree);
        c.Run("options : livrée dans l'hôte (joueur, adversaires, rejeu)", OptionsScenarios.LivreeHote);
        c.Run("options : verrou (TryAcquire, IsHeld, OwnsUserData)", OptionsScenarios.Verrou);
        c.Run("options : lecture seule (verrou tiers)", OptionsScenarios.LectureSeule);
        c.Run("options : lancement moteur (substitution des arguments)", OptionsScenarios.LancementMoteur);
        c.Run("options : moteur Unreal (FindUnrealEditor, arguments -session et -link)", OptionsScenarios.MoteurUnreal);
        c.Run("options : réglages du launcher ramenés au dépôt courant", OptionsScenarios.ReglagesLauncher);
        c.Run("options : partie lancée (EngineSession simulée)", OptionsScenarios.PartieLancee);
        c.Run("options : oiseaux (défaut, persistance, trois choix, requête)", OptionsScenarios.Oiseaux);
        c.Run("pause : arbitre (raisons Editing, Replay, User dans tous les ordres)", PauseScenarios.Arbitre);
        c.Run("pause : échap (Running et Paused, Maj+Échap, jamais aux liaisons)", PauseScenarios.Echap);
        c.Run("pause : reprise (décompte de 3 s en conduite, immédiate en rejeu)", PauseScenarios.Reprise);
        c.Run("pause : couple (nul en Paused et Resuming, gain repart de 0, 0 octet par Tick)", PauseScenarios.Couple);
        c.Run("lien : protocole (aller-retour JSON, ligne inconnue ignorée, version 2 refusée)", LinkScenarios.Protocole);
        c.Run("lien : dialogue (hello, welcome, pid et poignées de fenêtre)", LinkScenarios.Dialogue);
        c.Run("lien : options à distance (state, Set distant, id inconnu, réglage au volant)", LinkScenarios.OptionsADistance);
        c.Run("lien : pause (Échap, FfbSettings, resume, couple nul, 0 octet par Tick)", LinkScenarios.Pause);
        c.Run("lien : recommencer et quitter (restart, quit, ended)", LinkScenarios.RecommencerEtQuitter);
        c.Run("lien : rupture (launcher détruit en PausedInLauncher)", LinkScenarios.Rupture);
        c.Run("lien : autonome (sans lien)", LinkScenarios.Autonome);
        c.Run("lien : session liée (EngineSession à démarreur simulé)", LinkScenarios.SessionLiee);
        c.Run("frontière : clavier de l'hôte (62 éléments, profil par défaut, HostOptions sans clavier)", InputFrontierScenarios.ClavierHote);
        c.Run("frontière : rejeu (Espace, PageUp, PageDown, Retour arrière)", InputFrontierScenarios.Rejeu);
        c.Run("frontière : caméra libre (W, Tab, bouton secondaire)", InputFrontierScenarios.CameraLibre);
        c.Run("contrôles : profils (duplication, nom pris, inconnu, lecture seule)", ControlsHostScenarios.Profils);
        c.Run("contrôles : capture (mesure, Échap, périphérique débranché)", ControlsHostScenarios.Capture);
        c.Run("contrôles : conflit (remplacer ou abandonner)", ControlsHostScenarios.Conflit);
        c.Run("contrôles : calibration (volant en 3 points, réglage hors plage)", ControlsHostScenarios.Calibration);
        c.Run("contrôles : équivalence écran (fichier égal à ControlsService.Apply)", ControlsHostScenarios.EquivalenceEcran);
        c.Run("contrôles : suspension (verrou d'un autre moteur)", ControlsHostScenarios.Suspension);
        c.Run("contrôles : test d'effet (sortie simulée, arrêt, mode désactivé)", ControlsHostScenarios.TestEffet);
        c.Run("contrôles : ffb par catalogue (ffb.gain suit le profil actif)", ControlsHostScenarios.FfbParCatalogue);
        c.Run("contrôles : télémétrie FFB (points publiés seulement HUD actif, 0 octet par Tick)", ControlsHostScenarios.TelemetrieFfb);
        c.Run("contrôles : présentation (Transmission, GearDiagnostic, cadences)", ControlsHostScenarios.Presentation);
        c.Run("frontière : refus de rapport (motif publié dans FrameView.GearDiagnostic et HostBuffers)", ControlsHostScenarios.GearRefusal);
        c.Run("gel : gel.txt égal au registre", () => VerifierGel(c.Registered()));
    }

    /// <summary>Lignes de gel.txt sans contrôle enregistré : un contrôle retiré sort aussi du gel.</summary>
    private static void VerifierGel(IReadOnlyList<Check> enregistres)
    {
        if (CheckRegistry.GelLabels is null) throw new InvalidOperationException("gel.txt introuvable : rien à comparer au registre");
        HashSet<string> noms = enregistres.Select(check => check.Name).ToHashSet(StringComparer.Ordinal);
        string[] absents = CheckRegistry.GelLabels.Where(label => !noms.Contains(label)).Order(StringComparer.Ordinal).ToArray();
        if (absents.Length > 0) throw new InvalidOperationException($"gel.txt : {absents.Length} ligne(s) non enregistrée(s) : " + string.Join(" | ", absents));
    }
}
