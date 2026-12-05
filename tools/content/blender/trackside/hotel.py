"""Objet `hotel_t7` : hôtel de l'épingle (virage 7), trois niveaux de détail, textures procédurales, planche, points de pose.

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/hotel.py -- \
        --out content/trackside [--preview captures]

Entrée : tools/content/trackside/buildings/hotel_t7.footprint.json (relevé du bâtiment d'origine : volumes, toitures, route).
Origine de l'objet : centre de l'emprise relevée au sol, orientation du monde (pose à yaw 0). Façades à l'identique du relevé.
Écrit hotel_t7/hotel_t7.glb, textures hotel_t7_<matériau>_{albedo,n,r}.png, hotel_t7.points.json ; met à jour assets.json et SOURCES.md.
Aucune enseigne ni marque. Aucune texture issue d'une photo ou du mod : bruits périodiques à graine fixe.
"""
import argparse
import json
import math
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(HERE, "..", "vegetation"))

import bmesh  # noqa: E402,F401
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

import common as C  # noqa: E402

ASSET = "hotel_t7"
DATE = "2026-12-05"
BUDGETS = (120000, 25000, 3000)
LOD_METERS = [150, 400]
FOOTPRINT = os.path.join(ROOT, "tools", "content", "trackside", "buildings", ASSET + ".footprint.json")
MATERIALS = ["wall", "trim", "glass", "roof", "metal", "fabric"]
BAY = 3.2            # pas des travées
RECESS = 0.22        # retrait des fenêtres
FRAME = 0.05


class BudgetError(Exception):
    pass


# ------------------------------------------------------------------ géométrie (repère GLB : x, y haut, z)
def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def add(a, b, k=1.0):
    return (a[0] + k * b[0], a[1] + k * b[1], a[2] + k * b[2])


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


class Geo:
    """Maillage multi-matériaux en polygones (sommets non partagés, ombrage plat) ; les faces sont orientées vers `hint`."""

    def __init__(self, uvscale):
        self.mats = {m: ([], [], []) for m in MATERIALS}  # sommets, faces, uv par face
        self.uvscale = uvscale

    def face(self, mat, pts, hint=None, uvs=None):
        n = (0.0, 0.0, 0.0)
        for i in range(1, len(pts) - 1):
            n = add(n, cross(sub(pts[i], pts[0]), sub(pts[i + 1], pts[0])))
        if hint is not None and dot(n, hint) < 0:
            pts = pts[::-1]
            uvs = uvs[::-1] if uvs else None
            n = (-n[0], -n[1], -n[2])
        if uvs is None:
            ln = math.sqrt(dot(n, n)) or 1.0
            ax = max(range(3), key=lambda i: abs(n[i]))
            k = self.uvscale[mat]
            uvs = [((p[0] * k, p[2] * k) if ax == 1 else (p[2] * k, p[1] * k) if ax == 0 else (p[0] * k, p[1] * k)) for p in pts]
        verts, faces, uvl = self.mats[mat]
        base = len(verts)
        verts.extend(pts)
        faces.append(list(range(base, base + len(pts))))
        uvl.append(list(uvs))

    def tris(self):
        return sum(len(f) - 2 for m in self.mats.values() for f in m[1])

    def box(self, mat, c, ax, size, uvs=None):
        """Boîte centrée en `c`, axes locaux `ax` (trois vecteurs unitaires), dimensions `size`."""
        h = [size[i] / 2 for i in range(3)]
        pts = {}
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    p = c
                    p = add(p, ax[0], sx * h[0])
                    p = add(p, ax[1], sy * h[1])
                    p = add(p, ax[2], sz * h[2])
                    pts[(sx, sy, sz)] = p
        quads = [((-1, -1, -1), (-1, 1, -1), (-1, 1, 1), (-1, -1, 1)), ((1, -1, -1), (1, -1, 1), (1, 1, 1), (1, 1, -1)),
                 ((-1, -1, -1), (-1, -1, 1), (1, -1, 1), (1, -1, -1)), ((-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)),
                 ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1)), ((-1, -1, 1), (-1, 1, 1), (1, 1, 1), (1, -1, 1))]
        for q in quads:
            p = [pts[k] for k in q]
            ctr = tuple(sum(v[i] for v in p) / 4 for i in range(3))
            self.face(mat, p, hint=sub(ctr, c))

    def cone(self, mat, c, r, h, sides, hint_up=True):
        top = (c[0], c[1] + h, c[2])
        ring = [(c[0] + r * math.cos(2 * math.pi * i / sides), c[1], c[2] + r * math.sin(2 * math.pi * i / sides)) for i in range(sides)]
        for i in range(sides):
            p = [ring[i], ring[(i + 1) % sides], top]
            ctr = tuple(sum(v[k] for v in p) / 3 for k in range(3))
            self.face(mat, p, hint=(ctr[0] - c[0], 0.3, ctr[2] - c[2]))

    def cylinder(self, mat, c, r, h, sides, cap=True):
        ring0 = [(c[0] + r * math.cos(2 * math.pi * i / sides), c[1], c[2] + r * math.sin(2 * math.pi * i / sides)) for i in range(sides)]
        for i in range(sides):
            a, b = ring0[i], ring0[(i + 1) % sides]
            p = [a, b, (b[0], b[1] + h, b[2]), (a[0], a[1] + h, a[2])]
            self.face(mat, p, hint=((a[0] + b[0]) / 2 - c[0], 0.0, (a[2] + b[2]) / 2 - c[2]))
        if cap:
            self.face(mat, [(p[0], p[1] + h, p[2]) for p in ring0], hint=(0, 1, 0))


