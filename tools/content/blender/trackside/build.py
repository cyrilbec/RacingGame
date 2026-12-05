"""Bibliothèque d'objets de bord de piste : pneu, lisse de glissière, poteaux (3 niveaux, textures, planche).

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/trackside/build.py -- \
        --out content/trackside [--preview captures]

Géométrie écrite dans le repère GLB (Y haut, +Z vers la piste, mètres) puis convertie en repère Blender.
Textures procédurales (graines fixes) : deux exécutions donnent les mêmes comptes et les mêmes PNG.
Code de sortie non nul si une exception survient ou si un budget de triangles est dépassé.
"""
import argparse
import json
import math
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "vegetation"))

import bmesh  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

import common as C  # noqa: E402

DATE = "2026-12-05"
BUDGETS = {"tyre": (800, 200, 40), "armco_rail": (600, 120, 12), "armco_post": (200, 60, 12), "fence_post": (300, 80, 12),
           "tyre_stack": (28, 28, 28)}
ORDER = ["tyre", "armco_rail", "armco_post", "fence_post", "tyre_stack"]
# Teinte linéaire d'aperçu (la teinte du jeu vient de trackside.json) et hauteur du centre de l'objet pour l'aperçu.
PREVIEW = {"tyre": ((0.07, 0.07, 0.07), 0.0, 0.11), "armco_rail": ((0.6, 0.6, 0.6), 0.55, 0.0),
           "armco_post": ((0.6, 0.6, 0.6), 0.0, 0.5), "fence_post": ((0.5, 0.5, 0.5), 0.0, 0.5),
           "tyre_stack": ((0.07, 0.07, 0.07), 0.0, 0.5)}


class BudgetError(Exception):
    pass


# ------------------------------------------------------------------ géométrie (repère GLB)
def planar_uv(p, n):
    """Projection plane selon l'axe dominant de la normale, 1 m = 1 tuile."""
    ax = max(range(3), key=lambda i: abs(n[i]))
    if ax == 1:
        return (p[0], p[2])
    if ax == 0:
        return (p[2], p[1])
    return (p[0], p[1])


