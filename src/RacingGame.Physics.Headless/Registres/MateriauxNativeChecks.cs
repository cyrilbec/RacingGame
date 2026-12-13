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

/// <summary>Contrôles de matériaux, de vocabulaire, de rendu et de l'API native.</summary>
internal static class MateriauxNativeChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("frontière : Godot ne lit pas materials_look.json (jetons hors liste justifiée, chaque propriété de Roles et Values lue par Godot)", FrontiereMateriauxScenarios.VerifyGodotDoesNotRead);
        c.Run("frontière : rôles de la description (listes égales aux anciennes expressions de Godot ; sebring, sebring, road_atlanta, daytona, long_beach)", FrontiereMateriauxScenarios.VerifyRoles);
        c.Run("frontière : valeurs de la description (champs égaux aux valeurs de Godot ; sebring, sebring, road_atlanta, daytona, long_beach)", FrontiereMateriauxScenarios.VerifyValues);
        c.Run("frontière : Unreal ne lit pas materials_look.json (tools/unreal/*.py)", FrontiereMateriauxScenarios.VerifyUnrealReads);
        c.Run("vocabulaire : équivalence (anciennes valeurs retrouvées dans StageLook ; sebring, sebring, road_atlanta, daytona, long_beach)", VocabulaireScenarios.VerifyEquivalence);
        c.Run("vocabulaire : drapeaux au vent (chaque nœud animé est un seul drapeau, 10 m au plus)", VocabulaireScenarios.VerifyFlagSize);
        c.Run("rendu : catalogue par moteur (groupes, render.set.*, render.fx.*, écriture de render-settings.json)", RenduReglagesScenarios.VerifyCatalog);
        c.Run("rendu : réglages traités par les deux clients (case Godot, case Unreal, rg_frame_view.h)", RenduReglagesScenarios.VerifyBothClients);
        c.Run("rendu : performances graphiques masquées par défaut, réglables (render.set.perf_overlay)", RenduReglagesScenarios.VerifyPerfOverlay);
        c.Run("rendu : particules réglées par l'hôte (densité, portée des gerbes, capacité, éclairage, Auto en Haut)", ParticuleScenarios.Reglages);
        c.Run("vocabulaire : tous les clients (chaque valeur traitée par chaque client du registre, vocabulaire importé à jour)", VocabulaireScenarios.VerifyAllClients);
        c.Run("frontière : scène de véhicule : données de model.tscn pour Unreal (dimensions cibles, groupe de volant, transformations des nœuds ; valeurs en dur, chaque voiture)", FrontiereSceneVehiculeScenarios.Verify);
        c.Run("natif : télémétrie FFB (rg_host_copy_ffb_telemetry contre HostBuffers.FfbTelemetry)", NativeHostScenarios.VerifyFfbTelemetry);
        c.Run("natif : particules (rg_host_particle_spawns et rg_host_particle_looks contre HostBuffers)", NativeHostScenarios.VerifyParticles);
        c.Run("natif : champs au sol (kinds 2 et 3 de rg_host_copy_road_texture contre HostBuffers)", NativeHostScenarios.VerifyGroundFields);
        c.Run("natif : télémétrie FFB complète (rg_ffb_sample de 56 octets contre HostFfbPoint)", NativeHostScenarios.VerifyFfbTelemetryComplete);
        c.Run("natif : géométrie des pneus (rg_host_set_tire_points, enabled et rim_radius_meters)", NativeHostScenarios.VerifyTireGeometry);
        c.Run("natif : commandes du client (caméra, rejeu, vérifications et périphériques simulés : 16 exports)", NativeHostScenarios.VerifyClientCommands);
        c.Run("natif : longueur du porte-clés (keychain.length_meters contre SessionInfo.Keychain)", NativeHostScenarios.VerifyKeychainLength);
        c.Run("natif : description du véhicule : pneus déformés et porte-clés (keychain, tireDeformation et marqueur Keychain, chaque voiture)", NativeHostScenarios.VerifyVehicleDescriptionAddons);
        c.Run("natif : composition (NativeHost : Porsche 992 Cup sur Sebring, 240 images, double Dispose, échec de création sans thread résiduel)", NativeHostScenarios.VerifyComposition);
        c.Run("natif : API C (exports par pointeurs de fonctions : cycle, erreurs -1, -2, -3, journal)", NativeHostScenarios.VerifyApi);
        c.Run("natif : touches (62 éléments clavier aux codes Godot 4, profil clavier par défaut)", NativeHostScenarios.VerifyKeys);
        c.Run("natif : informations de session (rg_host_session_info, égalités au bit près)", NativeHostScenarios.VerifySessionInfo);
        c.Run("natif : en-tête à jour (rg_frame_view.h régénéré en mémoire et comparé au fichier versionné)", NativeHostScenarios.VerifyHeader);
        c.Run("client de référence : liaison C (ctypes depuis les en-têtes seuls, tailles et offsets des static_assert, rg_frame_view_size)", ReferenceClientScenarios.VerifyBinding);
        c.Run("client de référence : couverture des vues (chaque feuille de la vue, de la session, du visuel, chaque export et événement classé)", ReferenceClientScenarios.VerifyCoverage);
        c.Run("client de référence : API seule et besoins couverts (parties sec, pluie et rejeu : aucun fichier, symbole ou jeton interdit, exports appelés ou exemptés, aucun besoin absent ni manque)", ReferenceClientScenarios.VerifyPlayed);
        c.Run("natif : empreinte du solveur (Porsche 992 Cup, Sebring, 20 000 pas ; appel direct et export identiques, répétable)", NativeHostScenarios.VerifySolverHash);
        c.Run("natif : requête de session (session_path, dernière partie, identifiants seuls, rg_session_resolve)", NativeHostScenarios.VerifySessionRequest);
        c.Run("natif : dossier et verrou (dossier Unreal, commandes copiées, owns_user_data)", NativeHostScenarios.VerifyUserDataLock);
        c.Run("natif : lien (link_name, hello unreal, pause_state 3, resume)", NativeHostScenarios.VerifyLink);
        c.Run("natif : souris et affichage (rg_host_notify_pointer, qualité, mode)", NativeHostScenarios.VerifyPointerAndDisplay);
        c.Run("natif : repère de route (rg_host_road_frame = RoadFrameAt sur Sebring, arguments invalides refusés)", NativeHostScenarios.VerifyRoadFrame);
        c.Run("natif : état de route (rg_host_road_overlay, textures, traces ; égalités au bit près)", NativeHostScenarios.VerifyRoadState);
        c.Run("natif : visuel du véhicule (rg_host_vehicle_visual = VehicleVisualInfo, chaînes et nombres au bit près)", NativeHostScenarios.VerifyVehicleVisual);
        c.Run("natif : ancrages de caméra (rg_host_set_anchors = HostCommands.SetAnchors, vue intérieure atteinte par un client natif)", NativeHostScenarios.VerifyCameraAnchors);
        c.Run("natif : balais d'essuie-glace (rg_host_set_wiper_geometry avant le départ, blade_count et angle publiés pour chaque voiture, refus)", NativeHostScenarios.VerifyWiperGeometry);
        c.Run("natif : pare-brise (rg_host_set_windscreen, gouttes et film publiés sous la pluie, refus)", NativeHostScenarios.VerifyWindscreen);
        c.Run("natif : description de scène (rg_content_describe_stage et _vehicle : JSON de Sebring et de la Porsche 992 Cup égal aux descriptions du cœur, libération, erreurs, œil et pivot du bloc visuel)", NativeHostScenarios.VerifySceneDescription);
        c.Run("natif : rôles, valeurs et vocabulaire de la description (JSON de rg_content_describe_stage : sebring, sebring, road_atlanta, daytona, long_beach égaux aux listes et valeurs en dur, look égal au cœur, version 1, libération sans fuite)", NativeHostScenarios.VerifyRolesAndValues);
        c.Run("natif : constantes (rg_host.h = énumérations de Host)", NativeHostScenarios.VerifyConstants);
        c.Run("natif : positions physiques (rg_keys.h = HostKeys, codes de balayage de rg_win_keys.h)", NativeHostScenarios.VerifyPhysicalPositions);
        c.Run("natif : rejeu à pas fixe (Porsche 992 Cup, Sebring, 20 s ; deux rejeux à 1/60 s par l'API C avec offline_step, 0 puis 50 ms de temps virtuel entre deux images)", NativeHostScenarios.VerifyFixedStepReplay);
    }
}
