"""Caryer (Carya, type shagbark). Morphologie d'après les repères du prompt (photos références/arbres/hickory, sans feuillage) :
- Port : couronne ovale ouverte, plus haute que large, sur un fût dégagé jusqu'à 8-9 m.
- Tronc : droit, cylindrique, axe central continu presque jusqu'au sommet.
- Charpente : branches montantes puis arquées, assez irrégulières, étagées à partir de 9 m.
- Feuille : composée de 5 à 7 folioles lancéolées (imitée par une feuille allongée), vert moyen, revers plus clair.
- Écorce : gris sombre, longues écailles rugueuses en plaques verticales, sans lichen.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (10, 0.22, 0.045, [(0.15, 9.0, 0), (1.6, 10.6, 6), (3.4, 12.2, -4), (5.4, 13.8, 7), (7.2, 15.0, 0)], False),
    (72, 0.21, 0.045, [(0.15, 9.6, 0), (1.5, 11.2, -6), (3.1, 12.8, 5), (5.0, 14.2, -5), (6.6, 15.4, 0)], False),
    (133, 0.22, 0.045, [(0.15, 9.2, 0), (1.7, 10.8, 7), (3.5, 12.4, -4), (5.6, 14.0, 6), (7.4, 15.2, 0)], False),
    (195, 0.21, 0.045, [(0.15, 10.0, 0), (1.4, 11.6, -7), (2.9, 13.2, 4), (4.6, 14.8, -6), (6.2, 16.0, 0)], False),
    (257, 0.22, 0.045, [(0.15, 9.4, 0), (1.6, 11.0, 6), (3.3, 12.6, -4), (5.2, 14.2, 5), (6.9, 15.4, 0)], False),
    (318, 0.21, 0.045, [(0.15, 9.8, 0), (1.5, 11.4, -5), (3.0, 13.0, 4), (4.8, 14.6, -5), (6.4, 15.8, 0)], False),
    (40, 0.17, 0.04, [(0.15, 14.5, 0), (1.3, 16.2, 6), (2.8, 17.8, -4), (4.4, 19.2, 5), (5.8, 20.4, 0)], False),
    (160, 0.17, 0.04, [(0.15, 15.0, 0), (1.2, 16.8, -6), (2.6, 18.4, 4), (4.0, 19.8, -4), (5.4, 21.0, 0)], False),
    (280, 0.17, 0.04, [(0.15, 14.8, 0), (1.3, 16.5, 5), (2.7, 18.1, -3), (4.2, 19.5, 4), (5.6, 20.7, 0)], False),
    (100, 0.15, 0.035, [(0.12, 19.0, 0), (0.9, 20.6, 5), (2.0, 21.8, -4), (3.1, 22.8, 4), (4.0, 23.6, 0)], False),
    (220, 0.15, 0.035, [(0.12, 19.6, 0), (0.8, 21.2, -5), (1.9, 22.4, 3), (2.9, 23.3, -4), (3.7, 24.0, 0)], False),
    (340, 0.15, 0.035, [(0.12, 19.3, 0), (0.9, 20.9, 4), (2.0, 22.1, -3), (3.0, 23.0, 4), (3.8, 23.8, 0)], False),
    (110, 0.18, 0.03, [(0.05, 9.0, 0), (0.25, 14.0, 0), (0.30, 19.0, 90), (0.45, 22.5, 130), (0.30, 24.5, 190)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(4.4, 240, 12.5, 1.0), (3.4, 130, 16.5, 0.9), (2.6, 20, 20.5, 0.8)]

PARAMS = {
    "seed": 32, "primaries": PRIMARIES, "holes": HOLES, "clumps": 150, "moss_tufts": 0, "trunk_radius": 0.40,
    "trunk_straight": (0.42, 0.22, 9.0), "trunk_noise": 0.08,
    "sinuate": (0.14, 0.16), "fork_elev": (22, 55), "limb_zcap": 25.0,
    "dome": {"rx": 6.6, "ry": 6.2, "z0": 15.5, "rz_up": 8.0, "rz_down": 6.4, "zmax": 25.0, "rmax": 8.0,
             "floor": (4.4, 1.2, 9.0, 8.0, 0.8), "clump_r": (0.9, 1.3), "tip_r": (0.85, 1.1)},
    "crown_centre": 15.5, "crown_radii": (8.0, 7.6, 9.5),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(48, 82, 32), s(62, 100, 40), s(78, 120, 48), s(100, 142, 60)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(104, 136, 78), s(120, 152, 92), s(136, 166, 106)],
        "twig": s(70, 60, 50),
        "rib_top": s(128, 156, 86), "rib_under": s(160, 182, 126),
        "leaf_length": (74, 110), "leaf_aspect": (0.20, 0.28), "leaf_shape": (1.9, 0.08),
        "under_share": (0.08, 0.14, 0.20, 0.58),
        "bark_cells": ((7, 3), (9, 24)),
        "bark_colors": ((34, 32, 28), (54, 51, 46), (76, 73, 67), (98, 95, 88), (122, 118, 110)),
        "bark_warm": (0.01, 0.0, -0.004), "bark_lichen": (0.7, 0.72, 0.66),
    },
    "budgets": (14000, 4000, 900),
    "variants": [
        {"radius": 0.96},
        {"mirror": True, "radius": 0.92, "height": 1.05, "drop": (7,)},
        {"rotate": 64.0, "radius": 0.98, "height": 0.95, "drop": (4, 9)},
    ],
}
PREVIEW = {"dist": 50.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials, state="leaf"):
    return H.build_variant(PARAMS, variant, materials, state)
