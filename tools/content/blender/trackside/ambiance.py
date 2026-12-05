"""Bibliothèque d'ambiance : tente, auvent, chaise, table, barbecue, mât à drapeau, panneaux de freinage, poste de commissaires,
tour d'éclairage, écran. Trois niveaux de détail chacun, textures procédurales, planches de contrôle.

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/ambiance.py -- \
        --out content/trackside [--preview captures]

Repère GLB (Y haut, +Z vers la piste, mètres), origine au sol au centre de l'objet. Matériaux nommés `<objet>_<nom>`, textures
`<objet>_<nom>_{albedo,n,r}.png` (convention de TracksideField). Le drapeau (matériau `flag_pole_flag`) reçoit un shader de vent côté
client : l'amplitude de l'ondulation suit la coordonnée u (0 au mât, 1 au bord libre). Aucune marque, aucune lettre : couleurs et chiffres.
Écrit les GLB, textures, assets.json (entrées ajoutées, lodMeters si utile) et SOURCES.md. Sortie non nulle si un budget est dépassé.
"""
import argparse
import json
import math
import os
import sys
import time
import traceback
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

import build as B  # noqa: E402  (Geo, to_blender, helpers de texture)
import common as C  # noqa: E402

DATE = "2026-12-05"


class BudgetError(Exception):
    pass


# ------------------------------------------------------------------ géométrie
class AGeo(B.Geo):
    """Geo avec un matériau par face (`cur` : indice du matériau courant)."""

    def __init__(self):
        super().__init__()
        self.mat, self.cur = [], 0

    def face(self, idx, uvs=None):
        super().face(idx, uvs)
        self.mat.append(self.cur)

    def poly(self, pts, uvs=None):
        self.face([self.vert(p) for p in pts], uvs)

    def beam(self, a, b, w, wv=None):
        """Poutre de section w x wv entre deux points (12 triangles)."""
        d = [b[i] - a[i] for i in range(3)]
        ln = math.sqrt(sum(c * c for c in d))
        d = [c / ln for c in d]
        ref = (0, 1, 0) if abs(d[1]) < 0.9 else (1, 0, 0)
        u = [d[1] * ref[2] - d[2] * ref[1], d[2] * ref[0] - d[0] * ref[2], d[0] * ref[1] - d[1] * ref[0]]
        un = math.sqrt(sum(c * c for c in u))
        u = [c / un for c in u]
        v = [d[1] * u[2] - d[2] * u[1], d[2] * u[0] - d[0] * u[2], d[0] * u[1] - d[1] * u[0]]
        wv = w if wv is None else wv
        ids = []
        for p in (a, b):
            for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                ids.append(self.vert([p[k] + su * w / 2 * u[k] + sv * wv / 2 * v[k] for k in range(3)]))
        for k in range(4):
            k2 = (k + 1) % 4
            self.face([ids[k], ids[k2], ids[k2 + 4], ids[k + 4]])
        self.face([ids[0], ids[3], ids[2], ids[1]])
        self.face([ids[4], ids[5], ids[6], ids[7]])


def mid(a, b, t=0.5):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


# ------------------------------------------------------------------ objets
def build_tent(lod):
    g = AGeo()
    h, e, a = 1.45, 2.0, 2.8
    corners = [(-h, -h), (h, -h), (h, h), (-h, h)]
    g.cur = 1
    if lod < 2:
        for cx, cz in corners:
            g.box((cx, e / 2, cz), (0.05, e, 0.05))
        for k in range(4):
            (x0, z0), (x1, z1) = corners[k], corners[(k + 1) % 4]
            g.beam((x0, e, z0), (x1, e, z1), 0.05)
    if lod == 0:
        for cx, cz in corners:
            g.beam((cx, e, cz), (0, a, 0), 0.04)
            g.box((cx, 0.01, cz), (0.15, 0.02, 0.15))
            g.box((cx, 1.0, cz), (0.07, 0.12, 0.07))
    g.cur = 0
    for k in range(4):
        (x0, z0), (x1, z1) = corners[k], corners[(k + 1) % 4]
        g.poly([(x0, e, z0), (x1, e, z1), (0, a, 0)])
    if lod == 2:
        for k in range(4):
            (x0, z0), (x1, z1) = corners[k], corners[(k + 1) % 4]
            g.poly([(x0, e, z0), (x0, 0, z0), (x1, 0, z1), (x1, e, z1)])
        return g
    segs = 3 if lod == 0 else 1
    for k in range(4):
        (x0, z0), (x1, z1) = corners[k], corners[(k + 1) % 4]
        for s in range(segs):
            p = mid((x0, 0, z0), (x1, 0, z1), s / segs)
            q = mid((x0, 0, z0), (x1, 0, z1), (s + 1) / segs)
            g.poly([(p[0], e, p[2]), (p[0], e - 0.2, p[2]), (q[0], e - 0.2, q[2]), (q[0], e, q[2])])
    if lod == 0:
        for k in (0, 3):  # parois arrière et gauche
            (x0, z0), (x1, z1) = corners[k], corners[(k + 1) % 4]
            g.poly([(x0, e - 0.2, z0), (x0, 0.05, z0), (x1, 0.05, z1), (x1, e - 0.2, z1)])
    return g


