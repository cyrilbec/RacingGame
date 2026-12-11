"""Tampons de l'hote lus apres chaque tick : route, traces, pare-brise, descriptions de scene, evenements, commandes.

Uniquement des exports rg_* ; les valeurs lues vont au collecteur, rien n'est combine.
"""
import ctypes
import json


def _vide(taille, ptr_type):
    return ctypes.cast(None, ptr_type)


def lire_route(partie, col, copier_textures):
    b, S = partie.b, partie.b.struct
    info = S["rg_road_overlay_info"]()
    info.struct_size = ctypes.sizeof(info)
    b.appel("rg_host_road_overlay", partie.h, ctypes.byref(info))
    if not info.ready:
        return False
    col.observer("road_overlay", info)
    if copier_textures:
        u8 = ctypes.POINTER(ctypes.c_uint8)
        for nom in ("RG_ROAD_TEXTURE_RUBBER", "RG_ROAD_TEXTURE_WATER", "RG_ROAD_TEXTURE_GRASS_DAMAGE", "RG_ROAD_TEXTURE_SOIL_RUTS", "RG_ROAD_TEXTURE_VERGE", "RG_ROAD_TEXTURE_VERGE_STATE", "RG_ROAD_TEXTURE_SCATTER"):
            kind = b.const[nom]
            taille = b.appel("rg_host_copy_road_texture", partie.h, kind, ctypes.cast(None, u8), 0)
            if taille > 0:
                tampon = (ctypes.c_uint8 * taille)()
                b.appel("rg_host_copy_road_texture", partie.h, kind, ctypes.cast(tampon, u8), taille)
    return True


def lire_repere(partie):
    """rg_host_road_frame a quelques stations (longueur de la spéciale lue dans rg_session_info)."""
    b, S = partie.b, partie.b.struct
    longueur = partie.info.stage.road_length_m
    centre, avant = S["rg_vec3"](), S["rg_vec3"]()
    for fraction in (0.0, 0.5, 1.0):
        b.appel("rg_host_road_frame", partie.h, fraction * longueur, ctypes.byref(centre), ctypes.byref(avant))


