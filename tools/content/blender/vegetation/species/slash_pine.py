"""Pin des marais (Pinus elliottii) : données seules ; voir hd_tree.py (socle feuillu, aucun ajout).

Morphologie (photos : C:\Projets\RacingGame-ressources\references\sebring\vegetation) :
- Port : fût droit et nu sur les deux tiers de la hauteur, houppier haut, clair et étroit en parasol irrégulier.
- Tronc : droit, écorce brun-orangé en plaques épaisses, sans branche basse.
- Charpente : peu de charpentières épaisses, montantes puis horizontales, groupées sous le sommet.
- Aiguilles : très longues (20 à 30 cm), par trois, en bouquets denses au bout des rameaux, vert foncé.
"""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (15, 0.17, 0.04, [(0.12, 15.2, 0), (1.2, 16.4, 5), (2.6, 17.4, -4), (3.9, 18.6, 6)], False),
    (78, 0.16, 0.04, [(0.12, 16.2, 0), (1.0, 17.6, -5), (2.2, 18.9, 4), (3.2, 20.4, -3)], False),
    (140, 0.17, 0.04, [(0.12, 14.8, 0), (1.4, 15.8, 6), (3.0, 16.6, -5), (4.4, 17.6, 3)], False),
    (205, 0.16, 0.04, [(0.12, 16.6, 0), (1.1, 18.0, -6), (2.4, 19.2, 5), (3.4, 20.8, 0)], False),
    (262, 0.17, 0.04, [(0.12, 15.6, 0), (1.3, 16.8, 5), (2.8, 17.8, -4), (4.1, 18.9, 4)], False),
    (325, 0.16, 0.04, [(0.12, 16.9, 0), (1.0, 18.2, -4), (2.1, 19.6, 5), (2.9, 21.2, 0)], False),
    (110, 0.15, 0.035, [(0.05, 17.2, 0), (0.25, 20.0, 0), (0.30, 22.6, 90), (0.20, 24.2, 160)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon) : le ciel passe entre les bouquets
HOLES = [(2.6, 240, 19.0, 0.9), (2.0, 160, 21.0, 0.8), (3.0, 40, 17.4, 0.8)]

PARAMS = {
    "seed": 14, "primaries": PRIMARIES, "holes": HOLES, "clumps": 38, "moss_tufts": 0, "trunk_radius": 0.30,
    "trunk_straight": (0.34, 0.14, 17.0), "trunk_noise": 0.12,
    "sinuate": (0.12, 0.14), "fork_elev": (15, 40), "limb_zcap": 23.5, "card_scale": 0.95,
    "dome": {"rx": 4.6, "ry": 4.4, "z0": 20.6, "rz_up": 3.0, "rz_down": 2.2, "zmax": 24.0, "rmax": 5.2,
             "floor": (18.0, 1.4, 2.0, 4.8, 0.6), "clump_r": (0.7, 1.0), "tip_r": (0.8, 1.05)},
    "crown_centre": 21.0, "crown_radii": (4.8, 4.6, 3.2),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(26, 50, 24), s(36, 64, 28), s(48, 80, 34), s(66, 100, 44)],
        "top_w": [0.28, 0.38, 0.24, 0.10],
        "under": [s(70, 90, 52), s(84, 104, 62), s(98, 118, 72)],
        "twig": s(96, 66, 46),
        "rib_top": s(90, 112, 56), "rib_under": s(120, 138, 84),
        "leaf_length": (96, 140), "leaf_aspect": (0.035, 0.055), "leaf_shape": (1.0, 0.0),
        "under_share": (0.10, 0.15, 0.20, 0.55),
        "bark_cells": ((9, 3), (12, 14)),
        "bark_colors": ((34, 26, 22), (58, 42, 32), (82, 58, 42), (104, 76, 56), (128, 96, 72)),
        "bark_warm": (0.03, 0.01, -0.01), "bark_lichen": (0.60, 0.60, 0.50),
    },
    "budgets": (9000, 3000, 700),
    "variants": [
        {},
        {"mirror": True, "radius": 0.94, "height": 1.06},
        {"rotate": 70.0, "radius": 1.04, "height": 0.94, "drop": (5,)},
    ],
}
PREVIEW = {"dist": 48.0, "look": 0.45}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
