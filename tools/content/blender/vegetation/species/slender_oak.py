"""Chêne élancé (Quercus nigra, chêne d'eau). Morphologie d'après les photos de l'utilisateur :
- Port : dôme ovoïde plus haut que large, dense et régulier, sur un fût dégagé ; pas de branche basse ni rampante.
- Tronc : droit, cylindrique, dégagé jusqu'à 4 m, léger évasement à la base, quelques nœuds.
- Charpente : 6 charpentières montantes (50-68°) à partir de 4 m, en éventail, un axe central ; branchage fin et dressé.
- Feuille : spatulée, étroite à la base, élargie et à trois lobes courts au sommet, vert moyen mat, revers plus pâle.
- Écorce : gris-brun foncé, crêtes verticales épaisses et fendillées, sans mousse ni lichen marqué.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (15, 0.17, 0.04, [(0.09, 3.9, 0), (0.74, 5.8, 6), (1.48, 8.0, -4), (2.37, 10.2, 7), (3.11, 12.2, 0), (3.63, 13.6, -4)], False),
    (75, 0.16, 0.04, [(0.09, 4.1, 0), (0.81, 6.1, -6), (1.63, 8.4, 4), (2.52, 10.4, -6), (3.26, 12.4, 3), (3.70, 13.7, 0)], False),
    (137, 0.17, 0.04, [(0.09, 3.8, 0), (0.89, 5.6, 7), (1.78, 7.7, -3), (2.74, 9.7, 5), (3.55, 11.5, -3), (4.00, 12.8, 0)], False),
    (198, 0.16, 0.04, [(0.09, 4.3, 0), (0.67, 6.3, -6), (1.33, 8.7, 3), (2.07, 11.0, -5), (2.74, 13.0, 5), (3.11, 14.2, 0)], False),
    (258, 0.17, 0.04, [(0.09, 4.0, 0), (0.81, 5.9, 6), (1.70, 8.0, -4), (2.66, 10.0, 4), (3.48, 11.8, -5), (3.92, 13.0, 0)], False),
    (320, 0.16, 0.04, [(0.09, 3.9, 0), (0.74, 5.9, -7), (1.55, 8.2, 2), (2.44, 10.4, -5), (3.18, 12.4, 4), (3.63, 13.8, 0)], False),
    (100, 0.15, 0.035, [(0.03, 3.9, 0), (0.18, 6.8, 0), (0.16, 9.6, 90), (0.37, 12.4, 130), (0.30, 14.4, 190)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(3.6, 235, 9.2, 0.7), (2.8, 150, 11.8, 0.6)]

PARAMS = {
    "seed": 7, "primaries": PRIMARIES, "holes": HOLES, "clumps": 140, "moss_tufts": 0, "trunk_radius": 0.27,
    "trunk_straight": (0.30, 0.20, 4.0), "trunk_noise": 0.12,
    "sinuate": (0.16, 0.18), "fork_elev": (35, 62), "limb_zcap": 14.0,
    "dome": {"rx": 4.0, "ry": 3.9, "z0": 8.4, "rz_up": 5.8, "rz_down": 5.4, "zmax": 14.6, "rmax": 4.6,
             "floor": (3.7, 1.0, 1.4, 4.0, 0.5), "clump_r": (0.75, 1.05), "tip_r": (0.7, 0.95)},
    "crown_centre": 9.0, "crown_radii": (4.14, 5.4, 6.2),
    "lichen": (0.06, 0.02, 0.10),
    "textures": {
        "top": [s(40, 66, 32), s(52, 82, 38), s(66, 100, 46), s(88, 124, 60)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(112, 134, 92), s(128, 150, 106), s(146, 166, 122)],
        "twig": s(96, 70, 52),
        "rib_top": s(138, 154, 88), "rib_under": s(172, 182, 130),
        "leaf_length": (62, 92), "leaf_aspect": (0.40, 0.52), "leaf_shape": (1.7, 0.16),
        "under_share": (0.06, 0.12, 0.18, 0.60),
        "bark_cells": ((13, 4), (17, 20)),
        "bark_colors": ((28, 25, 22), (46, 41, 36), (66, 60, 53), (90, 84, 76), (118, 112, 102)),
        "bark_warm": (0.02, 0.01, -0.004), "bark_lichen": (0.50, 0.54, 0.44),
    },
    "budgets": (9000, 2500, 500),
    "variants": [
        {},
        {"mirror": True, "radius": 0.94, "height": 1.05},
        {"rotate": 70.0, "radius": 0.96, "height": 0.96, "drop": (5,)},
    ],
}
PREVIEW = {"dist": 34.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials, state="leaf"):
    return H.build_variant(PARAMS, variant, materials, state)
