"""Peuplier d'Italie (Populus nigra 'Italica'). Morphologie d'après les photos de références/arbres/lombardy_poplar :
- Port : fuseau étroit et dressé, haut de 26 m pour 5 m de large, couronne dense presque jusqu'au sol.
- Tronc : droit, élancé, dégagé sur 2 à 3 m seulement, léger évasement à la base.
- Charpente : branches courtes (5-15°) plaquées contre l'axe, un axe central ininterrompu jusqu'à la cime.
- Feuille : triangulaire à losangique, pointue, vert moyen, revers plus pâle, tremblante.
- Écorce : gris foncé, sillons verticaux profonds et réguliers, sans mousse.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (12, 0.10, 0.03, [(0.05, 3.2, 0), (0.55, 6.5, 5), (1.10, 11.0, -4), (1.60, 15.5, 5), (1.95, 19.5, 0), (2.10, 22.5, -3)], False),
    (73, 0.10, 0.03, [(0.05, 3.6, 0), (0.60, 7.2, -5), (1.20, 12.0, 4), (1.70, 16.5, -4), (2.05, 20.5, 3), (2.20, 23.2, 0)], False),
    (134, 0.10, 0.03, [(0.05, 3.0, 0), (0.50, 6.0, 5), (1.05, 10.4, -4), (1.55, 14.8, 4), (1.90, 19.0, -3), (2.05, 22.0, 0)], False),
    (195, 0.10, 0.03, [(0.05, 3.8, 0), (0.62, 7.6, -5), (1.25, 12.6, 3), (1.75, 17.0, -4), (2.10, 21.0, 4), (2.25, 23.6, 0)], False),
    (256, 0.10, 0.03, [(0.05, 3.4, 0), (0.58, 6.9, 5), (1.15, 11.6, -3), (1.65, 16.0, 4), (2.00, 20.0, -3), (2.15, 22.8, 0)], False),
    (317, 0.10, 0.03, [(0.05, 3.1, 0), (0.54, 6.3, -4), (1.08, 10.8, 4), (1.58, 15.2, -4), (1.92, 19.2, 3), (2.08, 22.2, 0)], False),
    (100, 0.12, 0.03, [(0.02, 3.0, 0), (0.12, 9.0, 0), (0.10, 15.0, 90), (0.20, 21.0, 130), (0.12, 25.8, 190)], False),
]

# portée horizontale réduite pour tenir crownRadiusM (cible 2,5 m, cartes comprises)
_K = 0.3
PRIMARIES = [(a, r0, r1, [(round(d * _K, 2), z, w) for d, z, w in pts], c) for a, r0, r1, pts, c in PRIMARIES]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(1.1, 235, 12.0, 0.4), (0.9, 150, 17.0, 0.35), (0.8, 20, 21.0, 0.3)]

PARAMS = {
    "seed": 41, "primaries": PRIMARIES, "holes": HOLES, "clumps": 150, "moss_tufts": 0, "trunk_radius": 0.35,
    "trunk_straight": (0.37, 0.14, 3.0), "trunk_noise": 0.08,
    "sinuate": (0.04, 0.06), "fork_elev": (84, 89), "limb_zcap": 20.0, "card_scale": 0.45,
    "dome": {"rx": 1.0, "ry": 1.0, "z0": 14.5, "rz_up": 11.5, "rz_down": 11.0, "zmax": 26.5, "rmax": 0.85,
             "floor": (3.6, 0.8, 0.5, 1.4, 0.3), "clump_r": (0.45, 0.6), "tip_r": (0.4, 0.55)},
    "crown_centre": 14.5, "crown_radii": (1.4, 1.4, 11.5),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(56, 92, 38), s(70, 110, 46), s(88, 130, 56), s(110, 152, 70)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(126, 150, 98), s(144, 166, 114), s(162, 182, 132)],
        "twig": s(98, 90, 76),
        "rib_top": s(130, 156, 86), "rib_under": s(172, 186, 134),
        "leaf_length": (48, 72), "leaf_aspect": (0.70, 0.90), "leaf_shape": (1.1, 0.0),
        "under_share": (0.08, 0.14, 0.20, 0.58),
        "bark_cells": ((14, 4), (18, 18)),
        "bark_colors": ((40, 38, 34), (62, 60, 54), (88, 86, 78), (116, 113, 104), (140, 136, 124)),
        "bark_warm": (0.0, 0.0, 0.0), "bark_lichen": (0.5, 0.52, 0.44),
    },
    "budgets": (9000, 3000, 800),
    "variants": [
        {"radius": 0.85},
        {"mirror": True, "radius": 0.75, "height": 1.05, "drop": (3,)},
        {"rotate": 55.0, "radius": 1.12, "height": 0.92, "drop": (5,)},
        {"mirror": True, "rotate": 120.0, "radius": 0.78, "height": 0.98, "drop": (1, 4)},
        {"rotate": 200.0, "radius": 0.85, "height": 1.07, "drop": (2,)},
    ],
}
PREVIEW = {"dist": 60.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
