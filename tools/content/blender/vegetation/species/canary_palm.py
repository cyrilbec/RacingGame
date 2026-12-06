"""Phoenix canariensis : palmier des Canaries, données seules ; géométrie et textures dans hd_palm.py.

Morphologie (photos : C:\Projets\RacingGame-ressources\references\arbres\canary_palm) :
- Port : stipe court et massif surmonté d'une couronne très dense, arrondie et large, de 40 à 60 palmes arquées.
- Tronc : épais en « ananas », base élargie, renflé sous la couronne, brun-gris ; jupe de palmes sèches absente (taillée).
- Charpente : palmes pennées arquées, pétioles courts et épais, jeunes dressées au centre, vieilles retombantes.
- Feuille : limbe pennée assimilé à un éventail étroit (foliole fines serrées, pointes fendues), vert franc.
- Écorce : cicatrices de gaines en losanges serrés et réguliers, gris-brun, plus sombre vers la base.
"""
import hd_palm as H

PARAMS = {
    "seed": 8, "budgets": (10000, 1100, 300),
    "trunk_h": (8.8, 9.6), "trunk_r": 0.38, "taper": 0.95, "bow": (0.1, 0.4), "petiole_r": 0.05,
    "flare": 0.22, "swell": 0.10,
    "theta": 34.0, "blade_r": (2.3, 2.9), "wedge_tex": 44, "pleat": 0.05, "tent": 0.10, "crown_below": 1.0,
    "nfronds": 40, "elev": (78, -30), "L": (1.5, 2.1), "sag": (0.15, 0.55), "droop": (0.15, 0.55), "drop": 1.1,
    "skirt": (0, 0.0), "crown_rh": 4.2, "crown_rv": 2.6,
    "bark_tex": {"cells": (30, 52), "plate": (150, 134, 112), "gap": (66, 56, 46), "stretch": 1.2},
    "green": ((150, 170, 100), (70, 118, 44), (110, 150, 70)), "green2": ((150, 170, 100), (62, 108, 48), (104, 146, 74)),
    "petiole": ((120, 130, 70), (90, 100, 50)),
    "top_tint": (0.92, 0.84, 0.70),
    "variants": [
        {},
        {"trunk_h": (8.2, 8.8), "nfronds": 36, "rotate": 71.0, "droop": (0.25, 0.70)},
        {"trunk_h": (9.6, 10.2), "nfronds": 44, "rotate": 203.0, "bow": (0.4, 0.8), "droop": (0.05, 0.40)},
    ],
}
PREVIEW = {"dist": 22.0, "look": 0.5}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