def build_canopy(lod):
    g = AGeo()
    hx, hz, e, r = 3.0, 1.5, 2.3, 3.0
    xs = (-2.9, 0.0, 2.9)
    g.cur = 1
    if lod < 2:
        for x in xs:
            for z in (-1.4, 1.4):
                g.box((x, e / 2, z), (0.06, e, 0.06))
        for z in (-hz, hz):
            g.beam((-hx, e, z), (hx, e, z), 0.06)
        g.beam((-hx, r, 0), (hx, r, 0), 0.06)
    if lod == 0:
        for x in xs:
            g.beam((x, e, -hz), (x, r, 0), 0.05)
            g.beam((x, r, 0), (x, e, hz), 0.05)
            for z in (-1.4, 1.4):
                g.box((x, 0.01, z), (0.2, 0.02, 0.2))
    g.cur = 0
    g.poly([(-hx, e, -hz), (hx, e, -hz), (hx, r, 0), (-hx, r, 0)])
    g.poly([(-hx, e, hz), (-hx, r, 0), (hx, r, 0), (hx, e, hz)])
    g.poly([(-hx, e, -hz), (-hx, r, 0), (-hx, e, hz)])
    g.poly([(hx, e, -hz), (hx, e, hz), (hx, r, 0)])
    segs = 6 if lod == 0 else 1
    if lod == 2:
        for z in (-hz, hz):
            g.poly([(-hx, e, z), (-hx, 0, z), (hx, 0, z), (hx, e, z)])
        return g
    for z in (-hz, hz):
        for s in range(segs):
            x0, x1 = -hx + 2 * hx * s / segs, -hx + 2 * hx * (s + 1) / segs
            g.poly([(x0, e, z), (x0, e - 0.25, z), (x1, e - 0.25, z), (x1, e, z)])
    return g


def build_chair(lod):
    g = AGeo()
    if lod == 2:
        g.box((0, 0.45, 0), (0.45, 0.9, 0.42))
        return g
    g.box((0, 0.45, 0.02), (0.45, 0.04, 0.42))  # assise
    g.box((0, 0.68, -0.2), (0.45, 0.46, 0.03))  # dossier
    for sx in (-0.2, 0.2):
        g.beam((sx, 0.0, 0.2), (sx, 0.45, 0.2), 0.03)
        g.beam((sx, 0.0, -0.28), (sx, 0.45, -0.18), 0.03)
    if lod == 0:
        for sx in (-0.23, 0.23):  # accoudoirs et traverses
            g.box((sx, 0.64, 0.0), (0.03, 0.03, 0.4))
            g.beam((sx, 0.45, 0.2), (sx, 0.64, 0.2), 0.025)
        g.box((0, 0.2, 0.2), (0.4, 0.025, 0.025))
        g.box((0, 0.2, -0.24), (0.4, 0.025, 0.025))
        g.box((0, 0.9, -0.2), (0.45, 0.04, 0.04))
    return g


def build_table(lod):
    g = AGeo()
    if lod == 2:
        g.box((0, 0.37, 0), (1.8, 0.74, 0.75))
        return g
    g.box((0, 0.72, 0), (1.8, 0.04, 0.75))
    for sx in (-0.8, 0.8):
        for sz in (-0.3, 0.3):
            if lod == 0:
                g.cylinder((sx, 0.0, sz), "y", 0.025, 0.70, 8, caps="top")
            else:
                g.beam((sx, 0, sz), (sx, 0.7, sz), 0.05)
    if lod == 0:
        g.box((0, 0.3, 0), (1.5, 0.025, 0.03))
        for sx in (-0.8, 0.8):
            g.box((sx, 0.69, 0), (0.04, 0.03, 0.6))
        for sz in (-0.36, 0.36):
            g.box((0, 0.68, sz), (1.7, 0.03, 0.03))
    return g


