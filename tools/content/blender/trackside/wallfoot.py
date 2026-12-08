"""Petits objets au pied des murs : gravillons, boulettes de gomme, détritus, touffe d'herbe (`wf_gravel`, `wf_rubber`, `wf_litter`, `wf_tuft`).

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/wallfoot.py -- \
        --out content/trackside [--preview captures]

Mêmes conventions qu'ambiance.py (trois niveaux, matériaux `<objet>_<nom>`, couleurs unies par matériau). Grand axe le long de X, base
à la hauteur 0. LOD1 : moitié moins d'éléments ; LOD2 : un seul triangle sous le sol. Tirages à graine fixe. Aucune ressource externe.
"""
import math
import os
import random
import sys
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import ambiance as A  # noqa: E402  (AGeo, textures, matériaux, programme)

LOD_METERS = [25, 60]


def rng_for(name):
    return random.Random(zlib.crc32(name.encode()))


def pyramid(g, c, rx, rz, h, sides, rot, apex_dx=0.0):
    """Caillou : pyramide à base au sol (sides faces latérales, sans dessous)."""
    ring = [g.vert((c[0] + rx * math.cos(rot + 2 * math.pi * k / sides), 0.0, c[1] + rz * math.sin(rot + 2 * math.pi * k / sides)))
            for k in range(sides)]
    top = g.vert((c[0] + apex_dx, h, c[1]))
    for k in range(sides):
        g.face([ring[k], top, ring[(k + 1) % sides]])


def scatter(rng, n, length, width, margin):
    return [((rng.uniform(-0.5, 0.5)) * (length - 2 * margin), rng.uniform(-0.5, 0.5) * (width - 2 * margin)) for _ in range(n)]


def hidden(g):
    g.poly([(-0.05, -0.05, -0.05), (0.05, -0.05, -0.05), (0.0, -0.05, 0.05)])
    return g


def build_gravel(lod):
    g = A.AGeo()
    if lod == 2:
        return hidden(g)
    rng = rng_for("wf_gravel")
    n = 52 if lod == 0 else 26
    for cx, cz in scatter(rng, n, 0.6, 0.18, 0.02):
        r = rng.uniform(0.005, 0.015)
        pyramid(g, (cx, cz), r * rng.uniform(0.9, 1.4), r, r * rng.uniform(0.8, 1.2), 5, rng.uniform(0, 6.28), rng.uniform(-0.3, 0.3) * r)
    return g


def build_rubber(lod):
    g = A.AGeo()
    if lod == 2:
        return hidden(g)
    rng = rng_for("wf_rubber")
    n = 22 if lod == 0 else 11
    for cx, cz in scatter(rng, n, 0.5, 0.15, 0.025):
        r = rng.uniform(0.01, 0.02)
        pyramid(g, (cx, cz), r * rng.uniform(0.9, 1.5), r, r * rng.uniform(0.7, 1.1), 5, rng.uniform(0, 6.28))
    return g


def build_litter(lod):
    g = A.AGeo()
    if lod == 2:
        return hidden(g)
    rng = rng_for("wf_litter")
    n = 5 if lod == 0 else 3
    for i, (cx, cz) in enumerate(scatter(rng, n, 0.5, 0.2, 0.05)):
        g.cur = i % 2        # papier, plastique
        w, d = rng.uniform(0.04, 0.10), rng.uniform(0.04, 0.08)
        a = rng.uniform(0, math.pi)
        ca, sa = math.cos(a), math.sin(a)

        def p(x, y, z):
            return (cx + x * ca - z * sa, y, cz + x * sa + z * ca)
        fold = rng.uniform(0.01, 0.025)        # pliure : deux moitiés relevées
        g.poly([p(-w / 2, 0.0, -d / 2), p(0.0, fold, -d / 2), p(0.0, fold, d / 2), p(-w / 2, 0.0, d / 2)])
        g.poly([p(0.0, fold, -d / 2), p(w / 2, 0.003, -d / 2), p(w / 2, 0.003, d / 2), p(0.0, fold, d / 2)])
    return g


def build_tuft(lod):
    g = A.AGeo()
    if lod == 2:
        return hidden(g)
    rng = rng_for("wf_tuft")
    n = 26 if lod == 0 else 13
    for _ in range(n):
        cx, cz = rng.uniform(-0.1, 0.1), rng.uniform(-0.025, 0.025)
        h = rng.uniform(0.05, 0.12)
        a = rng.uniform(0, 2 * math.pi)
        lean = rng.uniform(0.2, 0.8) * h
        dx, dz = math.cos(a), math.sin(a)
        w = rng.uniform(0.004, 0.007)
        b0 = g.vert((cx - w * dz, 0.0, cz + w * dx))
        b1 = g.vert((cx + w * dz, 0.0, cz - w * dx))
        t = g.vert((cx + lean * dx, h, cz + lean * dz))
        g.face([b0, b1, t])
        g.face([b1, b0, t])         # envers (brin visible des deux côtés)
    return g


ORDER = ["wf_gravel", "wf_rubber", "wf_litter", "wf_tuft"]
A.ORDER = ORDER
A.ASSETS = {
    "wf_gravel": dict(build=build_gravel, budget=(300, 150, 1), lod=LOD_METERS, mats={"stone": dict(kind="paint", color=(0.30, 0.27, 0.22), rough=0.9)}),
    "wf_rubber": dict(build=build_rubber, budget=(250, 125, 1), lod=LOD_METERS, mats={"rubber": dict(kind="paint", color=(0.012, 0.012, 0.013), rough=0.85)}),
    "wf_litter": dict(build=build_litter, budget=(120, 60, 1), lod=LOD_METERS,
                      mats={"paper": dict(kind="paint", color=(0.55, 0.53, 0.47), rough=0.8), "plastic": dict(kind="paint", color=(0.10, 0.22, 0.38), rough=0.4)}),
    "wf_tuft": dict(build=build_tuft, budget=(200, 100, 1), lod=LOD_METERS, mats={"grass": dict(kind="paint", color=(0.10, 0.13, 0.04), rough=0.9)}),
}
A.MAT_ORDER = {name: list(A.ASSETS[name]["mats"]) for name in ORDER}


def render_planches(objs_by_asset, geos, outdir):
    _render(objs_by_asset, geos, outdir)
    for old, new in (("ambiance-lod0.png", "wallfoot-lod0.png"), ("ambiance-lod12.png", "wallfoot-lod12.png")):
        os.replace(os.path.join(outdir, old), os.path.join(outdir, new))


_render, A.render_planches = A.render_planches, render_planches

if __name__ == "__main__":
    A.main()
    out = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
    path = os.path.join(out, "SOURCES.md")
    with open(path, encoding="utf-8") as f:
        lines = f.read().splitlines()
    lines = [ln.replace("ambiance.py", "wallfoot.py").replace(", chiffres dessinés", "") if ln.startswith(tuple(f"| {n}/" for n in ORDER)) else ln for ln in lines]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