class Geo:
    def __init__(self, uvfn=planar_uv):
        self.v, self.f, self.uv, self.uvfn = [], [], [], uvfn

    def vert(self, p):
        self.v.append(tuple(float(c) for c in p))
        return len(self.v) - 1

    def face(self, idx, uvs=None):
        """Face (tri, quad ou polygone) ; UV explicites ou issus de `uvfn` avec la normale de la face."""
        if uvs is None:
            p = [Vector(self.v[i]) for i in idx]
            n = (p[1] - p[0]).cross(p[2] - p[0])
            n = tuple(n.normalized()) if n.length > 1e-12 else (0, 1, 0)
            uvs = [self.uvfn(self.v[i], n) for i in idx]
        self.f.append(list(idx))
        self.uv.append(list(uvs))

    def tris(self):
        return sum(len(f) - 2 for f in self.f)

    def box(self, c, s):
        cx, cy, cz = c
        hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
        i = [self.vert((cx + sx * hx, cy + sy * hy, cz + sz * hz)) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        # indices : (sx, sy, sz) -> 4*sx' + 2*sy' + sz'
        for quad in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            self.face([i[k] for k in quad])

    def cylinder(self, c, axis, r, h, sides, caps="top", r_top=None, rot=0.0):
        """Cylindre (ou cône tronqué) d'axe x, y ou z, de la base `c` à `c + h·axe`. `caps` : none, top, both."""
        a = {"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}[axis]
        u, w = {"x": ((0, 1, 0), (0, 0, 1)), "y": ((1, 0, 0), (0, 0, 1)), "z": ((1, 0, 0), (0, 1, 0))}[axis]
        r_top = r if r_top is None else r_top

        def ring(t, rad):
            return [self.vert([c[k] + a[k] * h * t + rad * (math.cos(rot + 2 * math.pi * s / sides) * u[k]
                                                         + math.sin(rot + 2 * math.pi * s / sides) * w[k]) for k in range(3)])
                    for s in range(sides)]
        b, t = ring(0, r), ring(1, r_top)
        for s in range(sides):
            s2 = (s + 1) % sides
            self.face([b[s], b[s2], t[s2], t[s]])
        if caps in ("top", "both"):
            ctr = self.vert([c[k] + a[k] * h for k in range(3)])
            top = ring(1, r_top)
            for s in range(sides):
                self.face([ctr, top[s], top[(s + 1) % sides]])
        if caps == "both":
            ctr = self.vert(c)
            bot = ring(0, r)
            for s in range(sides):
                self.face([ctr, bot[(s + 1) % sides], bot[s]])

    def cone(self, c, axis, r, h, sides):
        """Pointe : cône plein d'axe `axis`, de la base `c` (rayon r) au sommet à `c + h·axe`."""
        a = {"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}[axis]
        u, w = {"x": ((0, 1, 0), (0, 0, 1)), "y": ((1, 0, 0), (0, 0, 1)), "z": ((1, 0, 0), (0, 1, 0))}[axis]
        tip = self.vert([c[k] + a[k] * h for k in range(3)])
        ring = [self.vert([c[k] + r * (math.cos(2 * math.pi * s / sides) * u[k] + math.sin(2 * math.pi * s / sides) * w[k])
                           for k in range(3)]) for s in range(sides)]
        for s in range(sides):
            self.face([ring[s], ring[(s + 1) % sides], tip])

    def revolve(self, profile, vs, segs, closed, vend=None):
        """Révolution autour de Y de `profile` [(r, y)] ; `vs` : coordonnée v de chaque point ; `vend` : v du retour (boucle fermée).
        Les sommets sont partagés (pas de couture) ; les UV u vont de 0 à 1 autour de l'axe."""
        n = len(profile)
        ring = [[self.vert((r * math.cos(2 * math.pi * i / segs), y, r * math.sin(2 * math.pi * i / segs))) for r, y in profile]
                for i in range(segs)]
        nseg = n if closed else n - 1
        for k in range(nseg):
            k2 = (k + 1) % n
            v0, v1 = vs[k], (vend if (closed and k2 == 0) else vs[k2])
            for i in range(segs):
                i2 = (i + 1) % segs
                self.face([ring[i][k], ring[i2][k], ring[i2][k2], ring[i][k2]],
                          [(i / segs, v0), ((i + 1) / segs, v0), ((i + 1) / segs, v1), (i / segs, v1)])


def to_blender(p):
    return (p[0], -p[2], p[1])


def make_object(name, geo, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([to_blender(p) for p in geo.v], [], geo.f)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for f in geo.uv for uv in f for c in uv])
    me.materials.append(mat)
    me.update()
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


# ------------------------------------------------------------------ textures procédurales
def _normal(h, s):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
    dr = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
    n = np.stack([-s * dx, s * dr, np.ones_like(dx)], axis=2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return np.concatenate([n * 0.5 + 0.5, np.ones(h.shape + (1,))], axis=2)


def _rgba(lin_rgb):
    return np.concatenate([C._srgb(lin_rgb), np.ones(lin_rgb.shape[:2] + (1,))], axis=2)


def _gray(r):
    return np.concatenate([np.repeat(r[..., None], 3, axis=2), np.ones(r.shape + (1,))], axis=2)


def _smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def steel_textures(seed, w, h, rust):
    """Acier galvanisé : détail neutre de moyenne linéaire voisine de 0,7 (la teinte du jeu multiplie), coulures de saleté en bas
    (v = 0), taches de rouille. Retourne albedo, normale, rugosité et la fraction rouillée."""
    rng = np.random.default_rng(seed)
    blob = C._periodic_noise(rng, h, w, 0.02, 0.02)
    streak = C._periodic_noise(rng, h, w, 0.12, 0.008)
    fine = C._periodic_noise(rng, h, w, 0.35, 0.35)
    scratch = C._periodic_noise(rng, h, w, 0.004, 0.25)
    v = 1.0 - (np.arange(h)[:, None] + 0.5) / h
    low = np.exp(-v * 4.0)
    dirt = np.clip(0.55 * low + 0.12 * streak * low + 0.05 * blob, 0, 1)
    f = 0.55 * blob + 0.35 * streak + 1.1 * low - 0.4
    m = _smooth(f, 1.55 - rust, 1.80 - rust)
    lum = (0.74 + 0.03 * blob + 0.02 * fine) * (1 - 0.30 * dirt)
    lin = lum[..., None] * np.array((1.0, 1.0, 0.97)) * (1 - m[..., None]) \
        + m[..., None] * np.array((0.50, 0.22, 0.09)) * (0.75 + 0.25 * fine[..., None])
    height = 0.5 + 0.10 * fine + 0.08 * scratch + 0.25 * m * (0.5 + 0.5 * fine)
    rough = np.clip(0.42 + 0.30 * dirt + 0.45 * m + 0.03 * fine, 0, 1)
    return _rgba(lin), _normal(height, 4.0), _gray(rough), float(m.mean())


def tyre_textures(seed, w, h, zones):
    """Pneu : `zones` = [(v0, v1, genre)] de la coupe (inner, flat, side, groove, tread) ; sangle en v 0,82 à 0,98.
    Flancs à nervures radiales et filets, bande de roulement striée, sangle tissée ; poussière et frottements."""
    rng = np.random.default_rng(seed)
    fine = C._periodic_noise(rng, h, w, 0.35, 0.35)
    blob = C._periodic_noise(rng, h, w, 0.03, 0.03)
    wear = C._periodic_noise(rng, h, w, 0.02, 0.2)
    u = ((np.arange(w) + 0.5) / w)[None, :]
    v = (1.0 - (np.arange(h)[:, None] + 0.5) / h)
    kind = np.zeros((h, 1), np.int32)  # 0 inner, 1 flat, 2 side, 3 groove, 4 tread, 5 strap
    names = {"inner": 0, "flat": 1, "side": 2, "groove": 3, "tread": 4}
    for v0, v1, g in zones:
        kind[(v >= v0) & (v < v1)] = names[g]
    kind[(v >= 0.82) & (v <= 0.98)] = 5
    kind = np.broadcast_to(kind, (h, w))
    hv = np.zeros((h, w))
    side = kind == 2
    ribs = 0.5 + 0.5 * np.cos(2 * math.pi * u * 56)
    ring_f = 0.5 + 0.5 * np.cos(2 * math.pi * v * 38)
    hv += side * (0.55 * ribs + 0.35 * (ring_f > 0.93))
    tread = (kind == 4) | (kind == 3)
    hv += tread * (0.35 * (0.5 + 0.5 * np.cos(2 * math.pi * (u * 48 + v * 6))) ** 2)
    hv += (kind == 3) * -0.4
    hv += (kind == 5) * (0.35 * (0.5 + 0.5 * np.sin(2 * math.pi * u * 160)) * (0.5 + 0.5 * np.sin(2 * math.pi * v * 120)))
    hv += (kind == 0) * 0.1 * fine
    hv += 0.10 * fine + 0.05 * wear
    dust = np.clip(0.5 * _smooth(blob, 0.2, 1.4) + 0.4 * _smooth(wear, 0.4, 1.6) * ((kind == 4) | (kind == 2)), 0, 1)
    lum = 0.72 + 0.04 * fine + 0.05 * (ribs * side) - 0.08 * (kind == 3) + 0.06 * (kind == 5)
    lin = lum[..., None] * (1 - 0.25 * dust[..., None]) + 0.0
    lin = lin * np.array((1.0, 1.0, 1.0)) + dust[..., None] * np.array((0.20, 0.14, 0.08))
    rough = np.clip(0.80 + 0.12 * dust - 0.10 * (kind == 5) + 0.03 * fine, 0, 1)
    return _rgba(lin), _normal(hv, 3.0), _gray(rough)


def write_set(out_dir, asset, albedo, normal, rough):
    for suffix, arr in (("albedo", albedo), ("n", normal), ("r", rough)):
        C.write_png(os.path.join(out_dir, f"{asset}_{suffix}.png"), arr)


def make_material(asset, out_dir):
    """Matériau d'export : nommé comme l'objet, textures liées par convention <id>_albedo/_n/_r.png (non incorporées)."""
    mat = bpy.data.materials.new(asset)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = C._principled(mat)
    tex = {}
    for suffix, cs in (("albedo", "sRGB"), ("n", "Non-Color"), ("r", "Non-Color")):
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = C._load_image(os.path.join(out_dir, f"{asset}_{suffix}.png"), f"{asset}_{suffix}", cs)
        tex[suffix] = node
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex["albedo"].outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex["n"].outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(tex["r"].outputs["Color"], bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    mat["tex_albedo"] = tex["albedo"].image.name
    return mat


def apply_preview_tint(mat, tint, metal):
    """Aperçu seulement : multiplie l'albédo par la teinte (après l'export, le GLB ne la porte pas)."""
    nt = mat.node_tree
    bsdf = C._principled(mat)
    link = next(lk for lk in nt.links if lk.to_socket == bsdf.inputs["Base Color"])
    src = link.from_socket
    nt.links.remove(link)
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1.0
    mix.inputs[7].default_value = (*tint, 1.0)
    nt.links.new(src, mix.inputs[6])
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = metal


# ------------------------------------------------------------------ pneu
TYRE_LOWER = [(0.205, 0.000, "flat"), (0.268, 0.000, "side"), (0.318, 0.040, "side"), (0.327, 0.072, "groove"),
              (0.319, 0.078, "groove"), (0.319, 0.092, "groove"), (0.327, 0.098, "tread"), (0.327, 0.110, "tread")]
TYRE_H = 0.22


def tyre_profile0():
    lower = [(r, y) for r, y, _ in TYRE_LOWER]
    upper = [(r, TYRE_H - y) for r, y in reversed(lower[:-1])]
    pts = lower + upper
    kinds = [g for _, _, g in TYRE_LOWER[:-1]]
    kinds = [TYRE_LOWER[k + 1][2] for k in range(len(TYRE_LOWER) - 1)]  # genre du segment k -> k+1 (par l'extrémité)
    kinds = kinds + list(reversed(kinds)) + ["inner"]
    return pts, kinds


def arc_v(pts, closed, span=0.8):
    d = [math.dist(pts[i], pts[(i + 1) % len(pts)]) for i in range(len(pts) if closed else len(pts) - 1)]
    total = sum(d)
    vs, acc = [], 0.0
    for x in d:
        vs.append(span * acc / total)
        acc += x
    if not closed:
        vs.append(span)
    return vs


def build_tyre(lod):
    g = Geo()
    pts0, kinds0 = tyre_profile0()
    vs0 = arc_v(pts0, True)
    if lod == 0:
        g.revolve(pts0, vs0, 22, True, 0.8)
        strap = [(0.327, 0.100), (0.335, 0.103), (0.335, 0.117), (0.327, 0.120)]
        g.revolve(strap, [0.82 + 0.16 * k / 3 for k in range(4)], 22, False)
        return g, None
    if lod == 1:
        prof, segs = [(0.205, 0.0), (0.27, 0.0), (0.327, 0.07), (0.327, 0.15), (0.27, 0.22), (0.205, 0.22)], 12
    else:
        prof, segs = [(0.205, 0.0), (0.327, 0.11), (0.205, 0.22)], 6
    vs = [vs0[min(range(len(pts0)), key=lambda k: math.dist(pts0[k], p))] for p in prof]
    g.revolve(prof, vs, segs, True, 0.8)
    return g, None


def tyre_zones():
    pts, kinds = tyre_profile0()
    vs = arc_v(pts, True)
    zones = []
    for k, kd in enumerate(kinds):
        v1 = vs[k + 1] if k + 1 < len(vs) else 0.8
        zones.append((vs[k], v1, kd))
    return zones


# ------------------------------------------------------------------ lisse de glissière
RAIL_L, RAIL_HALF_H, RAIL_D, RAIL_T = 2.0, 0.1555, 0.083, 0.003
RAIL_Y = [-0.1555, -0.1445, -0.1075, -0.0675, -0.0305, 0.0305, 0.0675, 0.1075, 0.1445, 0.1555]
RAIL_Z = [0, 0, RAIL_D, RAIL_D, 0, 0, RAIL_D, RAIL_D, 0, 0]


def rail_uv(p, n):
    return ((p[0] + 1.0) / RAIL_L, (p[1] + RAIL_HALF_H) / (2 * RAIL_HALF_H))


def rail_profile(round_corners):
    """Polyligne (y, z) de la face arrière de la lisse ; coins adoucis (un point chanfreiné par coin) si demandé."""
    pts = list(zip(RAIL_Y, RAIL_Z))
    if not round_corners:
        return pts
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, b, c = pts[i - 1], pts[i], pts[i + 1]
        if abs(a[1] - b[1]) < 1e-9 and abs(b[1] - c[1]) < 1e-9:
            out.append(b)
            continue
        # coin : deux points à 35 % des côtés adjacents
        out.append((b[0] + 0.35 * (a[0] - b[0]), b[1] + 0.35 * (a[1] - b[1])))
        out.append((b[0] + 0.35 * (c[0] - b[0]), b[1] + 0.35 * (c[1] - b[1])))
    out.append(pts[-1])
    return out


def offset_profile(pts, t):
    """Décale la polyligne de t vers +Z le long de la normale moyenne de chaque point."""
    res = []
    for i, (y, z) in enumerate(pts):
        a = pts[max(i - 1, 0)]
        c = pts[min(i + 1, len(pts) - 1)]
        dy, dz = c[0] - a[0], c[1] - a[1]
        ln = math.hypot(dy, dz)
        ny, nz = -dz / ln, dy / ln
        if nz < 0:
            ny, nz = -ny, -nz
        res.append((y + t * ny, z + t * nz))
    return res


def build_rail(lod):
    g = Geo(rail_uv)
    if lod == 2:
        p = [(-RAIL_HALF_H, 0), (-0.077, RAIL_D), (0, 0), (0.077, RAIL_D), (RAIL_HALF_H, 0)]
        ids = [g.vert((1.0, y, z)) for y, z in p]  # un seul côté : face avant en 4 segments, dos plan
        ids0 = [g.vert((-1.0, y, z)) for y, z in p]
        for k in range(4):
            g.face([ids0[k], ids[k], ids[k + 1], ids0[k + 1]])
        g.face([ids0[0], ids0[4], ids[4], ids[0]])
        return g
    back = rail_profile(lod == 0)
    front = offset_profile(back, RAIL_T)
    # sections (x, décalage z) : le dernier 0,2 m est la partie qui recouvre la lisse suivante
    if lod == 0:
        secs = [(-1.0, 0.0), (0.80, 0.0), (0.81, RAIL_T), (1.0, RAIL_T)]
    else:
        secs = [(-1.0, 0.0), (1.0, 0.0)]
    n = len(back)
    bk = [[g.vert((x, y, z + dz)) for y, z in back] for x, dz in secs]
    fr = [[g.vert((x, y, z + dz)) for y, z in front] for x, dz in secs]
    for s in range(len(secs) - 1):
        for k in range(n - 1):
            g.face([fr[s][k], fr[s + 1][k], fr[s + 1][k + 1], fr[s][k + 1]])  # face avant
            g.face([bk[s][k], bk[s][k + 1], bk[s + 1][k + 1], bk[s + 1][k]])  # dos
        for k in (0, n - 1):  # bords haut et bas
            g.face([bk[s][k], bk[s + 1][k], fr[s + 1][k], fr[s][k]])
    for s in (0, len(secs) - 1):  # extrémités
        for k in range(n - 1):
            g.face([bk[s][k], fr[s][k], fr[s][k + 1], bk[s][k + 1]])
    if lod == 0:  # boulons du recouvrement : deux rangées sur les bossages, quatre par rangée
        zt = RAIL_D + RAIL_T + RAIL_T
        for y in (-0.0875, 0.0875):
            for x in (0.83, 0.88, 0.93, 0.98):
                g.cylinder((x, y, zt - 0.001), "z", 0.0105, 0.008, 6, caps="top")
    return g


# ------------------------------------------------------------------ poteaux
def build_armco_post(lod):
    g = Geo()
    if lod == 2:
        g.box((0, 0.5, -0.17), (0.15, 1.0, 0.05))
        return g
    # profilé en C (âme + deux ailes) ouvert vers la piste, entretoise, plaque de tête
    g.box((0, 0.5, -0.1875), (0.15, 1.0, 0.005))
    g.box((-0.0725, 0.5, -0.165), (0.005, 1.0, 0.04))
    g.box((0.0725, 0.5, -0.165), (0.005, 1.0, 0.04))
    g.box((0, 0.55, -0.0775), (0.09, 0.20, 0.155))
    if lod == 1:
        return g
    g.box((0, 0.998, -0.145), (0.17, 0.004, 0.09))  # plaque de tête
    for x in (-0.05, 0.05):
        for z in (-0.17, -0.12):
            g.cylinder((x, 0.995, z), "y", 0.011, 0.008, 6, caps="top", rot=0.3)
    for y in (0.5, 0.6):  # boulons de l'entretoise sur le côté de l'âme
        g.cylinder((0.0, y, -0.1925), "z", 0.011, -0.008, 6, caps="top")
    return g


def build_fence_post(lod):
    g = Geo()
    r = 0.025
    if lod == 2:
        g.cylinder((0, 0, 0), "y", r, 1.0, 4, caps="top")
        return g
    sides = 12 if lod == 0 else 8
    g.cylinder((0, 0, 0), "y", r, 1.0, sides, caps="none")
    g.cone((0, 1.0, 0), "y", r, 0.02, sides)
    ys = (0.12, 0.42, 0.72, 0.96) if lod == 0 else (0.15, 0.55, 0.9)
    for y in ys:
        # bande de serrage ; au niveau de détail 0 : collerette et patte de tension côté piste
        g.cylinder((0, y, 0), "y", r + 0.004, 0.02, 8 if lod == 0 else 8, caps="top" if lod == 0 else "none")
        if lod == 0:
            g.box((0, y + 0.01, r + 0.012), (0.03, 0.012, 0.016))
    if lod == 0:
        g.box((0, 0.54, r + 0.003), (0.012, 0.84, 0.006))  # barre de tension verticale
    return g


def build_tyre_stack(lod):
    """Colonne octogonale (Ø 0,65 m, hauteur 1 m, mise à l'échelle par pile) : un seul niveau répété, 24 triangles, sans fond."""
    g = Geo()
    g.cylinder((0, 0, 0), "y", 0.325, 1.0, 8, caps="top", rot=math.pi / 8)
    return g


def flat_textures(mean_srgb, w=16, h=16):
    """Textures plates de la colonne : albédo = moyenne (en linéaire) de l'albédo du pneu, normale neutre, rugosité des pneus."""
    alb = np.ones((h, w, 4))
    alb[..., :3] = np.asarray(mean_srgb)[None, None, :]
    nrm = np.ones((h, w, 4))
    nrm[..., :3] = (0.5, 0.5, 1.0)
    return alb, nrm, _gray(np.full((h, w), 0.85))


BUILDERS = {"tyre_stack": build_tyre_stack, "tyre": build_tyre, "armco_rail": build_rail, "armco_post": build_armco_post, "fence_post": build_fence_post}


def build_geo(asset, lod):
    r = BUILDERS[asset](lod)
    return r[0] if isinstance(r, tuple) else r


# ------------------------------------------------------------------ planche
def render_planche(objs_by_asset, path):
    """1920x1080 : en haut LOD0 à 2 m, en bas LOD1 à 40 m (focale ×20 : même cadrage)."""
    import tempfile
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            pass
    scene.eevee.taa_render_samples = 32
    C.setup_preview()
    all_objs = [o for objs in objs_by_asset.values() for o in objs]
    for asset, objs in objs_by_asset.items():
        for o in objs:
            apply_preview_tint(o.data.materials[0], PREVIEW[asset][0], 0.0 if asset == "tyre" else 0.35)
            o.location = (0, 0, PREVIEW[asset][1])
    tmp = os.path.join(tempfile.gettempdir(), "trackside_cell.png")
    canvas = np.zeros((1080, 1920, 3), np.float32)
    side = Vector((0.35, -1.0, 0.25)).normalized()
    for col, asset in enumerate(ORDER):
        centre = Vector((0, 0, PREVIEW[asset][1] + PREVIEW[asset][2]))
        lens0 = {"tyre": 70, "armco_rail": 24, "armco_post": 45, "fence_post": 45, "tyre_stack": 35}[asset]
        for row, (lod, dist, lens) in enumerate(((0, 2.0, lens0), (1, 40.0, lens0 * 20))):
            cell = C._render_cell(scene, tmp, [objs_by_asset[asset][lod]], all_objs, centre + side * dist, centre, lens, 480, 540)
            canvas[row * 540:(row + 1) * 540, col * 480:(col + 1) * 480] = cell
            tri = sum(len(p.vertices) - 2 for p in objs_by_asset[asset][lod].data.polygons)
            C.draw_text(canvas, col * 480 + 12, row * 540 + 10, f"LOD{lod} : {tri} tri", 3)
    out = np.concatenate([canvas, np.ones((1080, 1920, 1), np.float32)], axis=2)
    C.write_png(path, out)


# ------------------------------------------------------------------ programme
def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--preview", default=None)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = os.path.abspath(args.out)
    t0 = time.time()
    objs_by_asset, sources = {}, []
    for asset in ORDER:
        d = os.path.join(out, asset)
        os.makedirs(d, exist_ok=True)
        if asset == "tyre":
            alb, nrm, rgh = tyre_textures(11, 1024, 1024, tyre_zones())
            extra = ""
            lin = ((alb[..., :3] + 0.055) / 1.055) ** 2.4
            stack_mean = C._srgb(lin.reshape(-1, 3).mean(axis=0)[None, :])[0]
        elif asset == "tyre_stack":
            alb, nrm, rgh = flat_textures(stack_mean)
            extra = f" albédo moyen {stack_mean.round(3).tolist()}"
        else:
            seed, (w, h), rust = {"armco_rail": (21, (1024, 512), 0.35), "armco_post": (22, (512, 512), 0.30),
                                  "fence_post": (23, (512, 512), 0.20)}[asset]
            alb, nrm, rgh, frac = steel_textures(seed, w, h, rust)
            extra = f" rouille {frac * 100:.1f} %"
        write_set(d, asset, alb, nrm, rgh)
        mat = make_material(asset, d)
        objs, tris = [], []
        for lod in range(3):
            geo = build_geo(asset, lod)
            tris.append(geo.tris())
            if geo.tris() > BUDGETS[asset][lod]:
                raise BudgetError(f"{asset} LOD{lod} : {geo.tris()} triangles, budget {BUDGETS[asset][lod]}")
            objs.append(make_object(f"{asset}_lod{lod}", geo, mat))
        C.export_variant(objs, os.path.join(d, f"{asset}.glb"))
        objs_by_asset[asset] = objs
        print(f"[trackside] {asset} : triangles {tris} budgets {list(BUDGETS[asset])}{extra}")
        sources.append(asset)
    with open(os.path.join(out, "assets.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"schemaVersion": 1, "assets": [{"id": a, "file": f"{a}/{a}.glb"} for a in ORDER]}, f, indent=2)
        f.write("\n")
    rows = []
    for a in ORDER:
        rows.append(f"| {a}/{a}.glb | maillage généré par tools/content/blender/trackside/build.py | CC0 (œuvre du projet) | {DATE} |")
        for s in ("albedo", "n", "r"):
            rows.append(f"| {a}/{a}_{s}.png | texture procédurale (bruit périodique, graine fixe), aucun téléchargement | CC0 (œuvre du projet) | {DATE} |")
    with open(os.path.join(out, "SOURCES.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# Sources de la bibliothèque d'objets de bord de piste\n\n"
                "Aucune ressource externe : géométrie et textures sont générées par `tools/content/blender/trackside/build.py` "
                "(aucune source CC0 téléchargée n'a été jugée utile, textures procédurales cuites). Aucune image du mod.\n\n"
                "| Fichier | Source | Licence | Date |\n|---|---|---|---|\n" + "\n".join(rows) + "\n")
    print(f"[trackside] construction {time.time() - t0:.1f} s")
    if args.preview:
        t1 = time.time()
        render_planche(objs_by_asset, os.path.join(os.path.abspath(args.preview), "trackside-planche.png"))
        print(f"[trackside] planche {time.time() - t1:.1f} s")


if __name__ == "__main__":  # importé par ambiance.py (Geo, textures) : pas d'exécution
    try:
        main()
    except BaseException:
        traceback.print_exc()
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(1)
