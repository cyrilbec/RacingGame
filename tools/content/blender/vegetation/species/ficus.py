"""Ficus (Ficus microcarpa). Morphologie d'après les photos (références/arbres/ficus) :
- Port : couronne très large et dense en dôme bas, plus large que haute ; racines aériennes pendantes omises.
- Tronc : court et fort, contreforts évasés à la base, se divise très bas.
- Charpente : grosses charpentières presque horizontales, sinueuses, relevées en bout, peu de montantes.
- Feuille : ovale, bout pointu, coriace, vert sombre luisant, revers plus clair.
- Écorce : lisse, gris clair, légères crêtes et lenticelles, sans mousse ni lichen marqué.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (10, 0.42, 0.07, [(0.1, 2.6, 0), (1.7, 3.9, 6), (3.3, 4.9, -4), (4.9, 6.3, 7), (6.1, 7.8, -3), (6.8, 9.4, 4)], False),
    (68, 0.40, 0.07, [(0.1, 2.8, 0), (1.8, 4.2, -7), (3.6, 5.3, 3), (5.2, 6.5, -6), (6.2, 8.1, 3)], False),
    (128, 0.42, 0.07, [(0.1, 2.5, 0), (1.5, 3.6, 8), (3.3, 4.6, -3), (4.9, 6.0, 6), (6.2, 7.4, -4), (6.8, 8.9, 3)], False),
    (190, 0.40, 0.07, [(0.1, 2.9, 0), (1.9, 4.3, -6), (3.7, 5.2, 4), (5.3, 6.6, -5), (6.4, 8.2, 3)], False),
    (250, 0.41, 0.07, [(0.1, 2.7, 0), (1.7, 3.8, 7), (3.5, 4.8, -4), (5.0, 6.2, 5), (6.1, 7.7, -3), (6.7, 9.2, 4)], False),
    (312, 0.39, 0.07, [(0.1, 2.8, 0), (1.8, 4.1, -8), (3.6, 5.1, 3), (5.2, 6.4, -6), (6.3, 8.0, 3)], False),
    (40, 0.30, 0.06, [(0.1, 3.4, 0), (1.0, 6.0, 8), (2.1, 8.2, -5), (3.2, 10.0, 6), (4.0, 11.4, 0)], False),
    (160, 0.30, 0.06, [(0.1, 3.3, 0), (1.1, 5.8, -7), (2.3, 8.0, 4), (3.3, 9.8, -6), (4.1, 11.2, 0)], False),
    (285, 0.30, 0.06, [(0.1, 3.5, 0), (0.9, 6.2, 7), (2.0, 8.6, -4), (3.0, 10.4, 5), (3.7, 11.8, 0)], False),
    (105, 0.34, 0.05, [(0.1, 3.2, 0), (0.3, 6.0, 0), (0.2, 8.6, 90), (0.7, 11.0, 150), (0.5, 12.6, 220)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(4.2, 230, 7.4, 1.2), (5.2, 40, 7.0, 1.1), (3.2, 150, 9.3, 1.0)]

PARAMS = {
    "seed": 17, "primaries": PRIMARIES, "holes": HOLES, "clumps": 150, "moss_tufts": 0, "trunk_radius": 0.60,
    "trunk_straight": (0.62, 0.36, 3.2), "trunk_noise": 0.10,
    "sinuate": (0.18, 0.16), "fork_elev": (25, 55), "limb_zcap": 12.5,
    "dome": {"rx": 6.4, "ry": 6.2, "z0": 7.6, "rz_up": 5.2, "rz_down": 4.2, "zmax": 13.8, "rmax": 7.0,
             "floor": (4.6, 1.6, 1.5, 5.7, 0.7), "clump_r": (0.95, 1.4), "tip_r": (0.95, 1.25)},
    "crown_centre": 8.0, "crown_radii": (7.4, 7.2, 6.0),
    "lichen": (0.04, 0.0, 0.08),
    "textures": {
        "top": [s(20, 46, 24), s(28, 60, 30), s(38, 76, 38), s(54, 98, 50)],
        "top_w": [0.30, 0.38, 0.22, 0.10],
        "under": [s(70, 100, 62), s(84, 114, 72), s(98, 128, 82)],
        "twig": s(100, 90, 76),
        "rib_top": s(120, 140, 86), "rib_under": s(150, 166, 112),
        "leaf_length": (64, 96), "leaf_aspect": (0.36, 0.46), "leaf_shape": (2.0, 0.08),
        "under_share": (0.08, 0.14, 0.20, 0.58),
        "bark_cells": ((10, 3), (14, 14)),
        "bark_colors": ((70, 66, 60), (100, 96, 90), (130, 126, 120), (156, 152, 146), (180, 176, 170)),
        "bark_warm": (0.01, 0.0, -0.01), "bark_lichen": (0.7, 0.72, 0.66),
    },
    "budgets": (15000, 4500, 950),
    "variants": [
        {"radius": 0.95},
        {"mirror": True, "radius": 0.94, "height": 1.07},
        {"rotate": 64.0, "radius": 1.04, "height": 0.95, "drop": (3, 8)},
    ],
}
PREVIEW = {"dist": 46.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