def build_barbecue(lod):
    g = AGeo()
    if lod == 2:
        g.cylinder((0, 0.35, 0), "y", 0.3, 0.45, 4, caps="top", rot=math.pi / 4)
        return g
    prof = [(0.30, 0.80), (0.295, 0.74), (0.27, 0.66), (0.22, 0.60), (0.14, 0.56), (0.05, 0.545)]
    if lod == 1:
        prof = [prof[0], prof[2], prof[3], prof[5]]
    segs = 16 if lod == 0 else 8
    n = len(prof)
    g.revolve(prof, [k / (n - 1) for k in range(n)], segs, False)
    for ang in (math.pi / 2, math.pi / 2 + 2 * math.pi / 3, math.pi / 2 + 4 * math.pi / 3):
        c, s = math.cos(ang), math.sin(ang)
        g.beam((0.2 * c, 0, 0.2 * s), (0.12 * c, 0.58, 0.12 * s), 0.03)
    if lod == 0:
        g.cur = 1
        g.cylinder((0, 0.78, 0), "y", 0.29, 0.01, 16, caps="both")  # grille
        g.cur = 0
        g.cylinder((0, 0.25, 0), "y", 0.2, 0.012, 12, caps="both")  # tablette basse
        g.beam((0.3, 0.8, 0), (0.45, 0.78, 0), 0.025)  # poignée
    return g


def build_flag_pole(lod):
    g = AGeo()
    h = 6.0
    sides = {0: 12, 1: 6, 2: 3}[lod]
    g.cylinder((0, 0, 0), "y", 0.035, h, sides, caps="top" if lod < 2 else "none", r_top=0.025)
    if lod == 0:
        g.box((0, 0.01, 0), (0.25, 0.02, 0.25))
        g.box((0.05, 1.5, 0), (0.03, 0.12, 0.03))
        g.cylinder((0, h, 0), "y", 0.05, 0.08, 8, caps="top")
    g.cur = 1
    nx, ny = {0: (8, 3), 1: (4, 1), 2: (1, 1)}[lod]
    x0, y0, fl, fh = 0.05, 4.85, 1.5, 1.0
    for i in range(nx):
        for j in range(ny):
            ua, ub, va, vb = i / nx, (i + 1) / nx, j / ny, (j + 1) / ny
            g.poly([(x0 + fl * ua, y0 + fh * va, 0), (x0 + fl * ub, y0 + fh * va, 0), (x0 + fl * ub, y0 + fh * vb, 0), (x0 + fl * ua, y0 + fh * vb, 0)],
                   [(ua, va), (ub, va), (ub, vb), (ua, vb)])
    return g


def build_brake_board(lod):
    g = AGeo()
    w, hh, y0, z = 1.0, 0.7, 1.35, 0.0
    g.cur = 1
    for sx in (-0.4, 0.4):
        if lod == 2:
            g.poly([(sx - 0.04, 0, -0.05), (sx + 0.04, 0, -0.05), (sx + 0.04, y0, -0.05), (sx - 0.04, y0, -0.05)])
        else:
            g.box((sx, (y0 + 0.1) / 2, -0.06), (0.07, y0 + 0.1, 0.05))
    if lod == 2:
        g.poly([(-w / 2, y0, -0.03), (w / 2, y0, -0.03), (w / 2, y0 + hh, -0.03), (-w / 2, y0 + hh, -0.03)])
    else:
        g.box((0, y0 + hh / 2, -0.02), (w + 0.04, hh + 0.04, 0.04))
    g.cur = 0
    g.poly([(-w / 2, y0, 0.002), (w / 2, y0, 0.002), (w / 2, y0 + hh, 0.002), (-w / 2, y0 + hh, 0.002)], [(0, 0), (1, 0), (1, 1), (0, 1)])
    return g


