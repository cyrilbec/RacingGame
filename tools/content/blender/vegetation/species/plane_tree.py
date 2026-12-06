"""Platane commun (Platanus x hispanica). Morphologie d'après les photos de références/arbres/plane_tree :
- Port : large et ovale, couronne dense en été, haute de 28 m pour 20 m de large, sur un tronc court.
- Tronc : court et épais, droit, dégagé jusqu'à 5 m, léger évasement à la base.
- Charpente : grosses branches ascendantes (45-70°) à partir de 5 m, en éventail, un axe central.
- Feuille : palmée large (15 à 20 cm), trois à cinq lobes pointus, vert moyen, revers plus pâle.
- Écorce : plaques camouflage gris, crème et olive qui s'écaillent, sans mousse.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (10, 0.30, 0.06, [(0.12, 5.2, 0), (1.48, 8.2, 6), (3.28, 12.0, -4), (5.15, 16.2, 7), (6.71, 20.0, 0), (7.49, 22.6, -4)], False),
    (68, 0.29, 0.06, [(0.12, 5.6, 0), (1.64, 8.8, -6), (3.59, 12.8, 5), (5.46, 17.0, -5), (7.02, 21.0, 4), (7.8, 23.4, 0)], False),
    (132, 0.30, 0.06, [(0.12, 5.0, 0), (1.4, 7.9, 7), (3.12, 11.6, -4), (4.99, 15.8, 6), (6.55, 19.6, -3), (7.33, 22.0, 0)], False),
    (196, 0.29, 0.06, [(0.12, 5.8, 0), (1.56, 9.0, -7), (3.43, 13.2, 4), (5.3, 17.4, -6), (6.86, 21.6, 5), (7.64, 24.0, 0)], False),
    (255, 0.30, 0.06, [(0.12, 5.4, 0), (1.48, 8.5, 6), (3.35, 12.4, -4), (5.23, 16.6, 5), (6.79, 20.6, -5), (7.57, 23.0, 0)], False),
    (318, 0.29, 0.06, [(0.12, 5.1, 0), (1.56, 8.1, -5), (3.2, 11.9, 4), (5.07, 16.0, -5), (6.63, 19.8, 4), (7.41, 22.4, 0)], False),
    (100, 0.24, 0.05, [(0.06, 5.0, 0), (0.39, 11.0, 0), (0.47, 17.0, 90), (0.62, 22.0, 130), (0.47, 26.0, 190)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(6.0, 235, 14.0, 1.0), (4.6, 150, 18.5, 0.9), (3.4, 20, 22.5, 0.8)]

PARAMS = {
    "seed": 36, "primaries": PRIMARIES, "holes": HOLES, "clumps": 170, "moss_tufts": 0, "trunk_radius": 0.45,
    "trunk_straight": (0.47, 0.32, 5.0), "trunk_noise": 0.10,
    "sinuate": (0.16, 0.20), "fork_elev": (35, 62), "limb_zcap": 25.0,
    "dome": {"rx": 7.2, "ry": 6.9, "z0": 15.5, "rz_up": 10.5, "rz_down": 9.5, "zmax": 28.0, "rmax": 8.0,
             "floor": (4.7, 1.4, 8.0, 5.0, 0.6), "clump_r": (1.0, 1.4), "tip_r": (0.95, 1.2)},
    "crown_centre": 16.0, "crown_radii": (7.8, 7.3, 9.4),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(52, 88, 36), s(66, 106, 44), s(82, 126, 54), s(104, 148, 66)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(120, 148, 96), s(138, 164, 112), s(156, 180, 130)],
        "twig": s(110, 96, 80),
        "rib_top": s(132, 156, 88), "rib_under": s(170, 184, 132),
        "leaf_length": (84, 120), "leaf_aspect": (0.85, 1.0), "leaf_shape": (1.0, 0.0),
        "under_share": (0.08, 0.14, 0.20, 0.58),
        "bark_cells": ((6, 5), (7, 11)),
        "bark_colors": ((92, 96, 78), (130, 132, 108), (176, 172, 146), (206, 200, 172), (150, 152, 120)),
        "bark_warm": (0.0, 0.0, 0.0), "bark_lichen": (0.7, 0.72, 0.62),
    },
    "budgets": (15000, 5000, 1200),
    "variants": [
        {},
        {"mirror": True, "radius": 0.92, "height": 1.07, "drop": (3,)},
        {"rotate": 55.0, "radius": 1.08, "height": 0.90, "drop": (5,)},
        {"mirror": True, "rotate": 120.0, "radius": 0.85, "height": 0.97, "drop": (1, 4)},
        {"rotate": 200.0, "radius": 1.04, "height": 1.12, "drop": (2,)},
    ],
}
PREVIEW = {"dist": 70.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
