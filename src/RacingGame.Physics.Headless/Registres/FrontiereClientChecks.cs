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

/// <summary>Contrôles de contrat d'hôte, de frontière client et de l'hôte qui calcule.</summary>
internal static class FrontiereClientChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("contrat d'hôte : composition (racine chargée par nom, même identité de type, session ouverte par IHostFactory)", ContratHoteCompositionScenarios.VerifyComposition);
        c.Run("contrat d'hôte : 0 octet par Tick (session de la fabrique, client factice sur le contrat seul)", ContratHoteCompositionScenarios.VerifyZeroAllocation);
        c.Run("contrat d'hôte : constantes de scène (copies du contrat égales aux valeurs du cœur)", ContratHoteScenarios.VerifyConstants);
        c.Run("frontière : champs consommés : écrits par l'hôte (chaque champ feuille de FrameView, sessions factices)", FrontiereClientScenarios.VerifyWritten);
        c.Run("l'hôte calcule : équivalence (valeurs publiées = références du plan 79, session Base+ image 400 et commandes hors image)", FrontiereClientScenarios.VerifyHostComputed);
        c.Run("défaut de simulation : NaN injecté (boucle temps réel, retour de force nul en moins de 35 ms, Porsche 992)", () => SimulationFaultScenarios.InjectedNan(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("défaut de simulation : publié par l'hôte (un événement SimulationFault, Health.Faulted = 1)", SimulationFaultScenarios.PublishedByHost);
        c.Run("frontière : client factice (ProbeClient : RacingGame.Host seul, 10 s en pluie, collision, reset ; 0 octet par Tick et par lecture)", FrontiereClientScenarios.VerifyDummy);
        c.Run("frontière : adversaires (GameHost avec 3 adversaires : OpponentCount, SessionInfo.Opponents, poses finies, roues, 0 octet par Tick)", FrontiereClientScenarios.VerifyOpponents);
        c.Run("hôte : adversaires IA roulent (GameHost avec 2 adversaires et la capacité de conduite : plus de 30 m depuis la grille en 5 s, 0 octet par Tick)", FrontiereClientScenarios.VerifyAiOpponents);
        c.Run("hôte : vue rejouée identique (session de pluie, deux adversaires, oiseaux, 600 images, changement d'essai à l'image 300 ; empreinte de chaque champ de FrameView égale à testdata/hote-reference.txt hors masque)", HoteReferenceScenarios.Verify);
        c.Run("frontière : écrivain unique (chaque champ de premier niveau de FrameView a un seul écrivain : table statique disjointe, octets modifiés par chaque Publish déclarés, table fictive à deux écrivains refusée)", EcrivainUniqueScenarios.Verify);
    }
}