def build_marshal_post(lod):
    g = AGeo()
    q, fl, rf = 0.85, 2.0, 3.5
    g.cur = 0
    for sx in (-q, q):
        for sz in (-q, q):
            if lod == 2:
                g.poly([(sx - 0.05, 0, sz), (sx + 0.05, 0, sz), (sx + 0.05, rf, sz), (sx - 0.05, rf, sz)])
            else:
                g.beam((sx, 0, sz), (sx, rf, sz), 0.08)
    if lod == 2:
        g.cur = 1
        g.box((0, fl, 0), (1.9, 0.06, 1.9))
        g.cur = 2
        g.box((0, rf + 0.05, 0), (2.2, 0.08, 2.2))
        return g
    g.cur = 1
    g.box((0, fl, 0), (1.9, 0.06, 1.9))
    g.cur = 2
    g.box((0, rf + 0.05, 0), (2.2, 0.08, 2.2))
    g.cur = 0
    if lod == 1:
        for side in ((-q, 0, 0.1, 1.8), (q, 0, 0.1, 1.8)):
            g.box((side[0], fl + 1.0, 0), (0.04, 0.05, 1.7))
        g.box((0, fl + 1.0, -q), (1.7, 0.05, 0.04))
        for sx in (-0.3, 0.3):
            g.beam((sx, 0, 1.6), (sx, fl, 0.95), 0.05)
        for sx in (-q, q):
            g.beam((sx, 0.3, -q), (sx, 1.7, -q), 0.04)
            g.beam((sx, 0.3, q), (sx, 1.7, q), 0.04)
        return g
    for sx, sz, dx, dz in ((-q, 0, 0, 1), (q, 0, 0, 1), (0, -q, 1, 0)):  # garde-corps : deux lisses et quatre barreaux
        for y in (fl + 1.0, fl + 0.5):
            if dz:
                g.beam((sx, y, -q), (sx, y, q), 0.04)
            else:
                g.beam((-q, y, sz), (q, y, sz), 0.04)
        for k in range(4):
            t = -0.6 + 0.4 * k
            g.box((sx, fl + 0.5, t) if dz else (t, fl + 0.5, sz), (0.025, 0.95, 0.025))
    for sx in (-0.3, 0.3):  # échelle
        g.beam((sx, 0, 1.6), (sx, fl, 0.95), 0.05)
    for k in range(1, 8):
        t = k / 8
        g.box((0, fl * t, 1.6 + (0.95 - 1.6) * t), (0.6, 0.03, 0.03))
    for sz in (-q, q):  # croix de contreventement
        g.beam((-q, 0.3, sz), (q, 1.7, sz), 0.03)
        g.beam((q, 0.3, sz), (-q, 1.7, sz), 0.03)
    for sx in (-q, q):
        g.beam((sx, 0.3, -q), (sx, 1.7, q), 0.03)
        g.beam((sx, 0.3, q), (sx, 1.7, -q), 0.03)
    g.box((0, fl + 0.4, -0.6), (1.5, 0.04, 0.35))  # banc
    g.box((0, fl + 0.7, -0.78), (1.5, 0.5, 0.03))
    return g


def build_light_tower(lod):
    g = AGeo()
    h, rb, rt = 11.0, 0.7, 0.35
    angs = [math.pi / 2 + k * 2 * math.pi / 3 for k in range(3)]

    def leg_pt(k, y):
        r = rb + (rt - rb) * y / h
        return (r * math.cos(angs[k]), y, r * math.sin(angs[k]))

    if lod == 2:
        for k in range(3):
            k2 = (k + 1) % 3
            g.poly([leg_pt(k, 0), leg_pt(k2, 0), leg_pt(k2, h), leg_pt(k, h)])
        g.cur = 1
        g.box((0, h + 0.9, 0.1), (1.8, 1.2, 0.2))
        return g
    for k in range(3):
        g.beam(leg_pt(k, 0), leg_pt(k, h), 0.08)
    levels = [0, 2.2, 4.4, 6.6, 8.8, 11.0] if lod == 0 else [0, 11.0]
    for y in levels:
        for k in range(3):
            g.beam(leg_pt(k, y), leg_pt((k + 1) % 3, y), 0.05)
    if lod == 0:
        for i in range(len(levels) - 1):
            for k in range(3):
                a, b = levels[i], levels[i + 1]
                g.beam(leg_pt(k, a), leg_pt((k + 1) % 3, b), 0.04)
        for k in range(3):
            g.box((leg_pt(k, 0)[0], 0.01, leg_pt(k, 0)[2]), (0.3, 0.02, 0.3))
    g.box((0, h + 0.05, 0), (1.6, 0.1, 1.6))
    g.cur = 1
    g.box((0, h + 0.95, 0.1), (1.9, 1.3, 0.12))
    n = 3 if lod == 0 else 1
    cols = 3 if lod == 0 else 3
    for r in range(n):
        for c in range(cols):
            g.box((-0.6 + 0.6 * c, h + 0.55 + 0.4 * r, 0.22), (0.5, 0.3, 0.14) if lod == 0 else (0.5, 0.9, 0.14))
    return g


