"""Sabal palmetto : palmier de rue à tronc court, données seules ; géométrie et textures dans hd_palm.py.

Morphologie (photos : C:\Projets\RacingGame-ressources\references\arbres\sabal) :
- Port : couronne ronde et dense de palmes dressées au centre et arquées en bas, bordée d'une jupe de palmes mortes pendantes.
- Tronc : gris clair, droit, peu évasé à la base, un léger fléchissement ; rayon ~21 cm, presque cylindrique.
- Charpente : palmes costapalmées sur pétioles raides et longs, limbe en éventail à segments rigides, longs, parfois repliés.
- Feuille : vert glauque olivâtre, segments étroits en lanières (peu de filaments), plis marqués, pointes pendantes.
- Écorce : gris clair, bases de gaine en bourrelets horizontaux serrés et croisés, fissures sombres entre les plaques.
"""
import hd_palm as H

PARAMS = {
    "seed": 5, "budgets": (9000, 700, 200),
    "trunk_h": (6.0, 6.6), "trunk_r": 0.21, "taper": 0.92, "bow": (0.2, 0.6), "petiole_r": 0.026,
    "nfronds": 22, "elev": (70, -8), "L": (1.2, 1.7), "sag": (0.15, 0.45), "droop": (0.20, 0.70), "drop": 0.7,
    "skirt": (9, 2.0), "crown_rh": 3.0, "crown_rv": 2.2,
    "theta": 88.0, "blade_r": (1.6, 1.95), "wedge_tex": 34, "flare": 0.25,
    "bark_tex": {"cells": (14, 44), "plate": (182, 174, 158), "gap": (84, 72, 58), "stretch": 0.8},
    "green": ((150, 166, 108), (72, 104, 58), (112, 140, 86)), "green2": ((150, 166, 112), (66, 100, 66), (116, 142, 98)),
    "dry": ((168, 148, 106), (130, 106, 70), (160, 134, 92)),
    "top_tint": (0.88, 0.80, 0.68),
    "variants": [
        {},
        {"trunk_h": (6.4, 6.9), "bow": (0.5, 0.9), "nfronds": 20, "rotate": 83.0, "skirt": (5, 1.7), "droop": (0.3, 0.85)},
        {"trunk_h": (5.6, 6.1), "bow": (0.1, 0.4), "nfronds": 23, "rotate": 211.0, "skirt": (10, 2.2), "droop": (0.1, 0.5)},
    ],
}
PREVIEW = {"dist": 15.0, "look": 0.45}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
