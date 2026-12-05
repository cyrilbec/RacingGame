"""Chêne laurier (Quercus laurifolia). Morphologie d'après les photos de l'utilisateur :
- Port : dôme dense, rond, plus haut que large, houppier compact sur un fût élevé ; pas de branche basse ni rampante.
- Tronc : droit, cylindrique, dégagé jusqu'à 4-5 m, léger évasement à la base.
- Charpente : 6 charpentières montantes (55-68°) à partir de 4 m, en éventail, un axe central ; fourches hautes, branchage fin.
- Feuille : lancéolée étroite, 3 à 4 fois plus longue que large, vert foncé luisant, revers pâle, nervure claire.
- Écorce : gris clair verdâtre, lisse à fines crêtes peu profondes, plaques de lichen vert-de-gris ; sans mousse espagnole.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (20, 0.25, 0.05, [(0.15, 4.2, 0), (1.3, 6.4, 6), (2.7, 9.0, -3), (4.3, 11.4, 8), (5.8, 13.4, 0), (7.0, 15.0, -5)], False),
    (82, 0.24, 0.05, [(0.15, 4.4, 0), (1.2, 6.7, -6), (2.5, 9.4, 4), (3.9, 11.6, -7), (5.3, 13.5, 3), (6.5, 14.8, 0)], False),
    (143, 0.26, 0.05, [(0.15, 4.0, 0), (1.4, 6.1, 8), (3.0, 8.6, -2), (4.8, 10.6, 6), (6.4, 12.4, -4), (7.5, 13.6, 2)], False),
    (203, 0.23, 0.05, [(0.15, 4.6, 0), (1.1, 6.9, -7), (2.3, 9.7, 3), (3.6, 12.2, -5), (4.9, 14.4, 6), (5.8, 16.0, 0)], False),
    (262, 0.25, 0.05, [(0.15, 4.3, 0), (1.3, 6.5, 7), (2.8, 8.9, -4), (4.5, 10.9, 5), (6.0, 12.8, -6), (7.2, 14.2, 0)], False),
    (322, 0.24, 0.05, [(0.15, 4.1, 0), (1.2, 6.4, -8), (2.6, 9.2, 2), (4.1, 11.9, -6), (5.5, 14.0, 5), (6.6, 15.4, 0)], False),
    (110, 0.23, 0.045, [(0.05, 4.0, 0), (0.35, 7.2, 0), (0.30, 10.4, 90), (0.70, 13.4, 130), (0.55, 16.0, 190)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(4.8, 240, 10.5, 0.9), (3.6, 160, 14.0, 0.8)]

PARAMS = {
    "seed": 12, "primaries": PRIMARIES, "holes": HOLES, "clumps": 150, "moss_tufts": 0, "trunk_radius": 0.38,
    "trunk_straight": (0.42, 0.30, 4.4), "trunk_noise": 0.10,
    "sinuate": (0.20, 0.22), "fork_elev": (30, 62), "limb_zcap": 16.5,
    "dome": {"rx": 6.2, "ry": 6.0, "z0": 10.6, "rz_up": 7.2, "rz_down": 5.4, "zmax": 17.0, "rmax": 7.0,
             "floor": (5.4, 1.4, 2.5, 7.0, 0.8), "clump_r": (0.95, 1.35), "tip_r": (0.9, 1.15)},
    "crown_centre": 10.6, "crown_radii": (8.2, 8.0, 8.6),
    "lichen": (0.16, 0.0, 0.26),
    "textures": {
        "top": [s(30, 52, 27), s(42, 68, 33), s(56, 86, 41), s(78, 110, 56)],
        "top_w": [0.28, 0.38, 0.24, 0.10],
        "under": [s(118, 138, 104), s(134, 152, 118), s(150, 165, 130)],
        "twig": s(92, 72, 56),
        "rib_top": s(150, 160, 96), "rib_under": s(176, 182, 140),
        "leaf_length": (66, 100), "leaf_aspect": (0.24, 0.33), "leaf_shape": (2.0, 0.06),
        "under_share": (0.06, 0.12, 0.18, 0.60),
        "bark_cells": ((13, 3), (16, 18)),
        "bark_colors": ((36, 34, 30), (58, 57, 50), (82, 82, 73), (106, 108, 97), (134, 138, 124)),
        "bark_warm": (0.02, 0.01, -0.004), "bark_lichen": (0.56, 0.64, 0.52),
    },
    "budgets": (15000, 4500, 950),
    "variants": [
        {},
        {"mirror": True, "radius": 0.94, "height": 1.05},
        {"rotate": 70.0, "radius": 0.96, "height": 0.96, "drop": (5,)},
    ],
}
PREVIEW = {"dist": 40.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