def build_screen(lod):
    g = AGeo()
    w, hh, y0 = 4.0, 2.25, 2.1
    g.cur = 1
    g.box((0, y0 + hh / 2, -0.15), (w + 0.2, hh + 0.2, 0.3))
    if lod == 2:
        for sx in (-1.6, 1.6):
            g.poly([(sx - 0.07, 0, -0.1), (sx + 0.07, 0, -0.1), (sx + 0.07, y0, -0.1), (sx - 0.07, y0, -0.1)])
    else:
        for sx in (-1.6, 1.6):
            g.beam((sx, 0, -0.15), (sx, y0 + 0.2, -0.15), 0.15)
    if lod == 0:
        for sx in (-1.6, 1.6):
            g.box((sx, 0.02, -0.15), (0.5, 0.04, 0.5))
            g.beam((sx, 0.3, -0.15), (sx * 0.6, y0 + 0.2, -0.6), 0.08)
        for sx in (-0.5, 0.5):
            g.box((sx, y0 + hh + 0.3, -0.1), (0.3, 0.2, 0.25))
        g.box((0, y0 + hh / 2, -0.4), (w - 0.4, hh - 0.4, 0.15))
        g.beam((-w / 2 - 0.05, y0 - 0.1, 0.0), (w / 2 + 0.05, y0 - 0.1, 0.0), 0.08)
        g.beam((-w / 2 - 0.05, y0 + hh + 0.1, 0.0), (w / 2 + 0.05, y0 + hh + 0.1, 0.0), 0.08)
        g.beam((-w / 2 - 0.05, y0 - 0.1, 0.0), (-w / 2 - 0.05, y0 + hh + 0.1, 0.0), 0.08)
        g.beam((w / 2 + 0.05, y0 - 0.1, 0.0), (w / 2 + 0.05, y0 + hh + 0.1, 0.0), 0.08)
    g.cur = 0
    g.poly([(-w / 2, y0, 0.002), (w / 2, y0, 0.002), (w / 2, y0 + hh, 0.002), (-w / 2, y0 + hh, 0.002)], [(0, 0), (1, 0), (1, 1), (0, 1)])
    return g


# ------------------------------------------------------------------ textures
def textures(spec, seed, size):
    """Albédo, normale, rugosité d'un matériau (kind : fabric, metal, paint, wood, lamp, stripes)."""
    kind, col = spec["kind"], np.array(spec["color"], dtype=float)
    h = w = size
    rng = np.random.default_rng(seed)
    fine = C._periodic_noise(rng, h, w, 0.35, 0.35)
    blob = C._periodic_noise(rng, h, w, 0.03, 0.03)
    xx = ((np.arange(w) + 0.5) / w)[None, :] * np.ones((h, 1))
    yy = ((np.arange(h) + 0.5) / h)[:, None] * np.ones((1, w))
    height = 0.5 + 0.05 * fine
    if kind in ("fabric", "stripes"):
        weave = np.sin(np.arange(w) * 2.0)[None, :] * np.sin(np.arange(h) * 2.0)[:, None]
        lum = 1 + 0.04 * fine + 0.03 * weave + 0.03 * blob
        lin = col[None, None, :] * lum[..., None]
        if kind == "stripes":
            band = (np.floor(xx * spec["bands"]) % 2)[..., None]
            lin = np.where(band > 0.5, np.array(spec["color2"])[None, None, :] * lum[..., None], lin)
        height = 0.5 + 0.15 * weave
    elif kind == "metal":
        streak = C._periodic_noise(rng, h, w, 0.01, 0.3)
        lin = col[None, None, :] * (1 + 0.05 * streak + 0.03 * fine + 0.04 * blob)[..., None]
        height = 0.5 + 0.03 * streak + 0.03 * fine
    elif kind == "wood":
        grain = C._periodic_noise(rng, h, w, 0.3, 0.01)
        lin = col[None, None, :] * (1 + 0.12 * grain + 0.04 * fine)[..., None]
        height = 0.5 + 0.06 * grain
    elif kind == "lamp":
        cell = (0.5 + 0.5 * np.cos(2 * math.pi * xx * 8)) * (0.5 + 0.5 * np.cos(2 * math.pi * yy * 8))
        lin = col[None, None, :] * (0.55 + 0.45 * cell)[..., None]
        height = 0.5 + 0.2 * cell
    else:  # paint
        lin = col[None, None, :] * (1 + 0.03 * fine + 0.05 * blob)[..., None]
    rough = np.clip(spec["rough"] + 0.04 * fine, 0, 1)
    return B._rgba(lin), B._normal(height, 2.0), B._gray(rough)