def ear_clip(poly):
    """Triangulation d'un polygone simple (x, z) ; renvoie des triplets d'indices."""
    n = len(poly)
    idx = list(range(n))
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    if area < 0:
        idx.reverse()
    out = []

    def inside(p, a, b, c):
        d1 = (p[0] - b[0]) * (a[1] - b[1]) - (a[0] - b[0]) * (p[1] - b[1])
        d2 = (p[0] - c[0]) * (b[1] - c[1]) - (b[0] - c[0]) * (p[1] - c[1])
        d3 = (p[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (p[1] - a[1])
        return not ((d1 < 0 or d2 < 0 or d3 < 0) and (d1 > 0 or d2 > 0 or d3 > 0))

    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        for k in range(len(idx)):
            a, b, c = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            pa, pb, pc = poly[a], poly[b], poly[c]
            if (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0]) <= 1e-9:
                continue
            if any(inside(poly[o], pa, pb, pc) for o in idx if o not in (a, b, c)):
                continue
            out.append((a, b, c))
            idx.pop(k)
            break
        else:
            idx.pop(0)
    if len(idx) == 3:
        out.append(tuple(idx))
    return out


def point_in_poly(p, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]:
            inside = not inside
    return inside


# ------------------------------------------------------------------ bâtiment
class Hotel:
    def __init__(self, data, lod):
        self.d = data
        self.lod = lod
        c = data["centerXZ"]
        self.c = c
        self.g = Geo({"wall": 0.35, "trim": 0.5, "glass": 1.0, "roof": 0.5, "metal": 0.5, "fabric": 1.0})
        self.balconies = []
        self.terrace = []
        self.road = data["road"]
        self.volumes = []
        # Les hauteurs du relevé partent du pied des murs d'origine (fondations comprises) ; l'objet est posé au niveau du sol.
        self.lowering = float(data.get("placeY", data["groundY"])) - data["groundY"]
        for v in data["volumes"]:
            loops = [[(p[0] - c[0], p[1] - c[1]) for p in loop] for loop in v["loops"]]
            self.volumes.append((v["kind"], max(2.4, float(v["heightMeters"]) - self.lowering), loops))
        self.pyramids = []
        for p in data["pyramids"]:
            ax = (p["axisXZ"][0], p["axisXZ"][1])
            n = math.hypot(*ax)
            self.pyramids.append(((p["centerXZ"][0] - c[0], p["centerXZ"][1] - c[1]), (ax[0] / n, ax[1] / n), p["sizeAlong"], p["sizeAcross"], p["apexMeters"] - self.lowering))
        self.all_loops = [l for _, _, ls in self.volumes for l in ls]

    # ---- façades
    def outward(self, loop, a, b):
        area = sum(loop[i][0] * loop[(i + 1) % len(loop)][1] - loop[(i + 1) % len(loop)][0] * loop[i][1] for i in range(len(loop)))
        t = (b[0] - a[0], b[1] - a[1])
        ln = math.hypot(*t)
        t = (t[0] / ln, t[1] / ln)
        n = (t[1], -t[0]) if area > 0 else (-t[1], t[0])
        return t, n, ln

    def wall_edge(self, a, b, loop, H, kind, entrance):
        """Façade d'une arête : murs avec baies en retrait, encadrements, vitres, balcons, bandeaux, corniche."""
        g, lod = self.g, self.lod
        t, n, ln = self.outward(loop, a, b)
        T, N, U = (t[0], 0.0, t[1]), (n[0], 0.0, n[1]), (0.0, 1.0, 0.0)
        out = (n[0], 0.0, n[1])

        def P(s, y, d=0.0):
            return (a[0] + t[0] * s + n[0] * d, y, a[1] + t[1] * s + n[1] * d)

        nf = max(1, round(H / 3.6))
        fh = H / nf
        nb = max(1, round(ln / BAY))
        bw = ln / nb

        def uvq(s0, y0, s1, y1):
            return [(s0 / 3, y0 / 3), (s1 / 3, y0 / 3), (s1 / 3, y1 / 3), (s0 / 3, y1 / 3)]

        def wall_quad(s0, y0, s1, y1, d=0.0):
            if s1 - s0 < 1e-4 or y1 - y0 < 1e-4:
                return
            g.face("wall", [P(s0, y0, d), P(s1, y0, d), P(s1, y1, d), P(s0, y1, d)], hint=out, uvs=uvq(s0, y0, s1, y1))

        if lod == 2:
            wall_quad(0, 0, ln, H)
            if ln > 6 and H > 5:
                for f in range(nf):
                    y0 = f * fh + 0.9
                    g.face("glass", [P(ln * 0.1, y0, 0.03), P(ln * 0.9, y0, 0.03), P(ln * 0.9, y0 + 1.7, 0.03), P(ln * 0.1, y0 + 1.7, 0.03)], hint=out,
                           uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])
            return
        entrance_bay = -1
        if entrance:
            entrance_bay = nb // 2
        # murs et baies
        for f in range(nf):
            fy = f * fh
            for k in range(nb):
                s0, s1 = k * bw, (k + 1) * bw
                ww = min(1.5, bw - 1.0)
                door = f == 0 and k == entrance_bay
                if door:
                    ww = min(2.4, bw - 0.6)
                if ww < 0.7:
                    wall_quad(s0, fy, s1, fy + fh)
                    continue
                x0 = s0 + (bw - ww) / 2
                x1 = x0 + ww
                sill = fy + (0.0 if door else 0.95)
                head = fy + (2.5 if door else min(0.95 + 1.75, fh - 0.45))
                if lod == 1:
                    wall_quad(s0, fy, s1, fy + fh)
                    g.face("glass", [P(x0, sill, 0.02), P(x1, sill, 0.02), P(x1, head, 0.02), P(x0, head, 0.02)], hint=out, uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])
                else:
                    wall_quad(s0, fy, x0, fy + fh)
                    wall_quad(x1, fy, s1, fy + fh)
                    wall_quad(x0, fy, x1, sill)
                    wall_quad(x0, head, x1, fy + fh)
                    inward = (-n[0], 0.0, -n[1])
                    for p, q, hint in (((x0, sill), (x0, head), (1, 0)), ((x1, sill), (x1, head), (-1, 0)),
                                       ((x0, sill), (x1, sill), (0, 1)), ((x0, head), (x1, head), (0, -1))):
                        hv = add(add((0.0, 0.0, 0.0), T, hint[0]), U, hint[1])
                        g.face("wall", [P(p[0], p[1], 0.0), P(q[0], q[1], 0.0), P(q[0], q[1], -RECESS), P(p[0], p[1], -RECESS)], hint=hv)
                    # vitre au fond, cadre blanc et croisillons plaqués sur la vitre
                    gd = -RECESS + 0.03
                    g.face("glass", [P(x0, sill, gd), P(x1, sill, gd), P(x1, head, gd), P(x0, head, gd)], hint=out, uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])
                    fd = gd + 0.012
                    mid_s, mid_y = (x0 + x1) / 2, (sill + head) / 2
                    bars = [(x0, sill, x1, sill + FRAME), (x0, head - FRAME, x1, head), (x0, sill, x0 + FRAME, head), (x1 - FRAME, sill, x1, head),
                            (mid_s - FRAME / 2, sill, mid_s + FRAME / 2, head), (x0, mid_y - FRAME / 2, x1, mid_y + FRAME / 2)]
                    for (bs0, by0, bs1, by1) in bars:
                        g.face("trim", [P(bs0, by0, fd), P(bs1, by0, fd), P(bs1, by1, fd), P(bs0, by1, fd)], hint=out)
                    # appui saillant
                    g.box("trim", P((x0 + x1) / 2, sill - 0.04, 0.05), (T, U, N), (ww + 0.24, 0.08, 0.34))
                # balcon : une travée sur deux aux étages, corps principal
                if f >= 1 and kind == "main" and k % 2 == 1 and ww >= 1.0 and not door:
                    bx = (x0 + x1) / 2
                    base = P(bx, fy, 0.0)
                    bwid = ww + 0.5
                    self.balconies.append([round(base[0], 2), round(fy + 0.0, 2), round(base[2], 2)])
                    g.box("trim", P(bx, fy - 0.07, 0.45), (T, U, N), (bwid, 0.14, 0.9))
                    if lod == 0:
                        rail_y = fy + 0.95
                        g.box("metal", P(bx, rail_y, 0.88), (T, U, N), (bwid, 0.05, 0.05))
                        g.box("metal", P(bx, fy + 0.15, 0.88), (T, U, N), (bwid, 0.04, 0.04))
                        for s_off in (-bwid / 2 + 0.03, 0.0, bwid / 2 - 0.03):
                            g.box("metal", P(bx + s_off, fy + 0.5, 0.88), (T, U, N), (0.05, 1.0, 0.05))
                        for q in range(1, 8):
                            so = -bwid / 2 + bwid * q / 8
                            g.face("metal", [P(bx + so - 0.012, fy + 0.2, 0.88), P(bx + so + 0.012, fy + 0.2, 0.88), P(bx + so + 0.012, rail_y, 0.88), P(bx + so - 0.012, rail_y, 0.88)],
                                   hint=out)
        # bandeaux d'étage, socle, corniche
        if lod == 0:
            for f in range(1, nf):
                g.box("trim", P(ln / 2, f * fh, 0.04), (T, U, N), (ln, 0.16, 0.12))
            g.box("trim", P(ln / 2, 0.3, 0.05), (T, U, N), (ln, 0.6, 0.1))
        g.box("trim", P(ln / 2, H - 0.2, 0.18), (T, U, N), (ln + 0.36, 0.4, 0.4))
        if entrance and lod <= 2:
            self.canopy(P, T, U, N, ln, bw, entrance_bay)

    def canopy(self, P, T, U, N, ln, bw, bay):
        g = self.g
        s = (bay + 0.5) * bw
        wid = 5.2
        g.box("trim", P(s, 3.35, 1.9), (T, U, N), (wid, 0.25, 3.8))
        if self.lod <= 1:
            for e in (-1, 1):
                g.box("trim", P(s + e * (wid / 2 - 0.3), 1.6, 3.4), (T, U, N), (0.35, 3.2, 0.35))
        base = P(s, 0.0, 6.5)
        self.entrance = {"pos": base, "T": T, "N": N, "s": s}

    # ---- toitures
    def flat_roof(self, loop, H, mat="metal"):
        for a, b, c in ear_clip(loop):
            pts = [(loop[i][0], H, loop[i][1]) for i in (a, b, c)]
            self.g.face(mat, pts, hint=(0, 1, 0))

    def hip_roof(self, centre, axis, along, across, apex, H):
        g = self.g
        ax = (axis[0], 0.0, axis[1])
        nx = (-axis[1], 0.0, axis[0])
        top = H + 0.0
        la, wa = along / 2 + 0.25, across / 2 + 0.25
        rise = max(1.0, apex - H)
        ridge = max(0.0, (la - wa)) if along >= across else 0.0
        if along < across:
            ax, nx = nx, ax
            la, wa = wa, la
            ridge = max(0.0, la - wa)
        cx, cz = centre
        C0 = (cx, top, cz)

        def q(sa, sn, y):
            return (cx + ax[0] * sa + nx[0] * sn, y, cz + ax[2] * sa + nx[2] * sn)
        r0, r1 = q(-ridge, 0, top + rise), q(ridge, 0, top + rise)
        c00, c10, c11, c01 = q(-la, -wa, top), q(la, -wa, top), q(la, wa, top), q(-la, wa, top)
        up = (0, 1, 0)
        out_hint = lambda pts: (sum(p[0] for p in pts) / len(pts) - cx, 0.4, sum(p[2] for p in pts) / len(pts) - cz)  # noqa: E731
        for face in ([c00, c10, r1, r0], [c10, c11, r1], [c11, c01, r0, r1], [c01, c00, r0]):
            if len(face) == 4 and abs(ridge) < 1e-6:
                face = [face[0], face[1], face[2]]
            g.face("roof", face, hint=out_hint(face), uvs=[((p[0] + p[2]) * 0.5, p[1] * 0.5) for p in face])

    def rooftop_equipment(self, loop, H, count, rng):
        g = self.g
        xs = [p[0] for p in loop]
        zs = [p[1] for p in loop]
        placed = 0
        tries = 0
        while placed < count and tries < 400:
            tries += 1
            p = (rng.uniform(min(xs), max(xs)), rng.uniform(min(zs), max(zs)))
            if not all(point_in_poly((p[0] + dx, p[1] + dz), loop) for dx in (-2, 2) for dz in (-2, 2)):
                continue
            if any(abs((p[0] - c[0][0]) * c[1][0] + (p[1] - c[0][1]) * c[1][1]) < c[2] / 2 + 3 and
                   abs(-(p[0] - c[0][0]) * c[1][1] + (p[1] - c[0][1]) * c[1][0]) < c[3] / 2 + 3 for c in self.pyramids):
                continue
            sx, sy, sz = rng.uniform(1.4, 2.4), rng.uniform(0.8, 1.4), rng.uniform(1.0, 1.8)
            g.box("metal", (p[0], H + sy / 2, p[1]), ((1, 0, 0), (0, 1, 0), (0, 0, 1)), (sx, sy, sz))
            if self.lod == 0:
                g.box("trim", (p[0], H + sy + 0.04, p[1]), ((1, 0, 0), (0, 1, 0), (0, 0, 1)), (sx + 0.1, 0.08, sz + 0.1))
            placed += 1

    # ---- terrasse
    def terrace_parasols(self):
        if not hasattr(self, "entrance"):
            return
        e = self.entrance
        g = self.g
        T, N = e["T"], e["N"]
        if self.lod <= 1:  # dallage de la terrasse : dalle de 46 m sur 13 m devant l'entrée, 12 cm au-dessus du sol, jupe de 60 cm
            centre = add(add(e["pos"], N, 0.0), T, 0.0)
            centre = (centre[0], -0.24, centre[2])
            g.box("metal", add(centre, N, 0.05), (T, (0.0, 1.0, 0.0), N), (46.0, 0.72, 13.0))
        for i, off in enumerate((-18.0, -13.0, -8.5, 8.5, 13.0, 18.0)):
            for row, dist in enumerate((5.5, 10.5)):
                p = add(add(e["pos"], T, off), N, dist - 6.5 + 0.0)
                p = (p[0], 0.0, p[2])
                if any(point_in_poly((p[0], p[2]), l) for l in self.all_loops):
                    continue
                if self.lod == 2:
                    continue
                self.terrace.append([round(p[0], 2), 0.0, round(p[2], 2)])
                if self.lod == 0:
                    g.cylinder("metal", p, 0.025, 2.4, 6)
                    g.cone("fabric", (p[0], 2.2, p[2]), 1.4, 0.45, 12)
                    g.cylinder("metal", p, 0.35, 0.74, 10)
                    g.cylinder("metal", (p[0], 0.0, p[2]), 0.18, 0.04, 8)
                else:
                    g.cone("fabric", (p[0], 2.2, p[2]), 1.4, 0.45, 8)
                    g.cylinder("metal", p, 0.03, 2.2, 4, cap=False)

    def build(self):
        import random
        rng = random.Random(7)
        entrance_done = False
        for kind, H, loops in self.volumes:
            for loop in loops:
                if len(loop) < 3:
                    continue
                # entrée : arête du corps principal la plus longue tournée vers la route
                best = -1
                if kind == "main" and not entrance_done:
                    rp = (self.road["pointXZ"][0] - self.c[0], self.road["pointXZ"][1] - self.c[1])
                    score = []
                    for i in range(len(loop)):
                        a, b = loop[i], loop[(i + 1) % len(loop)]
                        t, n, ln = self.outward(loop, a, b)
                        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
                        to_road = (rp[0] - mid[0], rp[1] - mid[1])
                        d = math.hypot(*to_road)
                        facing = (to_road[0] * n[0] + to_road[1] * n[1]) / max(d, 1e-6)
                        score.append(ln * max(facing, 0.0) ** 2 if ln > 12 and facing > 0.7 else -1)
                    best = max(range(len(loop)), key=lambda i: score[i])
                    entrance_done = True
                for i in range(len(loop)):
                    a, b = loop[i], loop[(i + 1) % len(loop)]
                    if math.hypot(b[0] - a[0], b[1] - a[1]) < 1.0:
                        continue
                    self.wall_edge(a, b, loop, H, kind, i == best)
                area = sum(loop[i][0] * loop[(i + 1) % len(loop)][1] - loop[(i + 1) % len(loop)][0] * loop[i][1] for i in range(len(loop)))
                if area != 0:
                    self.flat_roof(loop, H)
                if kind == "main":
                    self.rooftop_equipment(loop, H, 14 if self.lod == 0 else 8 if self.lod == 1 else 0, rng)
            if kind == "main":
                for centre, axis, along, across, apex in self.pyramids:
                    if across >= 1.5:
                        self.hip_roof(centre, axis, along, across, apex, H)
        self.terrace_parasols()
        return self.g