def lire_traces(partie, col):
    b, S = partie.b, partie.b.struct
    pt = ctypes.POINTER(S["rg_skid_point"])
    disponible = b.appel("rg_host_skid_points", partie.h, ctypes.cast(None, pt), 0)
    if disponible <= 0:
        return 0
    n = min(disponible, 4096)
    tampon = (S["rg_skid_point"] * n)()
    copies = b.appel("rg_host_skid_points", partie.h, ctypes.cast(tampon, pt), n)
    for i in range(0, copies, max(1, copies // 64)):
        col.observer("skid_points", tampon[i])
    return copies


def lire_oiseaux(partie, col):
    """Oiseaux publies a l'image (plan 64)."""
    b, S = partie.b, partie.b.struct
    pt = ctypes.POINTER(S["rg_bird"])
    disponible = b.appel("rg_host_birds", partie.h, ctypes.cast(None, pt), 0)
    if disponible <= 0:
        return
    n = min(disponible, b.const["RG_BIRD_CAPACITY"])
    tampon = (S["rg_bird"] * n)()
    copies = b.appel("rg_host_birds", partie.h, ctypes.cast(tampon, pt), n)
    for i in range(copies):
        col.observer("birds", tampon[i])


def lire_objets_bord_piste(partie):
    """Poses des objets dynamiques de bord de piste (plan 105) : nombre disponible, puis copie bornee."""
    b, S = partie.b, partie.b.struct
    pt = ctypes.POINTER(S["rg_trackside_object"])
    disponible = b.appel("rg_host_trackside_objects", partie.h, ctypes.cast(None, pt), 0)
    if disponible <= 0:
        return 0
    n = min(disponible, 4096)
    tampon = (S["rg_trackside_object"] * n)()
    return b.appel("rg_host_trackside_objects", partie.h, ctypes.cast(tampon, pt), n)


def lire_table_liaison(partie):
    """Table statique de liaison des objets de bord de piste (plan 111, API 25) : nombre disponible, puis copie bornee."""
    b, S = partie.b, partie.b.struct
    pt = ctypes.POINTER(S["rg_trackside_binding"])
    disponible = b.appel("rg_host_trackside_bindings", partie.h, ctypes.cast(None, pt), 0)
    if disponible <= 0:
        return 0
    n = min(disponible, 4096)
    tampon = (S["rg_trackside_binding"] * n)()
    return b.appel("rg_host_trackside_bindings", partie.h, ctypes.cast(tampon, pt), n)


def lire_particules(partie, col):
    """Particules publiees a l'image et apparences des genres (plan 81)."""
    b, S = partie.b, partie.b.struct
    pt = ctypes.POINTER(S["rg_particle_spawn"])
    disponible = b.appel("rg_host_particle_spawns", partie.h, ctypes.cast(None, pt), 0, None)
    if disponible > 0:
        n = min(disponible, 4096)
        tampon = (S["rg_particle_spawn"] * n)()
        copies = b.appel("rg_host_particle_spawns", partie.h, ctypes.cast(tampon, pt), n, None)
        for i in range(0, copies, max(1, copies // 64)):
            col.observer("particle_spawns", tampon[i])
    lt = ctypes.POINTER(S["rg_particle_look"])
    apparences = (S["rg_particle_look"] * 11)()
    b.appel("rg_host_particle_looks", partie.h, ctypes.cast(apparences, lt), 11)


def lire_eau_vitre(partie, col):
    b, S = partie.b, partie.b.struct
    eau = S["rg_windscreen_water"]()
    eau.struct_size = ctypes.sizeof(eau)
    b.appel("rg_host_windscreen_water", partie.h, ctypes.byref(eau))
    col.observer("windscreen_water", eau)


def lire_evenements(partie, col):
    b, S = partie.b, partie.b.struct
    ev = S["rg_host_event"]()
    vus = []
    while b.appel("rg_host_next_event", partie.h, ctypes.byref(ev)) == 1:
        col.observer("event", ev)
        vus.append(ev.kind)
        if len(vus) > 256:
            break
    return vus


def _decrire(b, nom_export, repertoire, identifiant):
    blob = b.struct["rg_blob"]()
    b.appel(nom_export, repertoire.encode("utf-8"), identifiant, ctypes.byref(blob))
    try:
        return json.loads(ctypes.string_at(blob.data, blob.length).decode("utf-8"))
    finally:
        b.appel("rg_content_free", ctypes.byref(blob))


def lire_descriptions(partie, col):
    """rg_content_describe_stage et _vehicle, puis rg_content_free ; JSON lu par json."""
    b = partie.b
    scene = _decrire(b, "rg_content_describe_stage", partie.content_root, partie.info.stage.id)
    col.observer_json("describe_stage", scene)
    vehicule = _decrire(b, "rg_content_describe_vehicle", partie.content_root, partie.info.vehicle.id)
    col.observer_json("describe_vehicle", vehicule)
    return scene, vehicule


def commandes(partie, image):
    """Commandes envoyees pendant la partie : focus, touche, souris, action de page de tableau de bord."""
    b = partie.b
    c = b.const
    if image == 2:
        b.appel("rg_host_set_focused", partie.h, 1)
        b.appel("rg_host_notify_pointer", partie.h, c["RG_POINTER_MOVE"], 0.5, 0.5)
    if image == 20:
        b.appel("rg_host_notify_key", partie.h, c["RG_KEY_Z"])
    if image == 60:
        b.appel("rg_host_send_action", partie.h, c["RG_ACTION_DASHBOARD_PAGE_NEXT"])


def lire_herbe(partie):
    """rg_host_grass_chunk du pave (0, 0)."""
    b, S = partie.b, partie.b.struct
    points = (S["rg_grass_point_view"] * 4096)()
    b.appel("rg_host_grass_chunk", partie.h, 0, 0, ctypes.cast(points, ctypes.POINTER(S["rg_grass_point_view"])), len(points))


def camera_et_rejeu(partie, image):
    """Camera libre (bascule aller et retour), pose de la camera affichee ; rejeu : vitesse montee puis redescendue."""
    b, S = partie.b, partie.b.struct
    if partie.rejeu_path:
        if image in (3, 4):
            b.appel("rg_host_replay_command", partie.h, 1 if image == 3 else 2, 0.0)
        return
    if image in (4, 8):
        axes = (ctypes.c_float * 3)()
        b.appel("rg_host_set_free_camera", partie.h, 0, ctypes.cast(axes, ctypes.POINTER(ctypes.c_float)), 0, 0, 2, 0.0, 0.0)
        b.appel("rg_host_free_camera_dragging", partie.h)
    if image == 5:
        pose = [(ctypes.c_float * 3)(*v) for v in ((0.0, 0.0, 1.0), (1.0, 0.0, 0.0), (0.0, 0.0, 1.0))]
        b.appel("rg_host_set_viewer", partie.h, *(ctypes.cast(v, ctypes.POINTER(ctypes.c_float)) for v in pose))


def apres_tick(partie, col, image, copier_textures):
    commandes(partie, image)
    camera_et_rejeu(partie, image)
    if image == 3:
        lire_herbe(partie)
    lire_evenements(partie, col)
    lire_traces(partie, col)
    lire_particules(partie, col)
    lire_oiseaux(partie, col)
    lire_objets_bord_piste(partie)
    lire_table_liaison(partie)
    lire_eau_vitre(partie, col)
    lire_route(partie, col, copier_textures)
