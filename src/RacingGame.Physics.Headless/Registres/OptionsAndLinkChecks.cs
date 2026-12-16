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
        c.Run("options : livrée dans l'hôte (joueur, adversaires, rejeu)", OptionsScenarios.LivreeHote);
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
        c.Run("contrôles : test d'effet (sortie simulée, arrêt, mode désactivé)", ControlsHostScenarios.TestEffet);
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