# ------------------------------------------------------------------ textures procédurales
def textures(name, seed, size):
    """Albédo (sRGB), normale et rugosité (0..1) du matériau `name`."""
    rng = np.random.default_rng(seed)
    w = h = size
    fine = C._periodic_noise(rng, h, w, 0.30, 0.30)
    blob = C._periodic_noise(rng, h, w, 0.03, 0.03)
    wear = C._periodic_noise(rng, h, w, 0.05, 0.01)

    def srgb(lin):
        return C._srgb(np.clip(lin, 0, 1))

    def rgba(lin):
        return np.concatenate([srgb(lin), np.ones(lin.shape[:2] + (1,))], axis=2)

    def normal(hv, s):
        dx = (np.roll(hv, -1, 1) - np.roll(hv, 1, 1)) * 0.5
        dr = (np.roll(hv, -1, 0) - np.roll(hv, 1, 0)) * 0.5
        nn = np.stack([-s * dx, s * dr, np.ones_like(dx)], axis=2)
        nn /= np.linalg.norm(nn, axis=2, keepdims=True)
        return np.concatenate([nn * 0.5 + 0.5, np.ones((h, w, 1))], axis=2)

    def gray(r):
        return np.concatenate([np.repeat(r[..., None], 3, axis=2), np.ones((h, w, 1))], axis=2)

    if name == "wall":   # enduit peint bleu, mouchetis et traînées de pluie
        base = np.array((0.11, 0.17, 0.46))
        lum = 1 + 0.05 * fine + 0.10 * blob - 0.12 * np.clip(wear, 0, 3) * 0.3
        lin = base[None, None, :] * lum[..., None]
        return rgba(lin), normal(0.5 + 0.18 * fine + 0.06 * blob, 2.5), gray(np.clip(0.86 + 0.04 * fine, 0, 1))
    if name == "trim":   # peinture blanche, légèrement patinée
        lin = (0.62 + 0.02 * fine + 0.03 * blob)[..., None] * np.array((1.0, 1.0, 0.97))
        return rgba(lin), normal(0.5 + 0.08 * fine, 1.5), gray(np.clip(0.62 + 0.04 * fine, 0, 1))
    if name == "glass":  # vitrage teinté, dégradé de reflet ; très lisse
        v = ((np.arange(h) + 0.5) / h)[:, None] * np.ones((1, w))
        lin = np.stack([0.018 + 0.03 * v, 0.040 + 0.05 * v, 0.055 + 0.07 * v], axis=2)
        return rgba(lin), normal(np.full((h, w), 0.5), 1.0), gray(np.full((h, w), 0.05))
    if name == "roof":   # bardeaux brun foncé en rangées décalées
        rows = 28
        yy, xx = np.mgrid[0:h, 0:w]
        row = (yy * rows // h)
        col = ((xx * 24 // w) + (row % 2) * 0.5)
        edge = (np.abs((xx * 24 / w + (row % 2) * 0.5) % 1.0 - 0.5) > 0.46) | ((yy * rows / h) % 1.0 < 0.09)
        shade = 0.8 + 0.12 * np.sin(col * 12.9898 + row * 78.233) * 0.5 + 0.04 * fine
        lin = (shade * 0.06)[..., None] * np.array((1.0, 0.62, 0.45))
        lin = np.where(edge[..., None], lin * 0.45, lin)
        return rgba(lin), normal(0.5 + 0.2 * (~edge) + 0.05 * fine, 3.0), gray(np.clip(0.82 + 0.05 * fine, 0, 1))
    if name == "metal":  # tôle et membrane grise
        lin = (0.20 + 0.02 * fine + 0.03 * blob)[..., None] * np.array((1.0, 1.0, 1.02))
        return rgba(lin), normal(0.5 + 0.06 * fine, 1.5), gray(np.clip(0.55 + 0.1 * fine * 0.5, 0, 1))
    # fabric : toile de parasol à bandes crème et bleu
    xx = (np.arange(w) + 0.5) / w
    stripe = (np.floor(xx * 8) % 2)[None, :] * np.ones((h, 1))
    lin = np.where(stripe[..., None] > 0.5, np.array((0.60, 0.58, 0.50)), np.array((0.05, 0.10, 0.30)))
    lin = lin * (1 + 0.04 * fine[..., None])
    weave = 0.5 + 0.15 * np.sin(np.arange(w) * 2.0)[None, :] * np.sin(np.arange(h) * 2.0)[:, None]
    return rgba(lin), normal(weave, 1.5), gray(np.full((h, w), 0.78))


def make_material(name, out_dir):
    mat = bpy.data.materials.new(f"{ASSET}_{name}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = C._principled(mat)
    tex = {}
    for suffix, cs in (("albedo", "sRGB"), ("n", "Non-Color"), ("r", "Non-Color")):
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = C._load_image(os.path.join(out_dir, f"{ASSET}_{name}_{suffix}.png"), f"{ASSET}_{name}_{suffix}", cs)
        tex[suffix] = node
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex["albedo"].outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex["n"].outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(tex["r"].outputs["Color"], bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def to_blender(p):
    return (p[0], -p[2], p[1])


def make_object(name, geo, mats):
    me = bpy.data.meshes.new(name)
    verts, faces, uvs, mat_idx = [], [], [], []
    for mi, m in enumerate(MATERIALS):
        v, f, u = geo.mats[m]
        base = len(verts)
        verts.extend(to_blender(p) for p in v)
        faces.extend([[base + i for i in poly] for poly in f])
        uvs.extend(u)
        mat_idx.extend([mi] * len(f))
    me.from_pydata(verts, [], faces)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for f in uvs for uv in f for c in uv])
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", mat_idx)
    me.update()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# ------------------------------------------------------------------ planche
def render_planche(objs, data, path):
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
    bpy.data.objects["Preview_Ground"].scale = (4, 4, 1)
    scene.camera.data.clip_end = 2000.0
    c = data["centerXZ"]
    u = np.array(data["axisU"])
    w = np.array(data["axisW"])
    road = np.array(data["road"]["pointXZ"]) - np.array(c)
    road = road / np.linalg.norm(road)

    def blender_dir(vx, vz):
        return Vector((vx, -vz, 0.0))

    tmp = os.path.join(tempfile.gettempdir(), "hotel_cell.png")
    debug = os.environ.get("HOTEL_DEBUG_VIEW")  # "x,y,z,cx,cy,cz,lens,lod" en repère Blender : une seule vue (réglage manuel)
    if debug:
        v = [float(x) for x in debug.split(",")]
        cell = C._render_cell(scene, tmp, [objs[int(v[7])]], objs, Vector(v[0:3]), Vector(v[3:6]), v[6], 1280, 720)
        C.write_png(os.path.splitext(path)[0] + "-debug.png", np.concatenate([cell, np.ones((720, 1280, 1), np.float32)], axis=2))
        return
    canvas = np.zeros((1080, 1920, 3), np.float32)
    target = Vector((0, 0, 7.0))
    views = [("face piste", blender_dir(*road), 135.0, 55, 6.0), ("pignon", blender_dir(*w), 125.0, 50, 6.0),
             ("trois quarts", blender_dir(*(0.5 * road + 0.7 * w)).normalized(), 140.0, 55, 12.0)]
    for col, (label, d, dist, lens, eye) in enumerate(views):
        d = d.normalized()
        pos = Vector((d.x * dist, d.y * dist, eye))
        cell = C._render_cell(scene, tmp, [objs[0]], objs, pos, target, lens, 640, 540)
        canvas[0:540, col * 640:(col + 1) * 640] = cell
        C.draw_text(canvas, col * 640 + 12, 10, f"{label} LOD0", 3)
    d = blender_dir(*road).normalized()
    pos60 = Vector((d.x * 60, d.y * 60, 6.0))
    for col, lod in enumerate((1, 2)):
        pos = Vector((d.x * 135, d.y * 135, 6.0))
        cell = C._render_cell(scene, tmp, [objs[lod]], objs, pos, target, 55, 640, 540)
        canvas[540:1080, col * 640:(col + 1) * 640] = cell
        tri = sum(len(p.vertices) - 2 for p in objs[lod].data.polygons)
        C.draw_text(canvas, col * 640 + 12, 550, f"LOD{lod} : {tri} tri", 3)
    cell = C._render_cell(scene, tmp, [objs[0]], objs, pos60, Vector((0, 0, 5.0)), 40, 640, 540)
    canvas[540:1080, 1280:1920] = cell
    tri0 = sum(len(p.vertices) - 2 for p in objs[0].data.polygons)
    C.draw_text(canvas, 1280 + 12, 550, f"60 m LOD0 : {tri0} tri", 3)
    out = np.concatenate([canvas, np.ones((1080, 1920, 1), np.float32)], axis=2)
    C.write_png(path, out)


# ------------------------------------------------------------------ programme
def update_library(out, tri_rows):
    """assets.json : entrée hotel_t7 (avec lodMeters) ; SOURCES.md : lignes hotel_t7."""
    path = os.path.join(out, "assets.json")
    with open(path, encoding="utf-8") as f:
        doc = json.load(f)
    doc["assets"] = [a for a in doc["assets"] if a["id"] != ASSET] + [{"id": ASSET, "file": f"{ASSET}/{ASSET}.glb", "lodMeters": LOD_METERS}]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=2)
        f.write("\n")
    src = os.path.join(out, "SOURCES.md")
    with open(src, encoding="utf-8") as f:
        lines = [ln for ln in f.read().splitlines() if f"{ASSET}/" not in ln]
    rows = [f"| {ASSET}/{ASSET}.glb | maillage généré par tools/content/blender/trackside/hotel.py d'après le relevé géométrique du circuit | CC0 (œuvre du projet) | {DATE} |"]
    for m in MATERIALS:
        for s in ("albedo", "n", "r"):
            rows.append(f"| {ASSET}/{ASSET}_{m}_{s}.png | texture procédurale (bruit périodique, graine fixe), aucun téléchargement | CC0 (œuvre du projet) | {DATE} |")
    while lines and not lines[-1].strip():
        lines.pop()
    with open(src, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines + rows) + "\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--preview", default=None)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = os.path.abspath(args.out)
    t0 = time.time()
    with open(FOOTPRINT, encoding="utf-8") as f:
        data = json.load(f)
    d = os.path.join(out, ASSET)
    os.makedirs(d, exist_ok=True)
    sizes = {"wall": 1024, "trim": 512, "glass": 256, "roof": 1024, "metal": 512, "fabric": 512}
    mats = []
    for i, m in enumerate(MATERIALS):
        alb, nrm, rgh = textures(m, 40 + i, sizes[m])
        for suffix, arr in (("albedo", alb), ("n", nrm), ("r", rgh)):
            C.write_png(os.path.join(d, f"{ASSET}_{m}_{suffix}.png"), arr)
        mats.append(make_material(m, d))
    objs, tris, points = [], [], None
    for lod in range(3):
        hotel = Hotel(data, lod)
        geo = hotel.build()
        tris.append(geo.tris())
        if geo.tris() > BUDGETS[lod]:
            raise BudgetError(f"{ASSET} LOD{lod} : {geo.tris()} triangles, budget {BUDGETS[lod]}")
        objs.append(make_object(f"{ASSET}_lod{lod}", geo, mats))
        if lod == 0:
            points = {"balconies": [[round(b[0] + data["centerXZ"][0], 2), round(data.get("placeY", data["groundY"]) + b[1] + 1.0, 2), round(b[2] + data["centerXZ"][1], 2)] for b in hotel.balconies],
                      "terrace": [[round(t[0] + data["centerXZ"][0], 2), round(data.get("placeY", data["groundY"]) + t[1], 2), round(t[2] + data["centerXZ"][1], 2)] for t in hotel.terrace]}
    C.export_variant(objs, os.path.join(d, f"{ASSET}.glb"))
    # Points de pose dans le dossier du relevé (repère Godot après pose : emprise relevée, yaw 0, sol relevé).
    with open(os.path.join(ROOT, "tools", "content", "trackside", "buildings", f"{ASSET}.points.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(points, f, indent=1)
        f.write("\n")
    update_library(out, tris)
    print(f"[trackside] {ASSET} : triangles {tris} budgets {list(BUDGETS)} balcons {len(points['balconies'])} terrasse {len(points['terrace'])}")
    print(f"[trackside] {ASSET} construction {time.time() - t0:.1f} s")
    if args.preview:
        t1 = time.time()
        render_planche(objs, data, os.path.join(os.path.abspath(args.preview), "hotel-planche.png"))
        print(f"[trackside] planche hôtel {time.time() - t1:.1f} s")


try:
    main()
except BaseException:
    traceback.print_exc()
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(1)
