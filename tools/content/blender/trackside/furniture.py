"""Mobilier urbain de la bibliothèque : lampadaire à crosse, poteau de grillage à retour, feu tricolore, borne incendie.

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/furniture.py -- \
        --out content/trackside [--preview captures]

Mêmes conventions qu'ambiance.py (trois niveaux, textures procédurales, matériaux `<objet>_<nom>`, couleurs peintes dans les textures :
les instances ne sont pas teintées). Origine au sol au pied du mât (au bas du boîtier pour le feu). La crosse du lampadaire part vers
+X ; le retour du poteau, la face du feu et la grande sortie de la borne regardent +Z. Aucune marque, aucune lettre.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import ambiance as A  # noqa: E402  (AGeo, textures, matériaux, programme ; ajoute aussi le dossier vegetation au chemin)

BUDGET = (800, 200, 24)


def tube(g, points, radii, sides, cap=False):
    """Tube le long d'une polyligne : un anneau par point, perpendiculaire à la tangente moyenne (sommets partagés)."""
    rings = []
    for i, p in enumerate(points):
        a, b = points[max(i - 1, 0)], points[min(i + 1, len(points) - 1)]
        d = [b[k] - a[k] for k in range(3)]
        length = math.sqrt(sum(c * c for c in d))
        d = [c / length for c in d]
        ref = (0, 0, 1) if abs(d[2]) < 0.9 else (1, 0, 0)
        u = [d[1] * ref[2] - d[2] * ref[1], d[2] * ref[0] - d[0] * ref[2], d[0] * ref[1] - d[1] * ref[0]]
        n = math.sqrt(sum(c * c for c in u))
        u = [c / n for c in u]
        v = [d[1] * u[2] - d[2] * u[1], d[2] * u[0] - d[0] * u[2], d[0] * u[1] - d[1] * u[0]]
        rings.append([g.vert([p[k] + radii[i] * (math.cos(2 * math.pi * s / sides) * u[k] + math.sin(2 * math.pi * s / sides) * v[k])
                              for k in range(3)]) for s in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for s in range(sides):
            g.face([a[s], a[(s + 1) % sides], b[(s + 1) % sides], b[s]])
    if cap:
        g.face(list(rings[-1]))


def ellipsoid(g, centre, radii, segs, stacks):
    rows = []
    for j in range(1, stacks):
        t = math.pi * j / stacks - math.pi / 2
        rows.append([g.vert((centre[0] + radii[0] * math.cos(t) * math.cos(2 * math.pi * i / segs), centre[1] + radii[1] * math.sin(t),
                             centre[2] + radii[2] * math.cos(t) * math.sin(2 * math.pi * i / segs))) for i in range(segs)])
    low = g.vert((centre[0], centre[1] - radii[1], centre[2]))
    high = g.vert((centre[0], centre[1] + radii[1], centre[2]))
    for i in range(segs):
        i2 = (i + 1) % segs
        g.face([low, rows[0][i2], rows[0][i]])
        g.face([high, rows[-1][i], rows[-1][i2]])
        for a, b in zip(rows, rows[1:]):
            g.face([a[i], a[i2], b[i2], b[i]])


# ------------------------------------------------------------------ lampadaire (hauteur 10 m, portée 3 m)
def build_street_lamp(lod):
    g = A.AGeo()
    arm = [(0.0, 8.4, 0.0), (0.06, 8.85, 0.0), (0.28, 9.3, 0.0), (0.65, 9.62, 0.0), (1.2, 9.82, 0.0), (1.9, 9.9, 0.0), (2.45, 9.89, 0.0)]
    if lod == 2:
        tube(g, [(0, 0, 0), (0, 8.4, 0)], [0.10, 0.07], 3)
        tube(g, [arm[0], arm[3], arm[-1]], [0.07, 0.05, 0.04], 3)
        g.cur = 1
        for y in (9.99, 9.83):  # tête : deux faces (dessus, dessous)
            g.poly([(2.4, y, -0.16), (3.0, y, -0.16), (3.0, y, 0.16), (2.4, y, 0.16)])
        return g
    sides = 14 if lod == 0 else 6
    tube(g, [(0, 0, 0), (0, 3.0, 0), (0, 8.4, 0)], [0.095, 0.085, 0.065], sides)
    tube(g, arm if lod == 0 else arm[::2], [0.055 - 0.0025 * i for i in range(len(arm if lod == 0 else arm[::2]))], 10 if lod == 0 else 4)
    if lod == 0:
        for y, r, h in ((0.0, 0.19, 0.06), (0.06, 0.155, 0.34), (0.40, 0.12, 0.05), (8.28, 0.085, 0.16)):
            g.cylinder((0, y, 0), "y", r, h, 14, caps="top")
        for k in range(4):  # boulons d'ancrage
            a = math.pi / 4 + k * math.pi / 2
            g.cylinder((0.16 * math.cos(a), 0.06, 0.16 * math.sin(a)), "y", 0.014, 0.04, 6, caps="top")
        g.cylinder((0, 8.44, 0), "y", 0.03, 0.18, 8, caps="top", r_top=0.012)
        g.box((0.0, 0.75, 0.092), (0.09, 0.34, 0.012))  # trappe de visite
    else:
        g.cylinder((0, 0, 0), "y", 0.18, 0.42, 6, caps="top")
    ellipsoid(g, (2.70, 9.91, 0.0), (0.30, 0.09, 0.16), 14 if lod == 0 else 6, 8 if lod == 0 else 4)
    g.cur = 1
    ellipsoid(g, (2.74, 9.845, 0.0), (0.17, 0.055, 0.11), 10 if lod == 0 else 4, 5 if lod == 0 else 2)
    return g


# ------------------------------------------------------------------ poteau de grillage à retour (3,06 m, retour 0,6 m)
def build_pole(lod):
    g = A.AGeo()
    path = [(0, 0, 0), (0, 2.43, 0), (0, 2.52, 0.025), (0, 3.04, 0.58)]
    if lod == 2:
        tube(g, [path[0], path[2], path[3]], [0.04, 0.04, 0.038], 3)
        return g
    tube(g, path, [0.039] * 4, 10 if lod == 0 else 5, cap=True)
    if lod == 1:
        return g
    g.cylinder((0, 0, 0), "y", 0.043, 0.02, 10, caps="top")
    for y in (0.12, 0.85, 1.6, 2.36):  # colliers de fixation du grillage
        g.cylinder((0, y, 0), "y", 0.046, 0.022, 10, caps="top")
        g.box((0, y + 0.011, 0.05), (0.022, 0.014, 0.012))
    a, b = path[2], path[3]
    for t in (0.35, 0.92):
        p = [a[k] + (b[k] - a[k]) * t for k in range(3)]
        q = [a[k] + (b[k] - a[k]) * (t + 0.03) for k in range(3)]
        tube(g, [p, q], [0.046, 0.046], 10, cap=True)
    return g


# ------------------------------------------------------------------ feu tricolore (boîtier 1,25 m, face +Z)
def build_traffic_light(lod):
    g = A.AGeo()
    if lod == 2:
        g.box((0, 0.625, 0), (0.30, 1.25, 0.22))
        return g
    g.box((0, 0.625, 0), (0.30, 1.22, 0.20))
    if lod == 0:
        g.box((0, 1.24, 0), (0.33, 0.02, 0.23))
        g.box((0, 0.01, 0), (0.33, 0.02, 0.23))
        g.box((0, 0.625, -0.14), (0.10, 0.60, 0.08))  # patte de fixation
        for y in (0.418, 0.832):  # joints des modules
            g.box((0, y, 0), (0.31, 0.012, 0.21))
    sides = 14 if lod == 0 else 6
    for k, y in enumerate((1.04, 0.625, 0.21)):  # rouge en haut, ambre, vert
        g.cur = 1 + k
        g.cylinder((0, y, 0.10), "z", 0.125, 0.012, sides, caps="top")
        g.cur = 0
        if lod == 0:  # visière : demi-tube ouvert vers le bas
            n = 10
            inner = [(0.14 * math.cos(math.pi * (-0.15 + 1.3 * i / n)), y + 0.14 * math.sin(math.pi * (-0.15 + 1.3 * i / n))) for i in range(n + 1)]
            for (x0, y0), (x1, y1) in zip(inner, inner[1:]):
                g.poly([(x0, y0, 0.10), (x1, y1, 0.10), (x1, y1, 0.27), (x0, y0, 0.27)])
                g.poly([(x0 * 1.06, (y0 - y) * 1.06 + y, 0.27), (x1 * 1.06, (y1 - y) * 1.06 + y, 0.27),
                        (x1 * 1.06, (y1 - y) * 1.06 + y, 0.10), (x0 * 1.06, (y0 - y) * 1.06 + y, 0.10)])
        else:
            g.box((0, y + 0.14, 0.18), (0.24, 0.02, 0.16))
    return g


# ------------------------------------------------------------------ borne incendie (0,95 m)
def build_hydrant(lod):
    g = A.AGeo()
    if lod == 2:
        g.cylinder((0, 0, 0), "y", 0.13, 0.80, 4, caps="none")
        g.cone((0, 0.80, 0), "y", 0.13, 0.15, 4)
        g.box((0, 0.60, 0), (0.44, 0.12, 0.10))
        return g
    sides = 12 if lod == 0 else 7
    if lod == 0:
        profile = [(0.145, 0.0), (0.145, 0.06), (0.112, 0.065), (0.112, 0.15), (0.150, 0.155), (0.150, 0.20), (0.118, 0.215), (0.112, 0.69),
                   (0.145, 0.70), (0.145, 0.74), (0.120, 0.75), (0.108, 0.81), (0.078, 0.865), (0.035, 0.89), (0.035, 0.90), (0.001, 0.905)]
    else:
        profile = [(0.145, 0.0), (0.145, 0.19), (0.112, 0.21), (0.112, 0.70), (0.145, 0.72), (0.09, 0.84), (0.001, 0.90)]
    g.revolve(profile, [0.9 * y for _, y in profile], sides, False)
    g.cylinder((0, 0.895, 0), "y", 0.028, 0.055, 6, caps="top")  # écrou de manœuvre
    n = 10 if lod == 0 else 5
    for sx in (-1, 1):  # sorties latérales
        g.cylinder((sx * 0.09, 0.62, 0), "x", 0.062, sx * 0.10, n, caps="none")
        g.cylinder((sx * 0.19, 0.62, 0), "x", 0.074, sx * 0.03, n, caps="both")
        if lod == 0:
            g.cylinder((sx * 0.22, 0.62, 0), "x", 0.022, sx * 0.018, 6, caps="top" if sx > 0 else "both")
    g.cylinder((0, 0.47, 0.09), "z", 0.084, 0.09, n, caps="none")  # grande sortie
    g.cylinder((0, 0.47, 0.18), "z", 0.098, 0.035, n, caps="both")
    if lod == 0:
        g.cylinder((0, 0.47, 0.215), "z", 0.028, 0.022, 6, caps="top")
        for y, r in ((0.205, 0.132), (0.725, 0.130)):  # boulons des brides
            for k in range(6):
                a = 2 * math.pi * k / 6
                g.cylinder((r * math.cos(a), y - 0.005, r * math.sin(a)), "y", 0.011, 0.028, 4, caps="top")
    return g


GREY = (0.20, 0.21, 0.21)
ORDER = ["street_lamp", "pole", "traffic_light", "hydrant"]
A.ORDER = ORDER
A.ASSETS = {
    "street_lamp": dict(build=build_street_lamp, budget=BUDGET, lod=[60, 200],
                        mats={"metal": dict(kind="metal", color=GREY, rough=0.5), "lens": dict(kind="lamp", color=(0.65, 0.65, 0.6), rough=0.25)}),
    "pole": dict(build=build_pole, budget=BUDGET, lod=[30, 90], mats={"metal": dict(kind="metal", color=(0.15, 0.16, 0.17), rough=0.5)}),
    "traffic_light": dict(build=build_traffic_light, budget=BUDGET, lod=[50, 150],
                          mats={"body": dict(kind="paint", color=(0.035, 0.04, 0.035), rough=0.55),
                                "red": dict(kind="lamp", color=(0.30, 0.015, 0.01), rough=0.3),
                                "amber": dict(kind="lamp", color=(0.30, 0.15, 0.01), rough=0.3),
                                "green": dict(kind="lamp", color=(0.01, 0.20, 0.09), rough=0.3)}),
    "hydrant": dict(build=build_hydrant, budget=BUDGET, lod=[20, 60], mats={"body": dict(kind="paint", color=(0.36, 0.20, 0.07), rough=0.55)}),
}
A.MAT_ORDER = {name: list(A.ASSETS[name]["mats"]) for name in ORDER}


def render_planches(objs_by_asset, geos, outdir):
    _render(objs_by_asset, geos, outdir)
    for old, new in (("ambiance-lod0.png", "furniture-lod0.png"), ("ambiance-lod12.png", "furniture-lod12.png")):
        os.replace(os.path.join(outdir, old), os.path.join(outdir, new))


_render, A.render_planches = A.render_planches, render_planches

if __name__ == "__main__":
    A.main()
    # SOURCES.md : le générateur de ces lignes est furniture.py
    out = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
    path = os.path.join(out, "SOURCES.md")
    with open(path, encoding="utf-8") as f:
        lines = f.read().splitlines()
    lines = [ln.replace("ambiance.py", "furniture.py").replace(", chiffres dessinés", "") if ln.startswith(tuple(f"| {n}/" for n in ORDER)) else ln for ln in lines]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