def board_textures(number, bg, fg):
    """Panneau de freinage : fond uni, chiffres seulement."""
    img = np.ones((256, 512, 3)) * np.array(bg)
    img[:12, :] = np.array(fg)
    img[-12:, :] = np.array(fg)
    C.draw_text(img, 40, 44, number, 24, fg)
    alb = np.concatenate([img, np.ones((256, 512, 1))], axis=2)
    return alb, B._normal(np.full((256, 512), 0.5), 1.0), B._gray(np.full((256, 512), 0.45))


def screen_textures():
    """Écran d'affichage : trois lignes de chiffres (rang, temps) et bandes de couleur."""
    w, h = 512, 288
    img = np.ones((h, w, 3)) * np.array((0.015, 0.02, 0.03))
    img[0:30, :] = np.array((0.05, 0.25, 0.55))
    bars = [(0.85, 0.12, 0.10), (0.95, 0.75, 0.10), (0.15, 0.7, 0.25)]
    for k, text in enumerate(("1  12:34.567", "2  12:35.102", "3  12:36.480")):
        y = 52 + k * 78
        img[y:y + 60, 8:26] = np.array(bars[k])
        C.draw_text(img, 40, y + 6, text, 6, (0.95, 0.95, 0.9))
    C.draw_text(img, 20, 5, "12:34", 3, (1.0, 1.0, 1.0))
    # grille de pixels LED : atténue un pixel sur quatre en lignes fines
    img *= (0.85 + 0.15 * ((np.arange(h)[:, None] % 3) != 0))[..., None]
    alb = np.concatenate([img, np.ones((h, w, 1))], axis=2)
    return alb, B._normal(np.full((h, w), 0.5), 1.0), B._gray(np.full((h, w), 0.35))


PAINT_WHITE = (0.75, 0.75, 0.72)
STEEL = (0.45, 0.46, 0.48)
DARK_STEEL = (0.05, 0.05, 0.055)

ASSETS = {
    "tent": dict(build=build_tent, budget=(800, 200, 24), lod=[60, 150],
                 mats={"fabric": dict(kind="fabric", color=(0.62, 0.62, 0.6), rough=0.8), "frame": dict(kind="metal", color=STEEL, rough=0.45)}),
    "canopy": dict(build=build_canopy, budget=(800, 200, 24), lod=[60, 150],
                   mats={"fabric": dict(kind="stripes", color=(0.55, 0.04, 0.03), color2=(0.6, 0.6, 0.58), bands=12, rough=0.8),
                         "frame": dict(kind="metal", color=STEEL, rough=0.45)}),
    "chair": dict(build=build_chair, budget=(400, 100, 12), lod=None,
                  mats={"frame": dict(kind="paint", color=(0.04, 0.045, 0.06), rough=0.55)}),
    "table": dict(build=build_table, budget=(400, 100, 12), lod=None,
                  mats={"frame": dict(kind="paint", color=(0.6, 0.6, 0.58), rough=0.5)}),
    "barbecue": dict(build=build_barbecue, budget=(400, 100, 12), lod=None,
                     mats={"kettle": dict(kind="paint", color=DARK_STEEL, rough=0.5), "grill": dict(kind="metal", color=STEEL, rough=0.4)}),
    "flag_pole": dict(build=build_flag_pole, budget=(200, 60, 12), lod=[50, 130],
                      mats={"pole": dict(kind="metal", color=(0.6, 0.6, 0.58), rough=0.4), "flag": dict(kind="fabric", color=(0.85, 0.85, 0.85), rough=0.8)}),
    "marshal_post": dict(build=build_marshal_post, budget=(1200, 300, 40), lod=[60, 150],
                         mats={"frame": dict(kind="paint", color=(0.55, 0.28, 0.04), rough=0.5), "deck": dict(kind="wood", color=(0.3, 0.2, 0.1), rough=0.8),
                               "roof": dict(kind="metal", color=(0.5, 0.52, 0.54), rough=0.45)}),
    "light_tower": dict(build=build_light_tower, budget=(800, 200, 30), lod=[80, 200],
                        mats={"steel": dict(kind="metal", color=STEEL, rough=0.45), "lamp": dict(kind="lamp", color=(0.9, 0.88, 0.8), rough=0.3)}),
    "screen": dict(build=build_screen, budget=(800, 200, 30), lod=[80, 200],
                   mats={"face": dict(kind="screen"), "body": dict(kind="paint", color=(0.03, 0.03, 0.035), rough=0.5)}),
}
# panneaux de freinage : trois objets, même géométrie, chiffres différents
for _n, _bg in (("300", (0.92, 0.92, 0.9)), ("200", (0.95, 0.75, 0.1)), ("100", (0.8, 0.1, 0.08))):
    ASSETS[f"brake_board_{_n}"] = dict(build=build_brake_board, budget=(80, 40, 12), lod=None, number=_n, bg=_bg,
                                       mats={"face": dict(kind="board"), "post": dict(kind="paint", color=(0.12, 0.12, 0.12), rough=0.55)})
