"""Silhouettes d'immeubles lointaines de la bibliothèque : quatre variantes `tower_far_a` à `tower_far_d` (60 triangles au plus).

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/horizon.py -- \
        --out content/trackside

Mêmes conventions qu'ambiance.py. Un seul matériau par tour (`tower_far_<v>_facade`) : trame de fenêtres de 8 travées de 3 m par
8 étages de 3,5 m, répétée sur les murs ; les toits visent un montant uni de la texture. Origine au sol au centre, aucun dessous.
Les dimensions suivent les rayons d'emprise de `dressing/<circuit>_horizon.json`. Aucune marque, aucune lettre.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import numpy as np  # noqa: E402

import ambiance as A  # noqa: E402  (AGeo, matériaux, programme ; ajoute aussi le dossier vegetation au chemin)

BUDGET = (60, 60, 60)
BAYS, BAY_METERS, FLOORS, FLOOR_METERS = 8, 3.0, 8, 3.5
ROOF_UV = (0.004, 0.004)     # dans le montant uni en bas à gauche de la texture

# (centre x, centre z, largeur x, profondeur z, bas, haut)
BLOCKS = {
    "tower_far_a": [(0, 0, 32, 18, 0, 58), (-6, 0, 10, 8, 58, 62)],
    "tower_far_b": [(0, 0, 24, 24, 0, 78), (0, 0, 18, 18, 78, 92), (4, -4, 3, 3, 92, 99)],
    "tower_far_c": [(0, 0, 30, 30, 0, 45), (0, 0, 24, 24, 45, 75), (0, 0, 16, 16, 75, 105), (0, 0, 8, 8, 105, 111)],
    "tower_far_d": [(0, 0, 44, 26, 0, 28), (-12, 3, 12, 10, 28, 32), (13, -4, 8, 8, 28, 31)],
}
STYLES = {   # (mur, vitre) en linéaire
    "tower_far_a": ((0.48, 0.45, 0.40), (0.045, 0.065, 0.085)),
    "tower_far_b": ((0.30, 0.34, 0.37), (0.05, 0.095, 0.13)),
    "tower_far_c": ((0.55, 0.54, 0.52), (0.035, 0.05, 0.07)),
    "tower_far_d": ((0.40, 0.27, 0.19), (0.04, 0.05, 0.06)),
}


def block(g, cx, cz, w, d, y0, y1):
    """Pavé sans dessous (10 triangles) : murs à UV métriques, toit uni."""
    x0, x1, z0, z1 = cx - w / 2, cx + w / 2, cz - d / 2, cz + d / 2
    corners = [(x0, z1), (x1, z1), (x1, z0), (x0, z0)]
    v0, v1 = y0 / (FLOORS * FLOOR_METERS), y1 / (FLOORS * FLOOR_METERS)
    for k in range(4):
        (ax, az), (bx, bz) = corners[k], corners[(k + 1) % 4]
        u1 = max(1, round(math.hypot(bx - ax, bz - az) / BAY_METERS)) / BAYS     # travées entières
        g.poly([(ax, y0, az), (bx, y0, bz), (bx, y1, bz), (ax, y1, az)], [(0, v0), (u1, v0), (u1, v1), (0, v1)])
    g.poly([(x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0)], [ROOF_UV] * 4)


def builder(name):
    def build(lod):
        g = A.AGeo()
        for spec in BLOCKS[name]:
            block(g, *spec)
        return g
    return build


def facade_textures(wall, glass, seed, size=256):
    """Albédo, normale, rugosité : trame de fenêtres, vitres de teintes inégales."""
    rng = np.random.default_rng(seed)
    cell = size // BAYS
    xx, yy = np.meshgrid(np.arange(size), np.arange(size))
    window = ((xx % cell) >= cell * 0.16) & ((xx % cell) < cell * 0.9) & ((yy % cell) >= cell * 0.22) & ((yy % cell) < cell * 0.82)
    shade = rng.uniform(0.65, 1.5, (BAYS, BAYS))[yy // cell, xx // cell]
    lin = np.where(window[..., None], np.array(glass)[None, None, :] * shade[..., None], np.array(wall)[None, None, :])
    height = np.where(window, 0.35, 0.6)
    rough = np.where(window, 0.2, 0.75)
    return A.B._rgba(lin), A.B._normal(height, 1.0), A.B._gray(rough)


def textures(spec, seed, size):
    return facade_textures(spec["color"], spec["glass"], seed)


ORDER = list(BLOCKS)
A.ORDER = ORDER
A.ASSETS = {name: dict(build=builder(name), budget=BUDGET, lod=[1, 2],     # toujours le dernier niveau : sans ombre portée
                       mats={"facade": dict(kind="facade", color=STYLES[name][0], glass=STYLES[name][1])})
            for name in ORDER}
A.MAT_ORDER = {name: ["facade"] for name in ORDER}
A.textures = textures

if __name__ == "__main__":
    A.main()
    # SOURCES.md : le générateur de ces lignes est horizon.py
    out = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
    path = os.path.join(out, "SOURCES.md")
    with open(path, encoding="utf-8") as f:
        lines = f.read().splitlines()
    lines = [ln.replace("ambiance.py", "horizon.py").replace(", chiffres dessinés", "") if ln.startswith(tuple(f"| {n}/" for n in ORDER)) else ln for ln in lines]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
