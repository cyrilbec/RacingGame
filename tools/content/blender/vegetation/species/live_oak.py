"""Chêne de Virginie : tronc court et massif à contreforts, charpentières sinueuses dont trois rampantes
qui frôlent le sol, dôme large à trouées, mousse espagnole. Données seules : voir hd_tree.py."""
import hd_tree as H

# (azimut, rayon à la base, rayon en bout, points (distance à l'axe, hauteur, dérive d'azimut), rampante)
PRIMARIES = [
    (186, 0.52, 0.085, [(0.15, 1.35, 0), (2.4, 2.15, 6), (4.4, 2.05, -3), (6.4, 1.25, -9), (8.1, 0.68, -2),
                        (9.5, 0.78, 7), (10.4, 1.65, 3), (11.0, 3.0, -4)], True),
    (338, 0.46, 0.08, [(0.2, 1.55, 0), (2.6, 2.75, -9), (4.9, 2.55, -2), (6.8, 1.55, 8), (8.5, 0.92, 5),
                       (9.9, 1.6, -5), (10.6, 3.1, -9)], True),
    (92, 0.40, 0.075, [(0.2, 1.30, 0), (2.8, 1.75, 10), (5.3, 1.05, 3), (7.3, 0.72, -8), (8.8, 1.55, -3),
                      (9.8, 3.1, 4)], True),
    (151, 0.47, 0.05, [(0.2, 1.8, 0), (1.5, 3.4, -9), (3.2, 4.1, 5), (4.6, 5.8, 10), (6.4, 6.1, -4),
                       (8.0, 7.4, -9), (9.3, 7.7, 0)], False),
    (231, 0.40, 0.045, [(0.2, 1.9, 0), (1.1, 3.7, 12), (2.5, 4.7, 2), (3.2, 6.6, -12), (4.9, 7.3, -4),
                        (5.7, 9.3, 9), (7.0, 10.2, 2)], False),
    (22, 0.49, 0.05, [(0.2, 1.8, 0), (1.9, 3.1, 8), (3.7, 4.9, -3), (5.6, 5.1, -10), (6.9, 6.7, 0),
                      (9.2, 6.9, 6)], False),
    (62, 0.38, 0.045, [(0.2, 2.0, 0), (1.0, 4.1, -14), (2.7, 5.6, -3), (3.3, 7.9, 11), (5.2, 8.9, 4),
                       (6.2, 10.9, -8)], False),
    (293, 0.34, 0.045, [(0.2, 1.75, 0), (2.1, 3.15, -12), (4.0, 3.35, 0), (6.2, 4.7, 12), (8.4, 4.45, 3),
                        (10.0, 5.6, -6)], False),
    (130, 0.55, 0.05, [(0.05, 1.7, 0), (0.55, 4.0, 0), (0.25, 5.8, 95), (1.2, 7.5, 130), (0.65, 9.5, 190),
                       (1.4, 11.0, 215), (1.1, 12.4, 255)], False),
    (262, 0.33, 0.045, [(0.2, 2.1, 0), (0.9, 4.4, 10), (2.4, 6.1, 22), (2.6, 8.4, 4), (4.1, 10.2, -12),
                        (4.0, 11.6, -2)], False),
    (345, 0.34, 0.045, [(0.2, 2.1, 0), (1.3, 4.6, 14), (1.8, 6.9, -8), (3.9, 8.1, 3), (4.4, 10.3, 20),
                        (6.0, 11.1, 12)], False),
]

# trouées franches : (distance à l'axe, azimut, hauteur, rayon)
HOLES = [(6.3, 252, 6.4, 2.0), (7.6, 203, 4.9, 1.7), (5.4, 305, 7.4, 1.75), (4.0, 215, 8.7, 1.45),
         (8.4, 18, 5.2, 1.55), (6.0, 95, 7.5, 1.8), (8.0, 285, 3.8, 1.4)]

PARAMS = {
    "seed": 7, "primaries": PRIMARIES, "holes": HOLES, "clumps": 146, "moss_tufts": 72, "trunk_radius": 1.07,
    "budgets": (15000, 5000, 1200),
    "variants": [
        {},
        {"mirror": True, "radius": 0.93, "height": 1.08},
        {"rotate": 64.0, "radius": 1.04, "height": 0.95, "drop": (2,)},  # deux rampantes seulement
    ],
}
PREVIEW = {"dist": 44.0}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
