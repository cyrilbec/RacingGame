"""Washingtonia robusta : palmier haut d'allée, données seules ; géométrie et textures dans hd_palm.py.

Morphologie (photos : C:\Projets\RacingGame-ressources\references\arbres\washingtonia) :
- Port : fût très haut et droit surmonté d'une couronne dense et ronde de 25 à 30 palmes, partie haute pendante.
- Tronc : gris clair à beige, base évasée puis presque cylindrique, fin (~25 cm de rayon), léger fléchissement.
- Charpente : palmes costapalmées sur de longs pétioles raides ; les jeunes dressées au centre, les vieilles arquées.
- Feuille : éventail plissé d'environ 190 degrés, vert glauque, 40 segments à pointe fendue, filaments pendants.
- Écorce : plaques de bases de gaine en quinconce (fin quadrillage), brunissant sous la couronne ; jupe sèche brune.
"""
import hd_palm as H

PARAMS = {
    "seed": 4, "budgets": (10000, 1100, 300),
    "trunk_h": (14.6, 15.2), "trunk_r": 0.245, "taper": 0.84, "bow": (0.4, 0.9), "petiole_r": 0.032,
    "nfronds": 28, "elev": (74, -38), "L": (1.2, 1.9), "sag": (0.10, 0.50), "droop": (0.20, 0.70), "drop": 0.9,
    "skirt": (16, 1.9), "crown_rh": 3.0, "crown_rv": 2.4,
    "variants": [
        {},
        {"trunk_h": (14.0, 14.5), "bow": (0.8, 1.1), "nfronds": 25, "rotate": 71.0, "skirt": (7, 1.5), "droop": (0.25, 0.75)},
        {"trunk_h": (15.4, 15.9), "bow": (0.2, 0.5), "nfronds": 29, "rotate": 203.0, "skirt": (20, 2.1), "droop": (0.4, 1.1)},
    ],
}
PREVIEW = {"dist": 22.0, "look": 0.5}


def make_materials(species_id, species_index, out_dir):
    return H.make_materials(out_dir, PARAMS)


def build_variant(species_index, variant, materials):
    return H.build_variant(PARAMS, variant, materials)
