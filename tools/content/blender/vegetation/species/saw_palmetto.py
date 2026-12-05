"""Palmier nain (Serenoa repens, saw palmetto) : touffe basse de sous-bois, données seules ; géométrie dans hd_palm.py.

Morphologie (photos : C:\Projets\RacingGame-ressources\references\sebring\vegetation) :
- Port : touffe ronde de 1,5 à 2 m, palmes arquées à partir du sol, jamais de fût dégagé.
- Tronc : souche rampante brune, courte (50 cm) et peu visible, cachée par les bases de pétioles.
- Charpente : palmes costapalmées sur pétioles raides et fins, dressées au centre, étalées et retombantes autour.
- Feuille : éventail de 0,9 à 1,2 m, segments rigides en lanières, vert glauque bleuté, pointes fendues.
- Écorce : brun foncé, bases de gaine serrées, quelques palmes mortes brunes pendantes à la base.
"""
import hd_palm as H

PARAMS = {
    "seed": 6, "budgets": (6500, 650, 200),
    "trunk_h": (0.30, 0.40), "trunk_r": 0.07, "taper": 0.85, "bow": (0.05, 0.25), "petiole_r": 0.02,
    "nfronds": 26, "elev": (78, 22), "L": (0.7, 1.05), "sag": (0.06, 0.22), "droop": (0.08, 0.35), "drop": 0.15,
    "skirt": (3, 0.7), "crown_rh": 1.3, "crown_rv": 0.9, "crown_below": 0.2,
    "theta": 90.0, "blade_r": (0.62, 0.80), "wedge_tex": 26, "flare": 0.2,
    "bark_tex": {"cells": (12, 10), "plate": (122, 100, 76), "gap": (52, 42, 32), "stretch": 0.9},
    "green": ((118, 148, 100), (58, 98, 62), (96, 136, 88)), "green2": ((122, 150, 106), (54, 94, 66), (100, 138, 96)),
    "dry": ((150, 126, 88), (112, 88, 56), (140, 112, 76)),
    "petiole": ((110, 124, 78), (80, 94, 56)),
    "top_tint": (1.0, 1.0, 1.0),
    "variants": [
        {},
        {"trunk_h": (0.35, 0.45), "bow": (0.1, 0.25), "nfronds": 22, "rotate": 83.0, "skirt": (2, 0.6), "droop": (0.15, 0.5)},
        {"trunk_h": (0.25, 0.35), "bow": (0.0, 0.1), "nfronds": 28, "rotate": 211.0, "skirt": (4, 0.8), "droop": (0.05, 0.3)},
    ],
}
PREVIEW = {"dist": 5.0, "look": 0.5}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
