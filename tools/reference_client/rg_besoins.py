"""Besoins d'un moteur (besoins.json) : chargement, chemins, couverture des vues, resolution contre les structures."""
import ctypes
import json
import os
import re

CHEMIN_BESOINS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "besoins.json")

# source -> structure racine de l'en-tete
RACINES = {
    "frame": "rg_frame_view",
    "session_info": "rg_session_info",
    "vehicle_visual": "rg_vehicle_visual_info",
    "road_overlay": "rg_road_overlay_info",
    "skid_points": "rg_skid_point",
    "birds": "rg_bird",
    "windscreen_water": "rg_windscreen_water",
    "event": "rg_host_event",
    "ffb_sample": "rg_ffb_sample",
}
# sources dont les lectures sont des constantes (types) ou des noms d'exports
CONSTANTES = {"event": "RG_EVENT_", "road_texture": "RG_ROAD_TEXTURE_"}
JSON_SOURCES = ("describe_stage", "describe_vehicle")
# structures decrites comme feuilles (texte, pointeurs)
FEUILLES_STRUCT = ("rg_utf8_text16", "rg_utf8_text32", "rg_utf8_text64", "rg_utf8_text128")


def charger(chemin=CHEMIN_BESOINS):
    with open(chemin, encoding="utf-8") as f:
        return json.load(f)


def jetons(chemin):
    """'wheels.items[*].hub' -> ['wheels', 'items', '[*]', 'hub'] ; tout indice devient '[*]'."""
    chemin = re.sub(r"\.\*$", "", chemin.strip())
    return [("[*]" if t.startswith("[") else t) for t in re.findall(r"\[[^\]]*\]|[A-Za-z_]\w*", chemin)]


def normaliser_visuel(lecture):
    return re.sub(r"^adversaire\[[^\]]*\]\.?", "", lecture)


def feuilles(entetes, nom_struct, prefixe=()):
    """Chemins (listes de jetons) de toutes les feuilles d'une structure : scalaires, pointeurs, textes."""
    res = []
    for champ, t in entetes.champs[nom_struct]:
        if t[0] == "fn":
            res.append(prefixe + (champ,))
            continue
        base, etoiles, taille = t
        chemin = prefixe + (champ,)
        if taille is not None:
            chemin = chemin + ("[*]",)
        if base in entetes.champs and etoiles == 0 and base not in FEUILLES_STRUCT:
            res.extend(feuilles(entetes, base, chemin))
        else:
            res.append(chemin)
    return res


def resoudre(entetes, nom_struct, jts):
    """Vrai si les jetons existent dans la structure (un chemin plus court qu'une feuille reste valable)."""
    courant, i = nom_struct, 0
    while i < len(jts):
        j = jts[i]
        if courant is None:
            return False
        champs = dict(entetes.champs.get(courant, []))
        if j not in champs:
            return False
        t = champs[j]
        if t[0] == "fn":
            return i == len(jts) - 1
        base, etoiles, taille = t
        i += 1
        if taille is not None and i < len(jts) and jts[i] == "[*]":
            i += 1
        courant = base if (base in entetes.champs and etoiles == 0) else None
    return True


def couvre(prefixe, chemin):
    return tuple(chemin[:len(prefixe)]) == tuple(prefixe)


def verifier(entetes, donnees):
    """Rend (non_classes, lectures_invalides, doublons) ; chaque liste est vide si tout est classe."""
    classes = {}
    invalides = []
    ids = set()
    doublons = []
    for b in donnees["besoins"]:
        if b["id"] in ids:
            doublons.append(b["id"])
        ids.add(b["id"])
        src = b["source"]
        for lec in b["lectures"]:
            if src in CONSTANTES and lec in entetes.constantes:
                classes.setdefault(src, []).append((lec,))
            elif src in RACINES:
                lec2 = normaliser_visuel(lec) if src == "vehicle_visual" else lec
                jts = jetons(lec2)
                if not resoudre(entetes, RACINES[src], jts):
                    invalides.append("%s : %s.%s" % (b["id"], src, lec))
                classes.setdefault(src, []).append(tuple(jts))
            elif src == "export":
                if lec not in entetes.exports:
                    invalides.append("%s : export %s inconnu" % (b["id"], lec))
                classes.setdefault("export", []).append((lec,))
            elif src in CONSTANTES:
                if lec not in entetes.constantes:
                    invalides.append("%s : constante %s inconnue" % (b["id"], lec))
                classes.setdefault(src, []).append((lec,))
            elif src not in JSON_SOURCES and src != "road_texture":
                invalides.append("%s : source %s inconnue" % (b["id"], src))
    for ig in donnees["ignores"]:
        ns, _, reste = ig["chemin"].partition(".")
        classes.setdefault(ns, []).append(tuple(jetons(reste)) if reste else ())
    non_classes = []
    for src, racine in RACINES.items():
        for f in feuilles(entetes, racine):
            if not any(couvre(p, f) for p in classes.get(src, [])):
                non_classes.append("%s.%s" % (src, ".".join(f).replace(".[*]", "[*]")))
    for nom in entetes.exports:
        if not any(couvre(p, (nom,)) for p in classes.get("export", [])):
            non_classes.append("export." + nom)
    for c in entetes.constantes:
        for src, prefixe in CONSTANTES.items():
            if c.startswith(prefixe) and not any(couvre(p, (c,)) for p in classes.get(src, [])):
                non_classes.append("%s.%s" % (src, c))
    return non_classes, invalides, doublons
