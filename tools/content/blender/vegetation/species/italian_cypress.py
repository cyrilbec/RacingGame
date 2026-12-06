"""Cyprès d'Italie (Cupressus sempervirens 'Stricta'). Morphologie d'après les photos de références/arbres/italian_cypress :
- Port : flèche étroite et sombre, haute de 20 m pour 3 m de large, renflée au tiers inférieur, pointe effilée.
- Tronc : droit, brun fibreux, caché par le feuillage dès 1 m.
- Charpente : rameaux courts et dressés (5-12°) serrés autour d'un axe central jusqu'à la cime.
- Feuille : écailles minuscules en rameaux denses, vert très foncé, presque noir à l'ombre.
- Écorce : brun-gris fibreuse, fines côtes verticales torsadées.
Données seules : voir hd_tree.py ; conifère sur le modèle de slash_pine (écailles en cartes denses)."""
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

# portée horizontale réduite pour tenir crownRadiusM (cible 1,6 m, cartes comprises)
_K = 0.17
PRIMARIES = [(a, r0, r1, [(round(d * _K, 2), round(z * 0.75, 2), w) for d, z, w in pts], c) for a, r0, r1, pts, c in PRIMARIES]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(0.6, 235, 9.0, 0.25), (0.5, 150, 13.0, 0.22), (0.45, 20, 15.5, 0.2)]

PARAMS = {
    "seed": 52, "primaries": PRIMARIES, "holes": HOLES, "clumps": 120, "moss_tufts": 0, "trunk_radius": 0.25,
    "trunk_straight": (0.27, 0.10, 2.2), "trunk_noise": 0.08,
    "sinuate": (0.04, 0.06), "fork_elev": (84, 89), "limb_zcap": 15.0, "card_scale": 0.32,
    "dome": {"rx": 0.52, "ry": 0.52, "z0": 10.9, "rz_up": 8.6, "rz_down": 8.3, "zmax": 20.0, "rmax": 0.44,
             "floor": (2.7, 0.6, 0.4, 1.0, 0.25), "clump_r": (0.32, 0.42), "tip_r": (0.3, 0.4)},
    "crown_centre": 10.9, "crown_radii": (0.9, 0.9, 8.6),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(14, 34, 20), s(20, 46, 26), s(28, 58, 32), s(40, 74, 42)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(40, 62, 40), s(52, 76, 50), s(64, 88, 60)],
        "twig": s(70, 58, 44),
        "rib_top": s(50, 80, 44), "rib_under": s(80, 104, 70),
        "leaf_length": (80, 120), "leaf_aspect": (0.04, 0.07), "leaf_shape": (1.0, 0.0),
        "under_share": (0.08, 0.14, 0.20, 0.58),
        "bark_cells": ((12, 3), (16, 16)),
        "bark_colors": ((44, 32, 26), (68, 50, 38), (92, 68, 52), (116, 88, 68), (136, 106, 84)),
        "bark_warm": (0.02, 0.01, 0.0), "bark_lichen": (0.5, 0.52, 0.44),
    },
    "budgets": (6000, 1500, 400),
    "variants": [
        {"radius": 0.85, "height": 1.0},
        {"mirror": True, "radius": 0.76, "height": 1.07, "drop": (3,)},
        {"rotate": 55.0, "radius": 1.05, "height": 0.86, "drop": (5,)},
        {"mirror": True, "rotate": 120.0, "radius": 0.68, "height": 0.98, "drop": (1, 4)},
        {"rotate": 200.0, "radius": 0.94, "height": 0.94, "drop": (2,)},
    ],
}
PREVIEW = {"dist": 48.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
