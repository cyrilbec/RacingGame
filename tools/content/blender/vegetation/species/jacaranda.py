"""Jacaranda (Jacaranda mimosifolia), sans fleurs. Morphologie d'après les photos de référence :
- Port : couronne ouverte en parasol aplati, plus large que haute, sur un fût court.
- Tronc : court, souvent incliné et fourchu à 2-3 m, léger évasement à la base.
- Charpente : 6 charpentières sinueuses, étalées à faible élévation, rameaux fins et tortueux.
- Feuille : bipennée, folioles minuscules, vert clair, touffes fines et aérées.
- Écorce : gris-brun, fissurée en plaques longitudinales peu profondes.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (20, 0.15, 0.035, [(0.10, 2.6, 0), (1.09, 4.6, 8), (2.35, 6.4, -6), (3.61, 8.0, 7), (4.54, 9.2, 0)], False),
    (82, 0.14, 0.035, [(0.10, 2.8, 0), (1.26, 4.9, -8), (2.60, 6.8, 6), (3.86, 8.3, -5), (4.79, 9.4, 0)], False),
    (143, 0.15, 0.035, [(0.10, 2.5, 0), (1.01, 4.4, 9), (2.27, 6.2, -7), (3.44, 7.8, 6), (4.37, 8.9, 0)], False),
    (205, 0.14, 0.035, [(0.10, 2.9, 0), (1.34, 5.1, -9), (2.69, 7.0, 5), (3.95, 8.6, -6), (4.87, 9.7, 0)], False),
    (266, 0.15, 0.035, [(0.10, 2.7, 0), (1.18, 4.7, 8), (2.44, 6.5, -5), (3.70, 8.1, 7), (4.62, 9.1, 0)], False),
    (327, 0.14, 0.035, [(0.10, 2.6, 0), (1.09, 4.5, -7), (2.35, 6.3, 6), (3.53, 7.9, -6), (4.45, 9.0, 0)], False),
    (110, 0.12, 0.03, [(0.04, 2.8, 0), (0.42, 5.4, 60), (0.76, 7.6, 120), (0.59, 9.4, 200), (0.76, 10.6, 250)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(3.4, 240, 8.0, 0.8), (2.7, 150, 8.6, 0.7), (3.7, 40, 7.8, 0.7)]

PARAMS = {
    "seed": 7, "primaries": PRIMARIES, "holes": HOLES, "clumps": 150, "moss_tufts": 0, "trunk_radius": 0.30,
    "trunk_straight": (0.30, 0.20, 2.2), "trunk_noise": 0.16,
    "sinuate": (0.20, 0.24), "fork_elev": (22, 48), "limb_zcap": 10.5,
    "dome": {"rx": 4.2, "ry": 4.1, "z0": 6.4, "rz_up": 2.7, "rz_down": 2.4, "zmax": 11.6, "rmax": 4.7,
             "floor": (3.4, 0.8, 1.2, 3.6, 0.5), "clump_r": (0.7, 1.0), "tip_r": (0.65, 0.9)},
    "crown_centre": 8.2, "crown_radii": (4.7, 4.5, 3.1),
    "lichen": (0.05, 0.02, 0.08),
    "textures": {
        "top": [s(78, 112, 48), s(94, 132, 56), s(112, 152, 66), s(138, 174, 84)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        # floraison (mai-juin, photos de Long Beach, UC ANR) : violet bleuté, même découpe que l'atlas feuillu
        "bloom_top": [s(104, 84, 150), s(124, 100, 172), s(146, 120, 192), s(176, 152, 214)],
        "under": [s(120, 148, 90), s(138, 164, 104), s(156, 180, 120)],
        "twig": s(88, 70, 54),
        "rib_top": s(142, 170, 92), "rib_under": s(176, 194, 132),
        "leaf_length": (52, 80), "leaf_aspect": (0.28, 0.38), "leaf_shape": (1.7, 0.12),
        "under_share": (0.06, 0.12, 0.18, 0.60),
        "bark_cells": ((10, 4), (14, 18)),
        "bark_colors": ((40, 34, 29), (62, 54, 46), (86, 77, 67), (112, 103, 91), (138, 129, 116)),
        "bark_warm": (0.02, 0.01, -0.004), "bark_lichen": (0.50, 0.54, 0.44),
    },
    "budgets": (12000, 3500, 800),
    "variants": [
        {},
        {"mirror": True, "radius": 0.92, "height": 1.06},
        {"rotate": 75.0, "radius": 1.05, "height": 0.94, "drop": (6,)},
    ],
}
PREVIEW = {"dist": 28.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
