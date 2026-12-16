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
        c.Run("frontière : équivalence gomme et eau (textures publiées contre FoldRubber et FoldWater, taille et format, maillage prêt, Tick sans allocation)", FrontiereGommeScenarios.Verify);
        c.Run("frontière : équivalence entrées (actions, caméra libre, ancrages, pose affichée, vitesse, rejeu, file d'événements, jumelles par réflexion ; 0 octet par appel)", () => FrontiereEntreesScenarios.Verify());
        c.Run("frontière : rejeu refusé au lancement (erreur rendue par la session, aucun processus démarré)", FrontiereRejeuScenarios.LancementRefuse);
        c.Run("frontière : équivalence rejeu et catalogues (véhicules, spéciales, scène visuelle, repère de Godot, verdicts de rejeu : exact, 2 avertissements, 2 refus, 5 erreurs)", FrontiereRejeuScenarios.Verify);
        c.Run("frontière : équivalence pilote et vue (torse, tête, angles et ViewMotionPercent à 0, 100 et 200 % contre DriverBodyDynamics)", FrontierePariteScenarios.VerifyDriverAndView);
    }
}
