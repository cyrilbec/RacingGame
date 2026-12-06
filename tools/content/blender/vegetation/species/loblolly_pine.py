"""Pin a encens (Pinus taeda) : donnees seules ; voir hd_tree.py (socle feuillu, aucun ajout).

Morphologie (photos : C:\Projets\RacingGame-ressources\references\arbres\loblolly_pine) :
- Port : fut droit et nu sur 65 % de la hauteur, houppier etroit en dome clair.
- Tronc : droit, ecorce brun-gris en plaques profondes, sans branche basse.
- Charpente : charpentieres fines, montantes puis horizontales, groupees sous le sommet.
- Aiguilles : par trois, 12 a 22 cm (plus courtes que le pin des marais), vert moyen en bouquets.
"""
import hd_textures as T
import hd_tree as H

s = T._s

PRIMARIES = [
    (15, 0.14, 0.035, [(0.12, 17.2, 0), (1.0, 18.4, 5), (2.1, 19.4, -4), (3.2, 20.6, 6)], False),
    (78, 0.13, 0.035, [(0.12, 18.2, 0), (0.9, 19.6, -5), (1.8, 20.9, 4), (2.6, 22.4, -3)], False),
    (140, 0.14, 0.035, [(0.12, 16.8, 0), (1.1, 17.8, 6), (2.4, 18.6, -5), (3.6, 19.6, 3)], False),
    (205, 0.13, 0.035, [(0.12, 18.6, 0), (0.9, 20.0, -6), (2.0, 21.2, 5), (2.8, 22.8, 0)], False),
    (262, 0.14, 0.035, [(0.12, 17.6, 0), (1.0, 18.8, 5), (2.3, 19.8, -4), (3.4, 20.9, 4)], False),
    (325, 0.13, 0.035, [(0.12, 18.9, 0), (0.8, 20.2, -4), (1.7, 21.6, 5), (2.4, 23.2, 0)], False),
    (110, 0.12, 0.03, [(0.05, 19.2, 0), (0.22, 22.0, 0), (0.26, 24.6, 90), (0.18, 26.2, 160)], False),
]

HOLES = [(2.2, 240, 21.0, 0.8), (1.7, 160, 23.0, 0.7), (2.6, 40, 19.4, 0.7)]

PARAMS = {
    "seed": 28, "primaries": PRIMARIES, "holes": HOLES, "clumps": 40, "moss_tufts": 0, "trunk_radius": 0.30,
    "trunk_straight": (0.34, 0.14, 19.0), "trunk_noise": 0.10,
    "sinuate": (0.10, 0.12), "fork_elev": (15, 40), "limb_zcap": 25.5, "card_scale": 0.85,
    "dome": {"rx": 3.8, "ry": 3.6, "z0": 22.4, "rz_up": 3.2, "rz_down": 2.6, "zmax": 26.0, "rmax": 4.5,
             "floor": (20.0, 1.2, 1.8, 3.9, 0.6), "clump_r": (0.6, 0.9), "tip_r": (0.7, 0.95)},
    "crown_centre": 22.5, "crown_radii": (4.0, 3.8, 3.4),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(34, 62, 30), s(46, 78, 34), s(58, 94, 40), s(74, 110, 50)],
        "top_w": [0.28, 0.38, 0.24, 0.10],
        "under": [s(76, 96, 56), s(88, 110, 66), s(100, 122, 76)],
        "twig": s(92, 70, 54),
        "rib_top": s(96, 118, 62), "rib_under": s(124, 140, 90),
        "leaf_length": (70, 108), "leaf_aspect": (0.035, 0.055), "leaf_shape": (1.0, 0.0),
        "under_share": (0.10, 0.15, 0.20, 0.55),
        "bark_cells": ((8, 3), (11, 13)),
        "bark_colors": ((36, 32, 30), (60, 52, 46), (86, 76, 66), (110, 98, 86), (134, 120, 106)),
        "bark_warm": (0.02, 0.0, -0.01), "bark_lichen": (0.60, 0.60, 0.50),
    },
    "budgets": (12000, 3000, 700),
    "variants": [
        {},
        {"mirror": True, "radius": 0.92, "height": 1.0, "drop": (2,)},
        {"rotate": 70.0, "radius": 0.93, "height": 0.97, "drop": (5,)},
    ],
}
PREVIEW = {"dist": 52.0, "look": 0.45}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)