# Les matériaux de chaque objet : le premier est l'indice 0 de `cur`, le second l'indice 1, etc.
MAT_ORDER = {
    "tent": ["fabric", "frame"], "canopy": ["fabric", "frame"], "chair": ["frame"], "table": ["frame"], "barbecue": ["kettle", "grill"],
    "flag_pole": ["pole", "flag"], "marshal_post": ["frame", "deck", "roof"], "light_tower": ["steel", "lamp"], "screen": ["face", "body"],
}
for _n in ("300", "200", "100"):
    MAT_ORDER[f"brake_board_{_n}"] = ["face", "post"]
ORDER = ["tent", "canopy", "chair", "table", "barbecue", "flag_pole", "brake_board_300", "brake_board_200", "brake_board_100",
         "marshal_post", "light_tower", "screen"]
# Remarque : pour le panneau de freinage et l'écran, `cur` 0 = face texturée, 1 = corps ; la construction pose `cur` en conséquence.
# Panneau : corps (cur 1) puis face (cur 0) ; écran : corps (cur 1) puis face (cur 0) : MAT_ORDER donne face, post/body.


def make_material(asset, name, out_dir):
    mat = bpy.data.materials.new(f"{asset}_{name}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = C._principled(mat)
    tex = {}
    for suffix, cs in (("albedo", "sRGB"), ("n", "Non-Color"), ("r", "Non-Color")):
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = C._load_image(os.path.join(out_dir, f"{asset}_{name}_{suffix}.png"), f"{asset}_{name}_{suffix}", cs)
        tex[suffix] = node
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex["albedo"].outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex["n"].outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(tex["r"].outputs["Color"], bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def make_object(name, geo, mats):
    me = bpy.data.meshes.new(name)
    me.from_pydata([B.to_blender(p) for p in geo.v], [], geo.f)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for f in geo.uv for uv in f for c in uv])
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", geo.mat)
    me.update()
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    try:
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(38))
    except AttributeError:
        for p in me.polygons:
            p.use_smooth = True
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# ------------------------------------------------------------------ planches
def bounds(geo):
    pts = np.array([B.to_blender(p) for p in geo.v])
    lo, hi = pts.min(axis=0), pts.max(axis=0)
    return (lo + hi) / 2, hi - lo


def frame_cam(center, ext, lens, w, h, side):
    """Distance pour cadrer l'objet (étendue ext, repère Blender) dans une cellule w x h, capteur 36 mm sur la plus grande dimension."""
    big = max(w, h)
    th, tv = 18.0 / lens * w / big, 18.0 / lens * h / big
    half_w = max(ext[0], ext[1]) / 2
    half_h = ext[2] / 2
    d = max(half_w / th, half_h / tv) * 1.12 + max(ext[0], ext[1]) / 2
    return Vector(center) + side * d


def render_planches(objs_by_asset, geos, outdir):
    import tempfile
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            pass
    scene.eevee.taa_render_samples = 24
    C.setup_preview()
    bpy.data.objects["Preview_Ground"].scale = (1, 1, 1)
    all_objs = [o for objs in objs_by_asset.values() for o in objs]
    tmp = os.path.join(tempfile.gettempdir(), "ambiance_cell.png")
    side = Vector((0.45, -1.0, 0.3)).normalized()
    sheet0 = np.zeros((1080, 1920, 3), np.float32)
    sheet1 = np.zeros((1080, 1920, 3), np.float32)
    for i, asset in enumerate(ORDER):
        col, row = i % 4, i // 4
        center, ext = bounds(geos[asset][0])
        for lod in range(3):
            tri = sum(len(p.vertices) - 2 for p in objs_by_asset[asset][lod].data.polygons)
            if lod == 0:
                cell = C._render_cell(scene, tmp, [objs_by_asset[asset][0]], all_objs, frame_cam(center, ext, 50, 480, 360, side), Vector(center), 50, 480, 360)
                sheet0[row * 360:(row + 1) * 360, col * 480:(col + 1) * 480] = cell
                C.draw_text(sheet0, col * 480 + 8, row * 360 + 6, f"LOD0 {tri} tri", 3)
            else:
                cell = C._render_cell(scene, tmp, [objs_by_asset[asset][lod]], all_objs, frame_cam(center, ext, 50, 240, 360, side), Vector(center), 50, 240, 360)
                x0 = col * 480 + (lod - 1) * 240
                sheet1[row * 360:(row + 1) * 360, x0:x0 + 240] = cell
                C.draw_text(sheet1, x0 + 6, row * 360 + 6, f"L{lod} {tri}", 3)
    for name, sheet in (("ambiance-lod0.png", sheet0), ("ambiance-lod12.png", sheet1)):
        C.write_png(os.path.join(outdir, name), np.concatenate([sheet, np.ones((1080, 1920, 1), np.float32)], axis=2))


