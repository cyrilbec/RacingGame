"""Public et commissaires : objets `person_*` (8 : debout, bras levés, assis, commissaire, deux teintes chacun).
Trois niveaux de détail, une texture-palette par objet (peau, haut, pantalon, chaussures et cheveux), aucune animation squelettique.
Le léger balancement se fait au shader côté client (TracksideSway) ; les teintes d'instance varient les vêtements.

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/people.py -- \
        --out content/trackside [--preview captures]

Réutilise la chaîne d'`ambiance.py` (export, assets.json, SOURCES.md, planches) ; à lancer après `build.py`, `hotel.py` et `ambiance.py`.
Repère GLB : Y haut, +Z vers l'avant du personnage, mètres, origine au sol (assis : le bassin à 0,45 m, sans siège).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import numpy as np  # noqa: E402

import ambiance as A  # noqa: E402
import build as B  # noqa: E402
import common as C  # noqa: E402

BAND = {"skin": 0, "top": 1, "pants": 2, "dark": 3}


class PGeo(A.AGeo):
    """Chaque face prend la couleur de la bande `cur` de la palette (UV constants au centre de la bande)."""

    def face(self, idx, uvs=None):
        u = 0.125 + 0.25 * self.cur
        super().face(idx, [(u, 0.5)] * len(idx))

    def limb(self, a, b, r0, r1, sides, squash=1.0, cap=True):
        """Tronc de cône d'axe a-b, rayon r0 en a et r1 en b ; section écrasée de `squash` selon la profondeur."""
        d = np.array(b, float) - np.array(a, float)
        ln = float(np.linalg.norm(d))
        d = d / ln
        ref = np.array((0.0, 0.0, 1.0)) if abs(d[2]) < 0.9 else np.array((1.0, 0.0, 0.0))
        u = np.cross(d, ref)
        u /= np.linalg.norm(u)
        v = np.cross(d, u)
        rings = []
        for p, r in ((a, r0), (b, r1)):
            rings.append([self.vert(np.array(p) + r * (math.cos(2 * math.pi * s / sides) * u + squash * math.sin(2 * math.pi * s / sides) * v))
                          for s in range(sides)])
        for s in range(sides):
            s2 = (s + 1) % sides
            self.face([rings[0][s], rings[0][s2], rings[1][s2], rings[1][s]])
        if cap:
            for ring, flip in ((rings[1], False), (rings[0], True)):
                c = self.vert(np.array(b if not flip else a))
                for s in range(sides):
                    s2 = (s + 1) % sides
                    self.face([c, ring[s2], ring[s]] if not flip else [c, ring[s], ring[s2]])

    def ball(self, c, r, sides, rings, phi0=0.0, phi1=math.pi, squash=1.0):
        """Sphère (ou calotte entre les angles phi0 et phi1 depuis le haut)."""
        rows = []
        for k in range(rings + 1):
            phi = phi0 + (phi1 - phi0) * k / rings
            y, rr = math.cos(phi) * r * squash, math.sin(phi) * r
            if rr < 1e-6:
                rows.append([self.vert((c[0], c[1] + y, c[2]))])
            else:
                rows.append([self.vert((c[0] + rr * math.cos(2 * math.pi * s / sides), c[1] + y, c[2] + rr * math.sin(2 * math.pi * s / sides)))
                             for s in range(sides)])
        for k in range(rings):
            lo, hi = rows[k], rows[k + 1]
            for s in range(sides):
                s2 = (s + 1) % sides
                if len(lo) == 1:
                    self.face([lo[0], hi[s2], hi[s]])
                elif len(hi) == 1:
                    self.face([lo[s], lo[s2], hi[0]])
                else:
                    self.face([lo[s], lo[s2], hi[s2], hi[s]])


def build_person(lod, pose):
    g = PGeo()
    sides, ring_n = (8, 4) if lod == 0 else (5, 2)
    sit = pose == "sit"
    hip_y = 0.45 if sit else 0.93
    sh_y = 1.0 if sit else 1.47
    head_y = sh_y + 0.2
    if lod == 2:  # imposteur : 4 volumes, 60 triangles au plus
        g.cur = BAND["pants"]
        if sit:
            g.box((0, 0.25, 0.2), (0.3, 0.2, 0.7))
        else:
            g.box((0, 0.46, 0), (0.28, 0.92, 0.22))
        g.cur = BAND["top"]
        g.box((0, (hip_y + sh_y) / 2, 0), (0.42, sh_y - hip_y + 0.05, 0.24))
        if pose == "cheer":
            for sx in (-1, 1):
                g.box((sx * 0.3, sh_y + 0.28, 0), (0.1, 0.5, 0.1))
        g.cur = BAND["skin"]
        g.box((0, head_y + 0.05, 0), (0.2, 0.24, 0.22))
        return g
    # jambes et pieds
    g.cur = BAND["pants"]
    for sx in (-0.1, 0.1):
        if sit:
            g.limb((sx, hip_y, 0), (sx, hip_y + 0.02, 0.42), 0.085, 0.065, sides)
            g.limb((sx, hip_y + 0.02, 0.42), (sx, 0.1, 0.44), 0.065, 0.05, sides)
        else:
            g.limb((sx, hip_y, 0), (sx, 0.09, 0.0), 0.085, 0.05, sides)
    g.cur = BAND["dark"]
    for sx in (-0.1, 0.1):
        g.box((sx, 0.045, 0.43 if sit else 0.05), (0.1, 0.09, 0.26))
    # torse
    g.cur = BAND["top"]
    g.limb((0, hip_y, 0), (0, sh_y - 0.04, 0), 0.165, 0.2, sides, squash=0.7)
    # bras
    for sx in (-1, 1):
        shoulder = (sx * 0.21, sh_y - 0.05, 0)
        if pose == "cheer":
            elbow, hand = (sx * 0.34, sh_y + 0.12, 0.04), (sx * 0.42, sh_y + 0.42, 0.06)
        elif pose == "sit":
            elbow, hand = (sx * 0.25, hip_y + 0.25, 0.12), (sx * 0.2, hip_y + 0.12, 0.38)
        elif pose == "marshal" and sx > 0:
            elbow, hand = (sx * 0.3, sh_y - 0.25, 0.1), (sx * 0.36, sh_y + 0.02, 0.4)
        else:
            elbow, hand = (sx * 0.27, sh_y - 0.27, 0.0), (sx * 0.27, sh_y - 0.55, 0.05)
        g.cur = BAND["top"]
        g.limb(shoulder, elbow, 0.05, 0.042, sides)
        g.cur = BAND["skin"]
        g.limb(elbow, hand, 0.042, 0.035, sides)
        if pose == "marshal" and sx > 0 and lod == 0:  # drapeau
            g.cur = BAND["top"]
            g.box((hand[0], hand[1] + 0.2, hand[2] + 0.15), (0.015, 0.3, 0.3))
    # cou, tête, cheveux
    g.cur = BAND["skin"]
    g.limb((0, sh_y - 0.04, 0), (0, head_y - 0.06, 0.01), 0.045, 0.04, sides, cap=False)
    g.ball((0, head_y + 0.03, 0.01), 0.105, sides, ring_n + 1, squash=1.15)
    g.cur = BAND["dark"]
    g.ball((0, head_y + 0.045, -0.005), 0.112, sides, max(ring_n - 1, 1), 0.0, math.radians(75 if lod == 0 else 70), squash=1.15)
    return g


