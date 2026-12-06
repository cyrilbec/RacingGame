"""Palmiers « HD » (washingtonia, puis sabal) : tronc dessiné (courbure, renflement, cicatrices de gaines),
palmes costapalmées à pétiole et limbe en carte pliée (segments pendants), jupe de palmes sèches, normales
de couronne, occlusion et teinte en couleur de sommet `ao`, trois niveaux de détail, textures calculées.

Une essence (`species/<id>.py`) ne fournit que des données (`PARAMS`) et délègue ici par `make_materials`
et `build_variant`. Repère Blender : Z haut, pied à l'origine. Géométrie et matériaux viennent de `hd_tree`
(`Geo`, `material`, `make_mesh`), les textures de `hd_textures` (`write_png`, `periodic_noise`, `push_pull`).
"""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Vector

import common as C
import hd_textures as T
import hd_tree as H

Z = Vector((0.0, 0.0, 1.0))
ATLAS, CELL = 2048, 1024
BLADE_CELLS = {"green": 0, "green2": 1, "dry": 2}
PETIOLE_CELL = 3
V_SPAN = 1.1  # le limbe occupe y de -0,1 à 1,0 (en rayons de limbe) : v = (y + 0,1) / 1,1

# niveaux de détail : anneaux du tronc, côtés, pétiole (segments, côtés), limbe (fuseaux, bandes en rayon),
# jupe (fuseaux, bandes), une palme sur `stride`, agrandie de `gain`
LODS = (
    {"sides": 16, "pet": (6, 4), "wedges": 22, "bands": (0.30, 0.55, 0.78, 1.0), "skirt": (14, (0.4, 0.7, 1.0)), "stride": 1, "gain": 1.0},
    {"sides": 8, "pet": (2, 3), "wedges": 7, "bands": (1.0,), "skirt": (4, (1.0,)), "stride": 1, "gain": 1.0},
    {"sides": 5, "pet": (1, 3), "wedges": 3, "bands": (1.0,), "skirt": (3, (1.0,)), "stride": 2, "gain": 1.3},
)

DEFAULTS = {
    "theta": 95.0, "blade_r": (1.05, 1.30), "wedge_tex": 30, "pleat": 0.035, "tent": 0.18, "crown_below": 0.8,
    "bark_tex": {"cells": (64, 64), "plate": (170, 160, 142), "gap": (70, 62, 54), "stretch": 1.0},
    "green": ((160, 170, 118), (88, 112, 62), (124, 142, 92)), "green2": ((160, 170, 118), (82, 108, 72), (128, 146, 112)),
    "dry": ((150, 128, 90), (116, 90, 56), (150, 118, 76)),
    "petiole": ((112, 122, 70), (84, 92, 52)),
    "top_tint": (0.80, 0.66, 0.50), "base_tint": (1.0, 1.0, 1.0), "flare": 0.55, "swell": 0.0,
}


def cfg(params):
    return {**DEFAULTS, **params}