# ------------------------------------------------------------------ bibliothèque
def update_library(out, rows_by_asset):
    path = os.path.join(out, "assets.json")
    with open(path, encoding="utf-8") as f:
        doc = json.load(f)
    doc["assets"] = [a for a in doc["assets"] if a["id"] not in ASSETS]
    for asset in ORDER:
        entry = {"id": asset, "file": f"{asset}/{asset}.glb"}
        if ASSETS[asset]["lod"]:
            entry["lodMeters"] = ASSETS[asset]["lod"]
        doc["assets"].append(entry)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=2)
        f.write("\n")
    src = os.path.join(out, "SOURCES.md")
    with open(src, encoding="utf-8") as f:
        lines = [ln for ln in f.read().splitlines() if not any(ln.startswith(f"| {a}/") for a in ASSETS)]
    while lines and not lines[-1].strip():
        lines.pop()
    rows = []
    for asset in ORDER:
        rows.append(f"| {asset}/{asset}.glb | maillage généré par tools/content/blender/trackside/ambiance.py | CC0 (œuvre du projet) | {DATE} |")
        for m in MAT_ORDER[asset]:
            for s in ("albedo", "n", "r"):
                rows.append(f"| {asset}/{asset}_{m}_{s}.png | texture procédurale (bruit périodique, graine fixe, chiffres dessinés), aucun téléchargement | CC0 (œuvre du projet) | {DATE} |")
    with open(src, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines + rows) + "\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--preview", default=None)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = os.path.abspath(args.out)
    t0 = time.time()
    objs_by_asset, geos = {}, {}
    for asset in ORDER:
        info = ASSETS[asset]
        d = os.path.join(out, asset)
        os.makedirs(d, exist_ok=True)
        mats = []
        for name in MAT_ORDER[asset]:
            spec = info["mats"][name]
            seed = zlib.crc32(f"{asset}_{name}".encode())
            if spec["kind"] == "board":
                alb, nrm, rgh = board_textures(info["number"], info["bg"], (0.03, 0.03, 0.03) if info["number"] != "100" else (0.97, 0.97, 0.95))
            elif spec["kind"] == "screen":
                alb, nrm, rgh = screen_textures()
            else:
                alb, nrm, rgh = textures(spec, seed, 512 if spec["kind"] in ("fabric", "stripes") else 256)
            for suffix, arr in (("albedo", alb), ("n", nrm), ("r", rgh)):
                C.write_png(os.path.join(d, f"{asset}_{name}_{suffix}.png"), arr)
            mats.append(make_material(asset, name, d))
        objs, tris, gs = [], [], []
        for lod in range(3):
            geo = info["build"](lod)
            if asset.startswith("brake_board") or asset == "screen":
                pass
            tris.append(geo.tris())
            if geo.tris() > info["budget"][lod]:
                raise BudgetError(f"{asset} LOD{lod} : {geo.tris()} triangles, budget {info['budget'][lod]}")
            objs.append(make_object(f"{asset}_lod{lod}", geo, mats))
            gs.append(geo)
        C.export_variant(objs, os.path.join(d, f"{asset}.glb"))
        objs_by_asset[asset], geos[asset] = objs, gs
        print(f"[trackside] {asset} : triangles {tris} budgets {list(info['budget'])}")
    update_library(out, None)
    print(f"[trackside] ambiance construction {time.time() - t0:.1f} s")
    if args.preview:
        t1 = time.time()
        render_planches(objs_by_asset, geos, os.path.abspath(args.preview))
        print(f"[trackside] planches ambiance {time.time() - t1:.1f} s")


if __name__ == "__main__":
    try:
        main()
    except BaseException:
        traceback.print_exc()
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(1)
