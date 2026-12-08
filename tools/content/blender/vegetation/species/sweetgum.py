"""Liquidambar (Liquidambar styraciflua) : données seules ; voir hd_tree.py (socle feuillu, aucun ajout).

Morphologie (photos : C:\\Projets\\RacingGame-ressources\\references\\arbres\\sweetgum) :
- Port : couronne conique à ovale régulière, large à mi-hauteur, pointue en haut, feuillage dense jusqu'en bas.
- Tronc : droit, cylindrique, axe central tenu jusqu'à la cime, rayon 0,35 m.
- Charpente : charpentières montantes (40-60°) dès 3 m, étagées, plus courtes vers le haut.
- Feuille : palmée à cinq lobes pointus (étoilée), vert franc, revers plus pâle.
- Écorce : gris-brun profondément crêtée en longues côtes ; rameaux subéreux omis.
"""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (15, 0.20, 0.045, [(0.12, 3.4, 0), (1.5, 5.0, 5), (3.2, 6.8, -4), (4.8, 8.2, 6), (5.9, 9.4, 0)], False),
    (78, 0.19, 0.045, [(0.12, 4.6, 0), (1.4, 6.4, -5), (3.0, 8.4, 4), (4.4, 10.0, -5), (5.4, 11.2, 0)], False),
    (140, 0.19, 0.045, [(0.12, 3.8, 0), (1.6, 5.6, 6), (3.3, 7.6, -3), (4.9, 9.0, 5), (6.0, 10.2, 0)], False),
    (205, 0.18, 0.045, [(0.12, 5.6, 0), (1.3, 7.6, -6), (2.7, 9.8, 4), (3.9, 11.6, -4), (4.7, 12.8, 0)], False),
    (268, 0.19, 0.045, [(0.12, 4.2, 0), (1.5, 6.0, 5), (3.1, 8.0, -4), (4.6, 9.6, 5), (5.6, 10.8, 0)], False),
    (330, 0.18, 0.045, [(0.12, 6.6, 0), (1.2, 8.6, 6), (2.4, 10.8, -4), (3.4, 12.6, 4), (4.0, 14.0, 0)], False),
    (45, 0.17, 0.04, [(0.12, 8.2, 0), (1.0, 10.2, -5), (2.0, 12.4, 4), (2.8, 14.2, -3), (3.2, 15.4, 0)], False),
    (240, 0.16, 0.04, [(0.12, 9.6, 0), (0.9, 11.8, 5), (1.7, 13.8, -4), (2.3, 15.6, 3), (2.6, 16.8, 0)], False),
    (110, 0.16, 0.035, [(0.05, 7.0, 0), (0.30, 11.0, 0), (0.40, 15.0, 90), (0.50, 18.6, 150), (0.40, 21.0, 200)], False),
]

# couronne étroite : portée horizontale réduite pour tenir crownRadiusM (photos : ~6 m)
_K = 0.82
PRIMARIES = [(a, r0, r1, [(round(d * _K, 2), z, w) for d, z, w in pts], c) for a, r0, r1, pts, c in PRIMARIES]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(3.1, 235, 8.0, 0.8), (2.5, 150, 10.8, 0.7)]

PARAMS = {
    "seed": 27, "primaries": PRIMARIES, "holes": HOLES, "clumps": 170, "moss_tufts": 0, "trunk_radius": 0.35,
    "trunk_straight": (0.34, 0.26, 3.4), "trunk_noise": 0.10,
    "sinuate": (0.16, 0.18), "fork_elev": (38, 62), "limb_zcap": 21.5,
    "dome": {"rx": 4.6, "ry": 4.4, "z0": 9.4, "rz_up": 12.4, "rz_down": 6.6, "zmax": 22.0, "rmax": 5.0,
             "floor": (3.8, 1.6, 2.4, 6.0, 0.8), "clump_r": (0.85, 1.2), "tip_r": (0.8, 1.05)},
    "crown_centre": 11.5, "crown_radii": (5.6, 5.4, 7.8),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(44, 84, 34), s(60, 106, 42), s(78, 126, 50), s(110, 152, 62)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(110, 144, 84), s(128, 160, 98), s(146, 176, 112)],
        "twig": s(88, 70, 56),
        "rib_top": s(150, 176, 96), "rib_under": s(176, 196, 130),
        "leaf_length": (50, 76), "leaf_aspect": (0.50, 0.64), "leaf_shape": (2.0, 0.0),
        "under_share": (0.08, 0.14, 0.2, 0.58),
        "bark_cells": ((6, 3), (9, 20)),
        "bark_colors": ((34, 30, 27), (56, 50, 45), (82, 75, 67), (108, 100, 90), (134, 126, 114)),
        "bark_warm": (0.02, 0.01, -0.01), "bark_lichen": (0.50, 0.52, 0.46),
    },
    "budgets": (14000, 4000, 900),
    "variants": [
        {},
        {"mirror": True, "radius": 0.94, "height": 1.04},
        {"rotate": 95.0, "radius": 1.05, "height": 0.95, "drop": (6,)},
    ],
}
PREVIEW = {"dist": 48.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials, state="leaf"):
    return H.build_variant(PARAMS, variant, materials, state)