# ------------------------------------------------------------------ textures
def _smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def _normal(height, strength):
    """Normale tangente (format OpenGL, +Y vers v croissant) d'un champ de hauteur raccordable ; ligne 0 = v 0."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    dv = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    n = np.stack([-strength * dx, -strength * dv, np.ones_like(dx)], axis=2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def bark_textures(rng, params, w=1024, h=2048):
    """Écorce de palmier : plaques de bases de gaine en quinconce (cicatrices), fibres verticales, bandes de ton.
    Raccordable en u (un tour de tronc) et en v (2 m)."""
    bt = cfg(params)["bark_tex"]
    nx, ny = bt["cells"]
    yy, xx = np.mgrid[0:h, 0:w]
    u, v = (xx + 0.5) / w, (yy + 0.5) / h
    gv = v * ny
    row = np.floor(gv).astype(int) % ny
    fy = gv - np.floor(gv)
    shift = rng.random(ny)
    gu = u * nx + shift[row]
    col = np.floor(gu).astype(int) % nx
    fx = gu - np.floor(gu)
    rand = rng.random((ny, nx))[row, col]
    edge = np.minimum(fx, 1 - fx) * 2
    plate = _smooth(0.0, 0.40, edge) * _smooth(0.0, 0.30 * bt["stretch"], fy) * (1 - _smooth(0.78, 1.0, fy))
    fibre = T.periodic_noise(rng, h, w, 0.22, 0.012)
    band = T.periodic_noise(rng, h, w, 0.015, 0.09)
    grit = T.periodic_noise(rng, h, w, 0.45, 0.45)
    height = plate * (0.62 + 0.38 * rand) + 0.10 * fibre + 0.05 * grit
    height = (height - height.min()) / (height.max() - height.min())
    k = np.clip(plate * (0.82 + 0.30 * rand) + 0.10 * fibre + 0.06 * band, 0, 1.2)[..., None]
    plate_c, gap_c = np.array(bt["plate"], np.float32) / 255.0, np.array(bt["gap"], np.float32) / 255.0
    rgb = gap_c + (plate_c - gap_c) * np.clip(k, 0, 1)
    rgb = np.clip(rgb * (1.0 + 0.06 * band[..., None] + 0.03 * grit[..., None]), 0, 1)
    return rgb, _normal(height, 5.0), height


def blade_cell(rng, kind, params, size=CELL):
    """Un limbe en éventail, vu à plat : apex en bas, rayon 1 ; segments à pointe fendue, filaments, pli central.
    Renvoie (rgb, alpha, hauteur) ; ligne 0 = v 0."""
    c = cfg(params)
    th = math.radians(c["theta"])
    m = c["wedge_tex"]
    yy, xx = np.mgrid[0:size, 0:size]
    u, v = (xx + 0.5) / size, (yy + 0.5) / size
    x, y = (u - 0.5) * 2.0, v * V_SPAN - 0.1
    r = np.hypot(x, y)
    phi = np.arctan2(x, y)
    q = (phi + th) / (2 * th) * m
    s = np.clip(np.floor(q).astype(int), 0, m - 1)
    cc = q - s - 0.5
    dry = kind == "dry"
    rs = rng.uniform(0.26, 0.48, m) if dry else rng.uniform(0.40, 0.62, m)
    re = rng.uniform(0.52, 0.95, m) if dry else rng.uniform(0.84, 1.0, m)
    mid = np.abs((np.arange(m) + 0.5) / m * 2 - 1)
    re = re * (1 - 0.22 * mid ** 3)
    f = (r - rs[s]) / np.maximum(re[s] - rs[s], 1e-3)
    halfw = np.where(f < 0, 0.5, 0.5 * np.clip(1 - 0.88 * np.clip(f, 0, 1) ** 0.85, 0, 1))
    bif = (f > 0.38) & (np.abs(cc) < 0.09 * (f - 0.2) * (1.4 if dry else 1.0))  # pointe fendue en deux
    body = (np.abs(phi) <= th) & (r <= 1.0) & (r > 0.015) & (r <= re[s]) & (np.abs(cc) <= halfw) & ~bif
    tf = rng.random(m) < (0.55 if dry else 0.35)
    tlen = rng.uniform(0.25, 0.7, m)
    side = np.where(cc > 0, 1, -1)
    db = (0.5 - np.abs(cc)) * (2 * th / m) * r * size / 2
    thread = tf[s] & (db <= 1.1) & (f > 0.05) & (f < tlen[s]) & (r < re[s] * 0.98) & (np.abs(phi) <= th) & (side != 0)
    alpha = (body | thread).astype(np.float32)
    pleat = 1 - np.abs(2 * cc)
    shade = 0.60 + 0.40 * np.clip(pleat, 0, 1) ** 0.7
    shade *= 0.93 + 0.07 * np.sin(phi * 260.0 + r * 3.0)
    shade *= 0.90 + 0.20 * rng.random(m)[s]
    shade *= 1.0 + rng.normal(0, 0.02, (size, size))
    a, b, t_ = (np.array(k, np.float32) / 255.0 for k in c[kind if kind != "dry" else "dry"])
    g = np.clip(r, 0, 1)[..., None]
    rgb = np.where(g < 0.18, a + (b - a) * (g / 0.18), b + (t_ - b) * np.clip((g - 0.4) / 0.6, 0, 1) ** 1.4)
    rgb = rgb * np.clip(shade, 0.3, 1.3)[..., None]
    rgb = np.where(thread[..., None] & ~body[..., None], t_ * 1.05, rgb)
    height = np.where(alpha > 0, 0.5 * np.clip(pleat, 0, 1) + 0.15, 0.0)
    return np.clip(rgb, 0, 1), alpha, height


def petiole_cell(rng, params, size=CELL):
    """Pétiole : bandes vertes longitudinales, bords plus sombres (opaque)."""
    c = cfg(params)
    a, b = (np.array(k, np.float32) / 255.0 for k in c["petiole"])
    yy, xx = np.mgrid[0:size, 0:size]
    u = (xx + 0.5) / size
    n = T.periodic_noise(rng, size, size, 0.2, 0.01)
    k = (0.5 + 0.5 * np.cos(u * math.tau * 4))[..., None]
    rgb = np.clip((a + (b - a) * k) * (1 + 0.06 * n[..., None]), 0, 1)
    return rgb, np.ones((size, size), np.float32), 0.5 * k[..., 0]


def make_textures(seed, out_dir, params):
    rng = np.random.default_rng(seed)
    albedo, normal, bark_h = bark_textures(rng, params)
    T.write_png(os.path.join(out_dir, "bark.png"), albedo)
    T.write_png(os.path.join(out_dir, "bark_n.png"), normal)
    color = np.zeros((ATLAS, ATLAS, 4), np.float32)
    nrm = np.zeros((ATLAS, ATLAS, 3), np.float32)
    for kind, i in list(BLADE_CELLS.items()) + [("petiole", PETIOLE_CELL)]:
        rgb, alpha, hgt = petiole_cell(rng, params) if kind == "petiole" else blade_cell(rng, kind, params)
        sl = (slice((i // 2) * CELL, (i // 2 + 1) * CELL), slice((i % 2) * CELL, (i % 2 + 1) * CELL))
        color[sl][..., :3] = T.push_pull(rgb, alpha)
        color[sl][..., 3] = alpha
        n = _normal(hgt, 2.5 if kind != "petiole" else 1.0)
        n[alpha < 0.05] = (0.5, 0.5, 1.0)
        nrm[sl] = n
    T.write_png(os.path.join(out_dir, "fronds.png"), color)
    T.write_png(os.path.join(out_dir, "fronds_n.png"), nrm)
    return bark_h


def make_materials(out_dir, params):
    bark_h = make_textures(params["seed"], out_dir, params)
    ratio = C.seam_ratio(bark_h)
    if ratio > 1.6:
        raise C.BudgetError(f"écorce non raccordable (rapport {ratio:.2f})")
    p = lambda n: os.path.join(out_dir, n + ".png")
    over = params.get("materials", {})
    conf = lambda name: {**H.MATERIALS[name], **over.get(name, {})}
    return {
        "Bark": H.material("Bark", p("bark"), p("bark_n"), **conf("Bark")),
        "Leaves": H.material("Leaves", p("fronds"), p("fronds_n"), alpha=True, **{**conf("Leaves"), "roughness": 0.85}),
        "Moss": None,
    }, ratio


# ------------------------------------------------------------------ tronc
def trunk_profile(c, h, bow, az, ph, p):
    """Fonction t -> (point d'axe, rayon) du tronc."""
    r0, taper = p["trunk_r"], p["taper"]

    def axis(z):
        t = z / h
        off = bow * t * t
        wob = 0.08 * math.sin(math.tau * 1.3 * t + ph) * math.sin(math.pi * min(max(t, 0), 1))
        return Vector((math.cos(az) * off - math.sin(az) * wob, math.sin(az) * off + math.cos(az) * wob, z))

    def radius(z):
        t = z / h
        return r0 * (1 + (taper - 1) * t) * (1 + c["flare"] * math.exp(-max(z, 0.0) / 0.5)) * (1 + c["swell"] * math.sin(math.pi * t))
    return axis, radius


def ring_heights(h, lod):
    if lod == 0:
        zs = [-0.15, 0.0, 0.15, 0.35, 0.65, 1.0]
        step = 0.55
    elif lod == 1:
        zs, step = [-0.1, 0.0, 0.5, 1.5], 2.4
    else:
        zs, step = [-0.1, 1.0], h / 2
    zs = [z for z in zs if z < h - 0.1]  # tronc court (palmier nain) : pas d'anneau au-dessus du sommet
    z = zs[-1] + step
    while z < h - 0.3:
        zs.append(z)
        z += step
    return zs + [h]


def emit_tri(geo, ids, uvs):
    """Face avant tournée vers un observateur au sol, hors de la couronne (sinon le GLB rend gris)."""
    p0, p1, p2 = (geo.v[i] for i in ids)
    gn = (p1 - p0).cross(p2 - p0)
    ctr = (p0 + p1 + p2) / 3
    view = Vector((ctr.x, ctr.y, 0)).normalized() * 0.9 - Z * 0.42 if (ctr.x or ctr.y) else -Z
    if gn.dot(view) < 0:
        ids, uvs = (ids[0], ids[2], ids[1]), (uvs[0], uvs[2], uvs[1])
    geo.tri(ids, uvs)


def build_trunk(geo, rnd, axis, radius, h, lod, tint_fn):
    n = LODS[lod]["sides"]
    zs = ring_heights(h, lod)
    pts = [axis(z) for z in zs]
    m = len(pts)
    prev_n = None
    rings, vv = [], []
    for i, z in enumerate(zs):
        tang = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized()
        if prev_n is None:
            nrm = H.perp(tang)
        else:
            nrm = prev_n - tang * prev_n.dot(tang)
            nrm = nrm.normalized() if nrm.length > 1e-6 else H.perp(tang)
        prev_n = nrm
        bi = tang.cross(nrm)
        r = radius(z)
        ring = []
        v = pts[i].z / 2.0
        for k in range(n + 1):
            a = math.tau * (k % n) / n
            out = nrm * math.cos(a) + bi * math.sin(a)
            ring.append(geo.vert(pts[i] + out * r, out, tint_fn(z)))
        rings.append((ring, v))
    for (ra, va), (rb, vb) in zip(rings, rings[1:]):
        for k in range(n):
            uk, uk1 = k / n, (k + 1) / n
            emit_tri(geo, (ra[k], ra[k + 1], rb[k]), ((uk, va), (uk1, va), (uk, vb)))
            emit_tri(geo, (ra[k + 1], rb[k + 1], rb[k]), ((uk1, va), (uk1, vb), (uk, vb)))
    top = pts[-1]
    ring, v = rings[-1]
    tip = geo.vert(top + Z * 0.15, Z, tint_fn(h))
    for k in range(n):
        emit_tri(geo, (ring[k], ring[k + 1], tip), ((k / n, v), ((k + 1) / n, v), ((k + 0.5) / n, v + 0.1)))
    return pts[-1]


# ------------------------------------------------------------------ palmes
class Frond:
    """Pétiole parabolique P(t) = base + D·L·t - Z·sag·L·t², puis limbe en éventail de rayon R."""

    def __init__(self, base, az, elev, L, R, sag, droop, dry, cell, tint, twist):
        self.base, self.L, self.R, self.sag, self.droop, self.dry, self.cell, self.tint = base, L, R, sag, droop, dry, cell, tint
        e = math.radians(elev)
        self.D = Vector((math.cos(az) * math.cos(e), math.sin(az) * math.cos(e), math.sin(e)))
        self.S0 = Vector((-math.sin(az), math.cos(az), 0.0))
        self.twist = twist

    def P(self, t):
        return self.base + self.D * (self.L * t) - Z * (self.sag * self.L * t * t)

    def T(self, t):
        return (self.D * self.L - Z * (2 * self.sag * self.L * t)).normalized()

    def blade_frame(self):
        d = self.T(1.0)
        s = self.S0 - d * self.S0.dot(d)
        s = s.normalized()
        n = d.cross(s).normalized()
        ca, sa = math.cos(self.twist), math.sin(self.twist)
        return d, s * ca + n * sa, n * ca - s * sa


def make_shade(top, c, p):
    centre = top + Vector((0, 0, -c["crown_below"]))
    rh, rv = p["crown_rh"], p["crown_rv"]

    def shade(v, dry, along):
        d = v - centre
        ln = d.normalized() if d.length > 1e-6 else Z
        if dry:
            return (0.40 + 0.20 * min(along, 1.0),) * 3, Vector((ln.x, ln.y, 0.25)).normalized()
        dist = min(Vector((d.x / rh, d.y / rh, d.z / rv)).length, 1.0)
        ao = (0.62 + 0.38 * dist ** 1.3) * (0.80 + 0.20 * min(along, 1.0))
        g = Vector((d.x / rh ** 2, d.y / rh ** 2, d.z / rv ** 2))
        cn = g.normalized() if g.length > 1e-6 else Z
        return (ao,) * 3, (ln * 0.30 + cn * 0.25 + Z * 0.60).normalized()
    return shade


def add_petiole(geo, fr, shade, lod, p):
    seg, sides = LODS[lod]["pet"]
    r0, r1 = p["petiole_r"] * (0.6 if fr.dry else 1.0), 0.012
    rings = []
    for k in range(seg + 1):
        t = k / seg
        pt = fr.P(t)
        tg = fr.T(t)
        nrm = tg.cross(fr.S0)
        nrm = nrm.normalized() if nrm.length > 1e-4 else Z
        bi = tg.cross(nrm)
        r = r0 + (r1 - r0) * t
        ring = []
        for j in range(sides + 1):
            a = math.tau * (j % sides) / sides
            out = nrm * math.cos(a) + bi * math.sin(a)
            q = pt + out * r
            col, n = shade(q, fr.dry, 0.5)
            ring.append(geo.vert(q, n, tuple(min(x * 1.1, 1.0) for x in col), (fr.L / (fr.L + fr.R) * t, fr.p)))
        rings.append(ring)
    u0, v0 = (PETIOLE_CELL % 2) * 0.5, (PETIOLE_CELL // 2) * 0.5
    for k in range(seg):
        for j in range(sides):
            ua, ub = u0 + 0.5 * j / sides, u0 + 0.5 * (j + 1) / sides
            va, vb = v0 + 0.5 * k / seg, v0 + 0.5 * (k + 1) / seg
            emit_tri(geo, (rings[k][j], rings[k][j + 1], rings[k + 1][j]), ((ua, va), (ub, va), (ua, vb)))
            emit_tri(geo, (rings[k][j + 1], rings[k + 1][j + 1], rings[k + 1][j]), ((ub, va), (ub, vb), (ua, vb)))


def add_blade(geo, rnd, fr, shade, lod, c, scale):
    """Limbe : fuseaux alternativement en crête et en creux, segments qui pendent vers la pointe."""
    plan = LODS[lod]
    nw, bands = plan["skirt"] if fr.dry else (plan["wedges"], plan["bands"])
    th = math.radians(c["theta"])
    R = fr.R * scale
    apex = fr.P(1.0)
    d, s, n = fr.blade_frame()
    cu, cv = (BLADE_CELLS[fr.cell] % 2) * 0.5, (BLADE_CELLS[fr.cell] // 2) * 0.5
    wob = [rnd.uniform(0.65, 1.35) for _ in range(nw + 1)]
    hang = [rnd.uniform(-0.12, 0.12) for _ in range(nw + 1)]

    def vertex(rr, j):
        phi = -th + 2 * th * j / nw
        along = d * math.cos(phi) + s * math.sin(phi)
        rad = rr * R
        sign = 1.0 if j % 2 == 0 else -1.0
        pt = apex + along * rad + n * (sign * c["pleat"] * R * rr + c["tent"] * R * rr * abs(math.sin(phi)) * -0.5)
        mid = abs(phi) / th
        droop = fr.droop * R * rr ** 2.2 * (0.35 + 0.65 * mid) * wob[j] + hang[j] * R * rr * rr
        pt = pt - Z * droop
        x, y = rr * math.sin(phi), rr * math.cos(phi)
        uv = (cu + (0.5 + x / 2) * 0.5, cv + ((y + 0.1) / V_SPAN) * 0.5)
        col, nn = shade(pt, fr.dry, rr)
        bw = min((fr.L + rr * fr.R) / (fr.L + fr.R), 1.0)
        return geo.vert(pt, nn, tuple(min(x_ * k, 1.0) for x_, k in zip(col, fr.tint)), (bw, fr.p)), uv

    ap_v, ap_uv = vertex(0.0, 0)
    ap_ids = []
    prev = None
    for b, rr in enumerate(bands):
        row = [vertex(rr, j) for j in range(nw + 1)]
        if b == 0:
            for j in range(nw):
                emit_tri(geo, (ap_v, row[j][0], row[j + 1][0]), (ap_uv, row[j][1], row[j + 1][1]))
        else:
            for j in range(nw):
                a0, a1, b0, b1 = prev[j], prev[j + 1], row[j], row[j + 1]
                emit_tri(geo, (a0[0], a1[0], b0[0]), (a0[1], a1[1], b0[1]))
                emit_tri(geo, (a1[0], b1[0], b0[0]), (a1[1], b1[1], b0[1]))
        prev = row


def make_fronds(rnd, p, c, top, v):
    """Palmes vivantes en spirale (phyllotaxie 137,5°), de la plus jeune (dressée) à la plus basse, puis la jupe."""
    fronds = []
    n = v.get("nfronds", p["nfronds"])
    cells = ["green", "green2"]
    for i in range(n):
        f = i / max(n - 1, 1)
        az = math.radians(137.5) * i + math.radians(v.get("rotate", 0.0))
        elev = p["elev"][0] + (p["elev"][1] - p["elev"][0]) * f ** 0.85 + rnd.uniform(-4, 4)
        L = (p["L"][0] + (p["L"][1] - p["L"][0]) * f) * rnd.uniform(0.94, 1.06)
        sag = p["sag"][0] + (p["sag"][1] - p["sag"][0]) * f ** 1.1
        droop = v.get("droop", p["droop"])
        droop = droop[0] + (droop[1] - droop[0]) * f
        R = rnd.uniform(*c["blade_r"]) * (0.85 + 0.2 * f)
        b = rnd.uniform(0.86, 1.0)
        old = f > 0.75 and rnd.random() < 0.5
        tint = tuple(b * k for k in ((1.0, 0.93, 0.74) if old else (1.0, 1.0, 1.0)))
        base = top + Vector((math.cos(az), math.sin(az), 0)) * 0.10 - Z * (p["drop"] * f)
        fronds.append(Frond(base, az, elev, L, R, sag, droop, False, rnd.choice(cells), tint, rnd.uniform(-0.2, 0.2)))
    ns, sk = v.get("skirt", p.get("skirt", (0, 0.0)))
    for i in range(ns):
        az = math.radians(137.5) * i + 0.7 + math.radians(v.get("rotate", 0.0))
        base = top + Vector((math.cos(az), math.sin(az), 0)) * 0.20 - Z * (0.25 + rnd.uniform(0, 0.8))
        L = sk * rnd.uniform(0.7, 1.0) * 0.45
        b = rnd.uniform(0.85, 1.05)
        fronds.append(Frond(base, az, rnd.uniform(-80, -66), L, sk * rnd.uniform(0.45, 0.58), 0.04, 0.35, True, "dry",
                            (b, b * 0.98, b * 0.95), rnd.uniform(-0.15, 0.15)))
    return fronds


def build_variant(params, variant, materials):
    """Les trois niveaux d'une variante. Renvoie (objets LOD0..2, plans)."""
    c = cfg(params)
    v = params["variants"][variant]
    seed = params["seed"] + 101 * variant
    sub = lambda k: random.Random(seed * 1000 + k)
    rt = sub(1)
    h = rt.uniform(*v.get("trunk_h", params["trunk_h"]))
    bow = rt.uniform(*v.get("bow", params["bow"]))
    az, ph = rt.uniform(0, math.tau), rt.uniform(0, math.tau)
    axis, radius = trunk_profile(c, h, bow, az, ph, params)
    top = axis(h)

    def tint(z):
        t = min(max((z - 6.0) / (h - 6.0), 0.0), 1.0)
        base = 0.62 + 0.38 * min(max(z / 1.2, 0.0), 1.0)
        return tuple(min(base * (a + (b - a) * t), 1.0) for a, b in zip(c["base_tint"], c["top_tint"]))

    shade = make_shade(top, c, params)
    budgets = params["budgets"]
    objs, plans = [], []
    for lod in range(3):
        plan = LODS[lod]
        bark, leaves = H.Geo(), H.Geo()
        build_trunk(bark, sub(2), axis, radius, h, lod, tint)
        fronds = make_fronds(sub(3), params, c, top, v)
        for k, fr in enumerate(fronds):  # phase par palme (flux dédié), identique à chaque LOD
            fr.p = random.Random(seed * 7919 + k).random()
        live = [f for f in fronds if not f.dry]
        dry = [f for f in fronds if f.dry]
        keep = live[::plan["stride"]] + dry[::plan["stride"]]
        rg = sub(4 + lod)
        for fr in keep:
            add_petiole(leaves, fr, lambda q, dr, al, fr=fr: shade(q, dr, al), lod, params)
            add_blade(leaves, rg, fr, shade, lod, c, plan["gain"])
        parts = [(bark, materials["Bark"]), (leaves, materials["Leaves"])]
        me = H.make_mesh(f"hdp_v{variant}_LOD{lod}", [p for p in parts if p[0].f])
        tris = C.mesh_tris(me)
        if tris > budgets[lod]:
            raise C.BudgetError(f"LOD{lod} variante {variant} : {tris} triangles > {budgets[lod]}")
        obj = bpy.data.objects.new(f"v{variant}_LOD{lod}", me)
        bpy.context.scene.collection.objects.link(obj)
        objs.append(obj)
        plans.append({"tris": tris, "palmes": len(keep)})
    pos = np.array([q.co[:] for q in objs[0].data.vertices])
    objs[0]["heightM"] = round(float(pos[:, 2].max()), 2)
    objs[0]["crownRadiusM"] = round(float(np.hypot(pos[:, 0], pos[:, 1]).max()), 2)
    objs[0]["trunkRadiusM"] = round(float(radius(1.3)), 2)
    return objs, plans