PALETTES = {  # peau, haut, pantalon, sombre (couleurs linéaires)
    "stand_a": ((0.6, 0.38, 0.28), (0.55, 0.05, 0.04), (0.05, 0.07, 0.14), (0.02, 0.015, 0.012)),
    "stand_b": ((0.38, 0.22, 0.14), (0.04, 0.12, 0.45), (0.2, 0.17, 0.12), (0.04, 0.025, 0.015)),
    "cheer_a": ((0.62, 0.42, 0.32), (0.8, 0.5, 0.03), (0.06, 0.06, 0.07), (0.015, 0.012, 0.01)),
    "cheer_b": ((0.2, 0.11, 0.07), (0.7, 0.7, 0.68), (0.07, 0.1, 0.2), (0.01, 0.01, 0.01)),
    "sit_a": ((0.55, 0.35, 0.25), (0.05, 0.3, 0.15), (0.12, 0.12, 0.14), (0.1, 0.06, 0.03)),
    "sit_b": ((0.65, 0.45, 0.35), (0.45, 0.15, 0.3), (0.18, 0.2, 0.3), (0.3, 0.2, 0.08)),
    "marshal_a": ((0.58, 0.36, 0.26), (0.85, 0.22, 0.02), (0.7, 0.7, 0.68), (0.03, 0.03, 0.03)),
    "marshal_b": ((0.4, 0.24, 0.16), (0.72, 0.72, 0.7), (0.85, 0.22, 0.02), (0.03, 0.03, 0.03)),
}
POSE_OF = {k: k.split("_")[0] for k in PALETTES}
ORDER = ["person_" + k for k in PALETTES]
A.ORDER = ORDER
A.ASSETS = {}
A.MAT_ORDER = {}
for _k in PALETTES:
    _name = "person_" + _k
    A.ASSETS[_name] = dict(build=(lambda lod, _p=POSE_OF[_k]: build_person(lod, _p)), budget=(2500, 600, 60), lod=[45, 130],
                           mats={"body": dict(kind="atlas", colors=PALETTES[_k])})
    A.MAT_ORDER[_name] = ["body"]

_textures = A.textures


def atlas_textures(spec, seed, size):
    """Palette 64 x 64 : quatre bandes verticales de 16 px (peau, haut, pantalon, sombre), léger grain de tissu."""
    rng = np.random.default_rng(seed)
    h = w = 64
    cols = np.array(spec["colors"], float)
    band = np.minimum(np.arange(w) // 16, 3)
    lin = cols[band][None, :, :] * np.ones((h, 1, 1))
    lin = lin * (1.0 + 0.03 * rng.standard_normal((h, w, 1)))
    return B._rgba(np.clip(lin, 0, 1)), B._normal(np.full((h, w), 0.5), 1.0), B._gray(np.full((h, w), 0.8))


def textures(spec, seed, size):
    return atlas_textures(spec, seed, size) if spec["kind"] == "atlas" else _textures(spec, seed, size)


A.textures = textures

_render = A.render_planches


def render_planches(objs_by_asset, geos, outdir):
    _render(objs_by_asset, geos, outdir)
    for old, new in (("ambiance-lod0.png", "people-lod0.png"), ("ambiance-lod12.png", "people-lod12.png")):
        src, dst = os.path.join(outdir, old), os.path.join(outdir, new)
        if os.path.exists(dst):
            os.remove(dst)
        os.replace(src, dst)


A.render_planches = render_planches

if __name__ == "__main__":
    A.main()
    # SOURCES.md : le générateur de ces lignes est people.py
    out = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
    path = os.path.join(out, "SOURCES.md")
    with open(path, encoding="utf-8") as f:
        lines = f.read().splitlines()
    lines = [ln.replace("ambiance.py", "people.py") if ln.startswith("| person_") else ln for ln in lines]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
