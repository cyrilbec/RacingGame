"""Eucalyptus (Eucalyptus globulus) : données seules ; voir hd_tree.py (socle feuillu, aucun ajout).

Morphologie (photos : C:\Projets\RacingGame-ressources\references\arbres\eucalyptus) :
- Port : fût droit très haut, houppier étroit, irrégulier et clair, en haut du fût ; branches pendantes.
- Tronc : droit, élargi à la base, sans branche basse, rayon 0,45 m.
- Charpente : quelques charpentières montantes puis retombantes, groupées sur le tiers supérieur.
- Feuille : lancéolée, longue (10 à 20 cm), en faux, bleu-vert grisé, pendante en bouquets lâches.
- Écorce : lanières claires pelantes (crème, gris-bleu) sur fond brun, claire au bas du tronc.
"""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (10, 0.17, 0.04, [(0.12, 13.0, 0), (1.3, 15.2, 5), (2.8, 16.6, -4), (4.2, 16.4, 6)], False),
    (72, 0.16, 0.04, [(0.12, 14.6, 0), (1.0, 17.0, -5), (2.4, 18.8, 4), (3.6, 18.4, -3)], False),
    (135, 0.17, 0.04, [(0.12, 12.4, 0), (1.5, 14.6, 6), (3.2, 15.6, -5), (4.8, 14.8, 3)], False),
    (200, 0.16, 0.04, [(0.12, 15.2, 0), (1.1, 17.6, -6), (2.5, 19.2, 5), (3.8, 19.0, 0)], False),
    (265, 0.17, 0.04, [(0.12, 13.8, 0), (1.3, 16.0, 5), (2.9, 17.4, -4), (4.4, 17.0, 4)], False),
    (330, 0.16, 0.04, [(0.12, 16.0, 0), (1.0, 18.4, -4), (2.2, 20.0, 5), (3.1, 19.8, 0)], False),
    (105, 0.15, 0.035, [(0.05, 16.4, 0), (0.30, 19.0, 0), (0.45, 21.0, 90), (0.30, 22.4, 160)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon) : le ciel passe entre les bouquets
HOLES = [(2.6, 240, 17.4, 0.9), (2.2, 150, 19.4, 0.8), (3.2, 30, 16.0, 0.9), (1.8, 310, 21.0, 0.7)]

PARAMS = {
    "seed": 31, "primaries": PRIMARIES, "holes": HOLES, "clumps": 40, "moss_tufts": 0, "trunk_radius": 0.45,
    "trunk_straight": (0.30, 0.12, 15.0), "trunk_noise": 0.14, "trunk_flare": 0.25,
    "sinuate": (0.14, 0.16), "fork_elev": (10, 35), "limb_zcap": 22.5, "card_scale": 1.0,
    "dome": {"rx": 4.4, "ry": 4.2, "z0": 16.4, "rz_up": 3.4, "rz_down": 3.6, "zmax": 22.0, "rmax": 5.6,
             "floor": (13.0, 1.4, 2.0, 4.8, 0.6), "clump_r": (0.7, 1.0), "tip_r": (0.8, 1.05)},
    "crown_centre": 17.6, "crown_radii": (5.4, 5.2, 4.6),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(60, 88, 70), s(74, 104, 84), s(88, 120, 96), s(108, 138, 112)],
        "top_w": [0.28, 0.36, 0.26, 0.10],
        "under": [s(110, 134, 120), s(126, 150, 136), s(142, 164, 150)],
        "twig": s(112, 86, 70),
        "rib_top": s(130, 150, 124), "rib_under": s(170, 186, 168),
        "leaf_length": (66, 96), "leaf_aspect": (0.12, 0.18), "leaf_shape": (1.4, 0.04),
        "under_share": (0.12, 0.18, 0.24, 0.46),
        "bark_cells": ((7, 4), (10, 16)),
        "bark_colors": ((70, 56, 46), (104, 86, 70), (150, 132, 112), (186, 170, 150), (212, 200, 180)),
        "bark_warm": (0.02, 0.0, -0.02), "bark_lichen": (0.60, 0.60, 0.50),
    },
    "budgets": (12000, 3500, 800),
    "variants": [
        {},
        {"mirror": True, "radius": 0.92, "height": 0.98},
        {"rotate": 110.0, "radius": 1.06, "height": 0.94, "drop": (5,)},
    ],
}
PREVIEW = {"dist": 54.0, "look": 0.45}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
