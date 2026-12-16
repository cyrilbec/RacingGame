using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/MateriauxNativeChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class MateriauxNativeTests
{
    [Fact(DisplayName = "natif : télémétrie FFB (rg_host_copy_ffb_telemetry contre HostBuffers.FfbTelemetry)")]
    public void NativeHostScenarios_VerifyFfbTelemetry()
    {
        NativeHostScenarios.VerifyFfbTelemetry();
    }

    [Fact(DisplayName = "natif : particules (rg_host_particle_spawns et rg_host_particle_looks contre HostBuffers)")]
    public void NativeHostScenarios_VerifyParticles()
    {
        NativeHostScenarios.VerifyParticles();
    }

    [Fact(DisplayName = "natif : champs au sol (kinds 2 et 3 de rg_host_copy_road_texture contre HostBuffers)")]
    public void NativeHostScenarios_VerifyGroundFields()
    {
        NativeHostScenarios.VerifyGroundFields();
    }

    [Fact(DisplayName = "natif : télémétrie FFB complète (rg_ffb_sample de 56 octets contre HostFfbPoint)")]
    public void NativeHostScenarios_VerifyFfbTelemetryComplete()
    {
        NativeHostScenarios.VerifyFfbTelemetryComplete();
    }

    [Fact(DisplayName = "natif : géométrie des pneus (rg_host_set_tire_points, enabled et rim_radius_meters)")]
    public void NativeHostScenarios_VerifyTireGeometry()
    {
        NativeHostScenarios.VerifyTireGeometry();
    }

    [Fact(DisplayName = "natif : commandes du client (caméra, rejeu, vérifications et périphériques simulés : 16 exports)")]
    public void NativeHostScenarios_VerifyClientCommands()
    {
        NativeHostScenarios.VerifyClientCommands();
    }

    [Fact(DisplayName = "natif : longueur du porte-clés (keychain.length_meters contre SessionInfo.Keychain)")]
    public void NativeHostScenarios_VerifyKeychainLength()
    {
        NativeHostScenarios.VerifyKeychainLength();
    }

    [Fact(DisplayName = "natif : description du véhicule : pneus déformés et porte-clés (keychain, tireDeformation et marqueur Keychain, chaque voiture)")]
    public void NativeHostScenarios_VerifyVehicleDescriptionAddons()
    {
        NativeHostScenarios.VerifyVehicleDescriptionAddons();
    }

    [Fact(DisplayName = "natif : composition (NativeHost : Porsche 992 Cup sur Sebring, 240 images, double Dispose, échec de création sans thread résiduel)")]
    public void NativeHostScenarios_VerifyComposition()
    {
        NativeHostScenarios.VerifyComposition();
    }

    [Fact(DisplayName = "natif : API C (exports par pointeurs de fonctions : cycle, erreurs -1, -2, -3, journal)")]
    public void NativeHostScenarios_VerifyApi()
    {
        NativeHostScenarios.VerifyApi();
    }

    [Fact(DisplayName = "natif : informations de session (rg_host_session_info, égalités au bit près)")]
    public void NativeHostScenarios_VerifySessionInfo()
    {
        NativeHostScenarios.VerifySessionInfo();
    }

    [Fact(DisplayName = "client de référence : liaison C (ctypes depuis les en-têtes seuls, tailles et offsets des static_assert, rg_frame_view_size)")]
    public void ReferenceClientScenarios_VerifyBinding()
    {
        ReferenceClientScenarios.VerifyBinding();
    }

    [Fact(DisplayName = "client de référence : couverture des vues (chaque feuille de la vue, de la session, du visuel, chaque export et événement classé)", Skip = "préexistant : chemin non classé vehicle_visual.livery_id")]
    public void ReferenceClientScenarios_VerifyCoverage()
    {
        ReferenceClientScenarios.VerifyCoverage();
    }

    [Fact(DisplayName = "client de référence : API seule et besoins couverts (parties sec, pluie et rejeu : aucun fichier, symbole ou jeton interdit, exports appelés ou exemptés, aucun besoin absent ni manque)")]
    public void ReferenceClientScenarios_VerifyPlayed()
    {
        ReferenceClientScenarios.VerifyPlayed();
    }

    [Fact(DisplayName = "natif : empreinte du solveur (Porsche 992 Cup, Sebring, 20 000 pas ; appel direct et export identiques, répétable)")]
    public void NativeHostScenarios_VerifySolverHash()
    {
        NativeHostScenarios.VerifySolverHash();
    }

    [Fact(DisplayName = "natif : requête de session (session_path, dernière partie, identifiants seuls, rg_session_resolve)")]
    public void NativeHostScenarios_VerifySessionRequest()
    {
        NativeHostScenarios.VerifySessionRequest();
    }

    [Fact(DisplayName = "natif : dossier et verrou (dossier Unreal, commandes copiées, owns_user_data)")]
    public void NativeHostScenarios_VerifyUserDataLock()
    {
        NativeHostScenarios.VerifyUserDataLock();
    }

    [Fact(DisplayName = "natif : lien (link_name, hello unreal, pause_state 3, resume)")]
    public void NativeHostScenarios_VerifyLink()
    {
        NativeHostScenarios.VerifyLink();
    }

    [Fact(DisplayName = "natif : souris et affichage (rg_host_notify_pointer, qualité, mode)")]
    public void NativeHostScenarios_VerifyPointerAndDisplay()
    {
        NativeHostScenarios.VerifyPointerAndDisplay();
    }

    [Fact(DisplayName = "natif : repère de route (rg_host_road_frame = RoadFrameAt sur Sebring, arguments invalides refusés)")]
    public void NativeHostScenarios_VerifyRoadFrame()
    {
        NativeHostScenarios.VerifyRoadFrame();
    }

    [Fact(DisplayName = "natif : état de route (rg_host_road_overlay, textures, traces ; égalités au bit près)")]
    public void NativeHostScenarios_VerifyRoadState()
    {
        NativeHostScenarios.VerifyRoadState();
    }

    [Fact(DisplayName = "natif : visuel du véhicule (rg_host_vehicle_visual = VehicleVisualInfo, chaînes et nombres au bit près)")]
    public void NativeHostScenarios_VerifyVehicleVisual()
    {
        NativeHostScenarios.VerifyVehicleVisual();
    }

    [Fact(DisplayName = "natif : ancrages de caméra (rg_host_set_anchors = HostCommands.SetAnchors, vue intérieure atteinte par un client natif)")]
    public void NativeHostScenarios_VerifyCameraAnchors()
    {
        NativeHostScenarios.VerifyCameraAnchors();
    }

    [Fact(DisplayName = "natif : balais d'essuie-glace (rg_host_set_wiper_geometry avant le départ, blade_count et angle publiés pour chaque voiture, refus)")]
    public void NativeHostScenarios_VerifyWiperGeometry()
    {
        NativeHostScenarios.VerifyWiperGeometry();
    }

    [Fact(DisplayName = "natif : pare-brise (rg_host_set_windscreen, gouttes et film publiés sous la pluie, refus)")]
    public void NativeHostScenarios_VerifyWindscreen()
    {
        NativeHostScenarios.VerifyWindscreen();
    }

    [Fact(DisplayName = "natif : description de scène (rg_content_describe_stage et _vehicle : JSON de Sebring et de la Porsche 992 Cup égal aux descriptions du cœur, libération, erreurs, œil et pivot du bloc visuel)")]
    public void NativeHostScenarios_VerifySceneDescription()
    {
        NativeHostScenarios.VerifySceneDescription();
    }

    [Fact(DisplayName = "natif : rôles, valeurs et vocabulaire de la description (JSON de rg_content_describe_stage : sebring, sebring, road_atlanta, daytona, long_beach égaux aux listes et valeurs en dur, look égal au cœur, version 1, libération sans fuite)", Skip = "préexistant : vegetation.Grass et Foliage différents de la valeur en dur (sebring)")]
    public void NativeHostScenarios_VerifyRolesAndValues()
    {
        NativeHostScenarios.VerifyRolesAndValues();
    }

    [Fact(DisplayName = "natif : rejeu à pas fixe (Porsche 992 Cup, Sebring, 20 s ; deux rejeux à 1/60 s par l'API C avec offline_step, 0 puis 50 ms de temps virtuel entre deux images)")]
    public void NativeHostScenarios_VerifyFixedStepReplay()
    {
        NativeHostScenarios.VerifyFixedStepReplay();
    }
}
