"""Buisson dense de sous-bois (myrte de cire, chêne myrte) : données seules ; voir hd_tree.py.

Morphologie (photos : C:\Projets\RacingGame-ressources\references\sebring\vegetation, bords de piste) :
- Port : masse ronde et dense de 1,6 à 2 m de haut, plus large que haute, tombant jusqu'au sol, sans trouée.
- Tronc : aucun, une dizaine de tiges fines qui partent ensemble du sol.
- Charpente : tiges grêles montantes puis arquées, fourches serrées ; tout le volume est garni de rameaux.
- Feuille : petite, ovale, coriace, vert olive mat, revers plus pâle.
- Écorce : brun-gris fin, lisse, sans mousse.
"""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (10, 0.030, 0.010, [(0.05, 0.25, 0), (0.45, 0.85, 5), (0.95, 1.35, -4), (1.15, 1.30, 3)], False),
    (52, 0.032, 0.010, [(0.05, 0.25, 0), (0.35, 0.95, -6), (0.80, 1.55, 4), (0.90, 1.45, -2)], False),
    (95, 0.030, 0.010, [(0.05, 0.25, 0), (0.50, 0.80, 6), (1.05, 1.25, -5), (1.25, 1.10, 2)], False),
    (140, 0.034, 0.010, [(0.05, 0.25, 0), (0.30, 1.00, -4), (0.60, 1.60, 5), (0.70, 1.50, 0)], False),
    (185, 0.030, 0.010, [(0.05, 0.25, 0), (0.55, 0.85, 4), (1.10, 1.30, -6), (1.25, 1.10, 3)], False),
    (228, 0.032, 0.010, [(0.05, 0.25, 0), (0.40, 0.95, -5), (0.85, 1.50, 4), (1.00, 1.35, -3)], False),
    (272, 0.030, 0.010, [(0.05, 0.25, 0), (0.45, 0.80, 5), (0.95, 1.20, -4), (1.15, 1.05, 2)], False),
    (318, 0.033, 0.010, [(0.05, 0.25, 0), (0.35, 0.90, -6), (0.75, 1.45, 5), (0.85, 1.35, -2)], False),
    (110, 0.026, 0.010, [(0.03, 0.30, 0), (0.12, 0.90, 60), (0.20, 1.50, 120), (0.15, 1.50, 200)], False),
]

PARAMS = {
    "seed": 8, "primaries": PRIMARIES, "holes": [], "clumps": 110, "moss_tufts": 0, "trunk_radius": 0.05,
    "trunk_straight": (0.045, 0.030, 0.35), "trunk_noise": 0.08,
    "sinuate": (0.06, 0.07), "fork_elev": (30, 60), "limb_zcap": 1.5, "card_scale": 0.36,
    "dome": {"rx": 1.35, "ry": 1.3, "z0": 0.65, "rz_up": 0.75, "rz_down": 0.55, "zmax": 1.5, "rmax": 1.45,
             "floor": (0.12, 0.0, 1.0, 2.0, 0.0), "clump_r": (0.24, 0.36), "tip_r": (0.24, 0.32)},
    "crown_centre": 0.7, "crown_radii": (1.45, 1.4, 0.9),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(44, 66, 30), s(58, 84, 36), s(74, 102, 44), s(98, 126, 58)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(120, 136, 90), s(136, 152, 104), s(152, 166, 120)],
        "twig": s(100, 80, 60),
        "rib_top": s(140, 150, 86), "rib_under": s(176, 182, 128),
        "leaf_length": (62, 92), "leaf_aspect": (0.40, 0.52), "leaf_shape": (1.7, 0.16),
        "under_share": (0.06, 0.12, 0.18, 0.60),
        "bark_cells": ((13, 4), (17, 20)),
        "bark_colors": ((52, 44, 36), (78, 68, 56), (102, 92, 78), (124, 114, 98), (146, 136, 120)),
        "bark_warm": (0.02, 0.01, -0.004), "bark_lichen": (0.50, 0.54, 0.44),
    },
    "budgets": (5000, 1700, 400),
    "variants": [
        {},
        {"mirror": True, "radius": 0.94, "height": 1.06},
        {"rotate": 70.0, "radius": 1.04, "height": 0.92, "drop": (4,)},
    ],
}
PREVIEW = {"dist": 7.0, "look": 0.5}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
