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
        c.Run("frontière : accès directs du client (aucun jeton interdit, comparaison pure)", FrontiereScenarios.VerifyAccess);
        c.Run("frontière : références du client (ProjectReference contre la liste attendue)", FrontiereScenarios.VerifyReferences);
        c.Run("contrat d'hôte : assemblage de données (aucune référence, types de données et interfaces seulement)", ContratHoteScenarios.VerifyAssembly);
        c.Run("contrat d'hôte : références des clients (fermeture des ProjectReference, interdits du csproj)", ContratHoteScenarios.VerifyReferences);
        c.Run("contrat d'hôte : jetons interdits (contrat, client Godot, client factice, adaptateur)", ContratHoteScenarios.VerifyTokens);
        c.Run("contrat d'hôte : interfaces implémentées (une seule implémentation sealed dans l'hôte)", ContratHoteScenarios.VerifyInterfaces);
        c.Run("contrat d'hôte : aucune exception sans plan (ReadElsewhere et NotRead)", ContratHoteScenarios.VerifyNoException);
        c.Run("contrat d'hôte : composition (racine chargée par nom, même identité de type, session ouverte par IHostFactory)", ContratHoteCompositionScenarios.VerifyComposition);
        c.Run("contrat d'hôte : 0 octet par Tick (session de la fabrique, client factice sur le contrat seul)", ContratHoteCompositionScenarios.VerifyZeroAllocation);
        c.Run("contrat d'hôte : adaptateur natif (contrat seul, 60 exports, racine NativeAOT)", ContratHoteScenarios.VerifyNative);
        c.Run("contrat d'hôte : constantes de scène (copies du contrat égales aux valeurs du cœur)", ContratHoteScenarios.VerifyConstants);
        c.Run("murs : grille (altitude au pied des murs : cas du contrat, long_beach égal à l'ancien calcul de Godot, JSON décodé)", WallGroundScenarios.Verify);
        c.Run("frontière : launcher (aucun jeton de projet interdit, Host seule référence)", FrontiereScenarios.VerifyLauncher);
        c.Run("frontière : client image seule (aucun réglage, FMOD ni catalogue)", FrontiereScenarios.VerifyImageOnly);
        c.Run("frontière : surface de l'hôte (réflexion : aucun type de Physics, Session, Frontend dans une signature publique)", FrontiereSurfaceScenarios.Verify);
        c.Run("frontière : champs consommés : écrits par l'hôte (chaque champ feuille de FrameView, sessions factices)", FrontiereClientScenarios.VerifyWritten);
        foreach (ClientSource client in ClientRegistry.All)
            c.Run($"frontière : champs consommés ({client.Name}) (chaque champ feuille de FrameView lu par son chemin depuis le bloc, hors NotRead)", () => FrontiereClientScenarios.VerifyFields(client));
        foreach (ClientSource client in ClientRegistry.All)
            c.Run($"frontière : couverture du contrat ({client.Name}) (chaque export de rg_host.h et chaque option de session utilisés, hors catégories fermées et dérogations)", () => FrontiereCouvertureScenarios.Verify(client));
        c.Run("frontière : client Unreal sans règle (aucun jeton supprimé, aucun fichier de contenu lu par un script, JSON lu par les seuls fichiers admis ; Unreal, tools/unreal, tools/reference_client)", FrontiereUnrealScenarios.VerifyNoRule);
        c.Run("frontière : client Godot sans fichier de contenu (aucun nom de content/ hors liste admise, JSON lu par les seuls fichiers admis ; src/clients/RacingGame.Client.Godot hors jonctions de contenu)", FrontiereGodotScenarios.VerifyNoContentFile);
        c.Run("frontière : aucun client ne cite l'autre (aucune source Unreal ne nomme un fichier ou un type de Godot, aucune source Godot un fichier ou un type d'Unreal ; auto-test sur des citations fictives)", FrontiereDoublonsScenarios.VerifyNoCrossCitation);
        c.Run("frontière : formules en double (aucun littéral numérique caractéristique commun aux deux clients ; auto-test sur l'ancienne loi de phase de la lune)", FrontiereDoublonsScenarios.VerifyDuplicateFormulas);
        c.Run("frontière : table de densité de l'herbe (taille du shader Godot et du matériau Unreal = SceneConstants.GrassDensitySamples)", FrontiereDoublonsScenarios.VerifyGrassTableSize);
        c.Run("frontière : particules (rendus des deux clients alimentés par ParticleSpawns seul ; témoin EjectionVelocity détecté)", FrontiereParticulesScenarios.Verify);
        c.Run("frontière : aucune exception transitoire (aucune valeur de table ne contient « transitoire », aucune table PendingPlan*)", FrontiereVueCommuneScenarios.VerifyNoTransient);
        c.Run("l'hôte calcule : équivalence (valeurs publiées = références du plan 79, session Base+ image 400 et commandes hors image)", FrontiereClientScenarios.VerifyHostComputed);
        c.Run("l'hôte calcule : Godot (aucune source ne cite un membre de IPresentationServices ni un service de menu)", HoteCalculeScenarios.VerifyGodot);
        c.Run("l'hôte calcule : Unreal sans port (pendule, pilote, filet, mesure de pneu, table de signaux, sillage, herbe)", HoteCalculeScenarios.VerifyUnreal);
        c.Run("frontière : constantes de présentation (chaque constante lue par les deux clients, anciens noms absents)", FrontiereConstantesScenarios.Verify);
        c.Run("frontière : champs lus par les deux clients (aucune exception de lecture lue par Unreal hors [hôte] et [contrat])", FrontiereVueCommuneScenarios.VerifyBothClients);
        c.Run("frontière : Godot lit les réglages de vue par la vue (aucun jeton de lecture hors vue dans les sources de Godot)", FrontiereVueCommuneScenarios.VerifyGodotSettings);
        c.Run("défaut de simulation : NaN injecté (boucle temps réel, retour de force nul en moins de 35 ms, Porsche 992)", () => SimulationFaultScenarios.InjectedNan(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("défaut de simulation : publié par l'hôte (un événement SimulationFault, Health.Faulted = 1)", SimulationFaultScenarios.PublishedByHost);
        c.Run("frontière : client factice (ProbeClient : RacingGame.Host seul, 10 s en pluie, collision, reset ; 0 octet par Tick et par lecture)", FrontiereClientScenarios.VerifyDummy);
        c.Run("frontière : adversaires (GameHost avec 3 adversaires : OpponentCount, SessionInfo.Opponents, poses finies, roues, 0 octet par Tick)", FrontiereClientScenarios.VerifyOpponents);
        c.Run("hôte : adversaires IA roulent (GameHost avec 2 adversaires et la capacité de conduite : plus de 30 m depuis la grille en 5 s, 0 octet par Tick)", FrontiereClientScenarios.VerifyAiOpponents);
        c.Run("hôte : vue rejouée identique (session de pluie, deux adversaires, oiseaux, 600 images, changement d'essai à l'image 300 ; empreinte de chaque champ de FrameView égale à testdata/hote-reference.txt hors masque)", HoteReferenceScenarios.Verify);
        c.Run("frontière : écrivain unique (chaque champ de premier niveau de FrameView a un seul écrivain : table statique disjointe, octets modifiés par chaque Publish déclarés, table fictive à deux écrivains refusée)", EcrivainUniqueScenarios.Verify);
    }
}
