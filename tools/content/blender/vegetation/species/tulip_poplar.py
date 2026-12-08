"""Tulipier de Virginie (Liriodendron tulipifera). Morphologie d'après les photos (références/arbres/tulip_poplar) :
- Port : couronne ovale haute et étroite sur un fût très élevé, dégagé sur plus de la moitié de la hauteur.
- Tronc : très droit, cylindrique, léger évasement à la base, axe central continu jusqu'au sommet.
- Charpente : branches ascendantes puis presque horizontales, courtes, étagées à partir de 11 m.
- Feuille : large, à quatre lobes, bout tronqué (en forme de tulipe), vert moyen, revers plus clair.
- Écorce : gris clair, crêtes longitudinales épaisses séparées par des sillons plus sombres, sans lichen.
Données seules : voir hd_tree.py."""
import hd_textures as T
import hd_tree as H

s = T._s

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (15, 0.20, 0.04, [(0.15, 11.5, 0), (1.5, 12.6, 5), (3.1, 13.4, -3), (4.8, 14.6, 6), (6.2, 15.6, 0)], False),
    (75, 0.19, 0.04, [(0.15, 12.2, 0), (1.4, 13.3, -5), (2.9, 14.2, 4), (4.4, 15.5, -4), (5.6, 16.6, 0)], False),
    (137, 0.20, 0.04, [(0.15, 11.8, 0), (1.6, 12.8, 6), (3.2, 13.8, -3), (5.0, 14.9, 5), (6.4, 16.0, 0)], False),
    (198, 0.19, 0.04, [(0.15, 12.6, 0), (1.3, 13.8, -6), (2.7, 14.8, 3), (4.1, 16.1, -5), (5.2, 17.0, 0)], False),
    (255, 0.20, 0.04, [(0.15, 12.0, 0), (1.5, 13.1, 5), (3.0, 14.0, -4), (4.7, 15.3, 4), (6.0, 16.3, 0)], False),
    (318, 0.19, 0.04, [(0.15, 12.4, 0), (1.4, 13.5, -5), (2.8, 14.5, 3), (4.3, 15.8, -4), (5.5, 16.8, 0)], False),
    (45, 0.16, 0.035, [(0.15, 16.5, 0), (1.2, 17.9, 6), (2.5, 19.0, -4), (3.9, 20.4, 5), (5.0, 21.4, 0)], False),
    (165, 0.16, 0.035, [(0.15, 17.0, 0), (1.1, 18.4, -6), (2.4, 19.5, 4), (3.7, 20.9, -4), (4.8, 21.9, 0)], False),
    (285, 0.16, 0.035, [(0.15, 16.8, 0), (1.2, 18.1, 5), (2.5, 19.3, -3), (3.8, 20.6, 4), (4.9, 21.6, 0)], False),
    (105, 0.15, 0.03, [(0.12, 21.0, 0), (0.9, 22.6, 5), (1.9, 23.8, -4), (3.0, 25.0, 4), (3.8, 26.0, 0)], False),
    (225, 0.15, 0.03, [(0.12, 21.6, 0), (0.8, 23.1, -5), (1.8, 24.3, 3), (2.8, 25.5, -4), (3.5, 26.4, 0)], False),
    (345, 0.15, 0.03, [(0.12, 21.3, 0), (0.9, 22.8, 4), (1.9, 24.0, -3), (2.9, 25.2, 4), (3.6, 26.2, 0)], False),
    (110, 0.18, 0.03, [(0.05, 12.0, 0), (0.20, 17.0, 0), (0.25, 22.0, 90), (0.40, 26.0, 130), (0.30, 28.0, 190)], False),
]

# trouées : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(4.0, 240, 14.5, 0.9), (3.2, 130, 19.5, 0.8), (2.4, 20, 23.5, 0.7)]

PARAMS = {
    "seed": 23, "primaries": PRIMARIES, "holes": HOLES, "clumps": 150, "moss_tufts": 0, "trunk_radius": 0.45,
    "trunk_straight": (0.46, 0.20, 12.0), "trunk_noise": 0.06,
    "sinuate": (0.10, 0.12), "fork_elev": (15, 45), "limb_zcap": 28.0,
    "dome": {"rx": 5.6, "ry": 5.4, "z0": 19.0, "rz_up": 9.0, "rz_down": 8.0, "zmax": 28.0, "rmax": 6.8,
             "floor": (4.0, 1.2, 12.0, 6.8, 0.7), "clump_r": (0.9, 1.3), "tip_r": (0.85, 1.1)},
    "crown_centre": 19.0, "crown_radii": (7.0, 6.8, 9.5),
    "lichen": (0.0, 0.0, 0.0),
    "textures": {
        "top": [s(44, 88, 34), s(58, 108, 42), s(74, 128, 50), s(96, 150, 62)],
        "top_w": [0.26, 0.38, 0.26, 0.10],
        "under": [s(100, 140, 80), s(116, 156, 94), s(132, 170, 108)],
        "twig": s(96, 80, 62),
        "rib_top": s(130, 160, 90), "rib_under": s(160, 186, 130),
        "leaf_length": (60, 90), "leaf_aspect": (0.42, 0.54), "leaf_shape": (1.6, 0.10),
        "under_share": (0.08, 0.14, 0.20, 0.58),
        "bark_cells": ((9, 3), (12, 22)),
        "bark_colors": ((58, 54, 48), (86, 82, 74), (116, 112, 104), (144, 140, 132), (168, 164, 156)),
        "bark_warm": (0.01, 0.0, -0.005), "bark_lichen": (0.7, 0.72, 0.66),
    },
    "budgets": (15000, 4500, 950),
    "variants": [
        {"radius": 0.95},
        {"mirror": True, "radius": 0.92, "height": 1.04},
        {"rotate": 66.0, "radius": 0.98, "height": 0.95, "drop": (4, 9)},
    ],
}
PREVIEW = {"dist": 60.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials, state="leaf"):
    return H.build_variant(PARAMS, variant, materials, state)
