"""Arbres « HD » à peu de polygones : charpente dessinée par splines, une branche par touffe (rien ne
flotte), rameaux en hexagones ajustés et pliés, mousse espagnole en mèches vrillées, trois niveaux de
détail. L'essence (`species/<id>.py`) fournit la charpente, les trouées, les variantes et le budget.

Les normales des cartes mêlent touffe et couronne et valent pour les deux faces : le rendu du jeu ne
doit pas les retourner au revers (`fixedCardNormals` dans species.json).
"""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

import common as C
import hd_textures as T

UP = Vector((0, 0, 1))

def smooth(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def rand_unit(rnd):
    v = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1)))
    return v.normalized() if v.length > 1e-6 else UP.copy()


def perp(d):
    a = UP if abs(d.z) < 0.9 else Vector((1, 0, 0))
    return d.cross(a).normalized()


# ------------------------------------------------------------------ bois
class Limb:
    def __init__(self, pts, level, parent=None, at=0):
        self.pts, self.level, self.parent, self.at = pts, level, parent, at
        self.rads = [0.0] * len(pts)
        self.p = 0.0  # phase de branche (couche `wind`) : celle de la charpentière racine
        self.fixed = None  # (bw, p) imposé (racines, rameaux), sinon bw suit l'abscisse

    def wind_at(self, ls, i):
        """(poids, phase) du point i ; `ls` = self.lengths()."""
        if self.fixed is not None:
            return self.fixed
        return (ls[i] / ls[-1] if ls[-1] > 1e-9 else 0.0, self.p)

    def lengths(self):
        out = [0.0]
        for i in range(1, len(self.pts)):
            out.append(out[-1] + (self.pts[i] - self.pts[i - 1]).length)
        return out


def catmull(ctrl, step=0.15):
    pts = []
    ext = [ctrl[0] * 2 - ctrl[1]] + ctrl + [ctrl[-1] * 2 - ctrl[-2]]
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        n = max(2, int((p2 - p1).length / step))
        for k in range(n):
            t = k / n
            pts.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    pts.append(ctrl[-1].copy())
    return pts


def sinuate(rnd, pts, amp, freq, floor=None):
    """Ondulations et coudes : bruit perpendiculaire, nul à l'attache."""
    seed = Vector((rnd.uniform(0, 90), rnd.uniform(0, 90), rnd.uniform(0, 90)))
    out, s = [pts[0].copy()], 0.0
    for i in range(1, len(pts)):
        s += (pts[i] - pts[i - 1]).length
        d = (pts[min(i + 1, len(pts) - 1)] - pts[i - 1]).normalized()
        a = perp(d)
        b = d.cross(a)
        n1 = noise.noise(Vector((s * freq, 0.3, 0.7)) + seed)
        n2 = noise.noise(Vector((s * freq, 5.1, 2.9)) + seed)
        n3 = noise.noise(Vector((s * freq * 2.4, 9.4, 4.2)) + seed)
        p = pts[i] + (a * (n1 + 0.45 * n3) + b * (n2 - 0.45 * n3)) * amp * smooth(0.0, 1.6, s)
        if floor is not None:
            p.z = max(p.z, floor)
        out.append(p)
    return out


def assign_radius(limb, r0, r1, power=0.85, collar=0.30, knots=0.09, rnd=None):
    ls = limb.lengths()
    total = ls[-1]
    seed = rnd.uniform(0, 90)
    for i, s in enumerate(ls):
        r = r1 + (r0 - r1) * max(1 - s / total, 0) ** power
        r *= 1 + collar * math.exp(-s / 0.45)
        r *= 1 + knots * noise.noise(Vector((s * 1.9, seed, 0.5))) * 2
        limb.rads[i] = r


def cyl(rho, az, z):
    a = math.radians(az)
    return Vector((rho * math.cos(a), rho * math.sin(a), z))


class Shape:
    """Déformation d'une variante appliquée à la charpente, aux trouées et à la couronne."""

    def __init__(self, v):
        self.rs, self.zs = v.get("radius", 1.0), v.get("height", 1.0)
        self.rot, self.mirror = v.get("rotate", 0.0), v.get("mirror", False)
        self.drop = v.get("drop", ())

    def az(self, a):
        return (180.0 - a if self.mirror else a) + self.rot

    def daz(self, d):
        return -d if self.mirror else d

    def table(self, primaries):
        return [(self.az(az), r0, r1, [(rho * self.rs, z * self.zs, self.daz(d)) for rho, z, d in ctrl], low)
                for k, (az, r0, r1, ctrl, low) in enumerate(primaries) if k not in self.drop]


def build_primaries(rnd, table, params=None):
    """Charpentières et fourches. Clés facultatives de `params` : `sinuate` (amplitude rampantes, autres),
    `fork_elev` (élévation des fourches des non rampantes), `limb_zcap` (hauteur maximale des fourches)."""
    params = params or {}
    amp_low, amp_high = params.get("sinuate", (0.34, 0.38))
    fork_elev = params.get("fork_elev", (15, 55))
    zcap = params.get("limb_zcap", 12.2)
    limbs = []
    for az, r0, r1, ctrl, low in table:
        pts = [cyl(rho, az + daz + (rnd.uniform(-6, 6) if i else 0), z + (rnd.uniform(-0.2, 0.2) if 0 < i else 0))
               for i, (rho, z, daz) in enumerate(ctrl)]
        pts = sinuate(rnd, catmull(pts), amp_low if low else amp_high, 0.75, floor=0.52 if low else None)
        limb = Limb(pts, 1)
        limb.low = low
        assign_radius(limb, r0 * 1.24, r1, power=0.82, rnd=rnd)
        limbs.append(limb)
    forks = []
    for k, limb in enumerate(limbs):
        low = table[k][4]
        ls = limb.lengths()
        side = 1 if rnd.random() < 0.5 else -1
        for s_rel in ((0.34, 0.62) if k % 2 == 0 else (rnd.uniform(0.36, 0.55),)):
            s_rel += rnd.uniform(-0.07, 0.07)
            i = next(i for i, s in enumerate(ls) if s >= s_rel * ls[-1])
            d = (limb.pts[i + 1] - limb.pts[i - 1]).normalized()
            flat = Vector((d.x, d.y, 0)).normalized()
            side = -side
            out = Matrix.Rotation(side * math.radians(rnd.uniform(38, 68)), 3, "Z") @ flat
            elev = math.radians(rnd.uniform(38, 66) if low else rnd.uniform(*fork_elev))
            fd = out * math.cos(elev) + UP * math.sin(elev)
            length = ls[-1] * rnd.uniform(0.30, 0.46)
            p0 = limb.pts[i]
            p1 = p0 + (fd + d).normalized() * length * 0.35
            p2 = p1 + (fd + rand_unit(rnd) * 0.45).normalized() * length * 0.35
            p3 = p2 + (fd + UP * 0.35 + rand_unit(rnd) * 0.5).normalized() * length * 0.30
            for p in (p1, p2, p3):
                p.z = min(p.z, zcap)
            f = Limb(sinuate(rnd, catmull([p0, p1, p2, p3]), 0.22, 1.1), 2, limb, i)
            assign_radius(f, limb.rads[i] * 0.64, 0.04, power=0.9, collar=0.15, rnd=rnd)
            forks.append(f)
    return limbs + forks


# ------------------------------------------------------------------ couronne
class Clump:
    def __init__(self, c, r):
        self.c, self.r = c, r
        self.limb = None
        self.ao = 1.0
        self.tint = (1.0, 1.0, 1.0)


# dôme du feuillage (défauts : chêne de Virginie) ; une essence en remplace des clés par PARAMS["dome"]
DOME = {"rx": 10.5, "ry": 10.1, "z0": 4.5, "rz_up": 8.7, "rz_down": 7.0, "zmax": 13.5, "rmax": 11.6,
        "floor": (6.1, 4.1, 3.0, 10.0, 1.1), "clump_r": (0.90, 1.38), "tip_r": (1.0, 1.3)}


def floor_z(p, shape, dome=DOME):
    """Dessous du feuillage : dégagé près du tronc, retombant à la périphérie."""
    f0, f1, r0, r1, fn = dome["floor"]
    rho = math.hypot(p.x, p.y) / shape.rs
    return (f0 - f1 * smooth(r0, r1, rho) + fn * noise.noise(p * 0.31 + Vector((3.3, 8.1, 1.7)))) * shape.zs


def build_clumps(rnd, wood, hole_table, shape, count, dome=DOME):
    seed = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), rnd.uniform(0, 50)))
    clumps = []

    def free(p, r, k=0.74):
        return all((p - q.c).length > k * (r + q.r) for q in clumps)

    for limb in wood:  # chaque bout de charpentière finit dans une touffe
        p = limb.pts[-1]
        r = rnd.uniform(*dome["tip_r"])
        c = p + (limb.pts[-1] - limb.pts[-4]).normalized() * 0.35 + UP * 0.2
        if free(c, r, 0.45):
            clumps.append(Clump(c, r))
    for limb in wood:  # jupe : bouquets bas portés par le dehors des rampantes
        if limb.level == 1 and limb.low:
            for t, lift in ((0.60, 2.4), (0.68, 1.6), (0.79, 2.6), (0.86, 1.3), (0.93, 2.0), (0.97, -0.1), (1.0, 0.9)):
                p = limb.pts[int(t * (len(limb.pts) - 1))]
                out = Vector((p.x, p.y, 0)).normalized()
                c = p + out * rnd.uniform(0.2, 0.9) + Vector((-out.y, out.x, 0)) * rnd.uniform(-1.1, 1.1) + UP * lift
                r = rnd.uniform(0.85, 1.2)
                c.z = max(c.z, r * 0.9 + 0.5)
                if free(c, r, 0.36):
                    clumps.append(Clump(c, r))
    # trouées franches sur la face visible et les flancs : la charpente se voit au travers
    holes = [(cyl(rho * shape.rs, shape.az(az), z * shape.zs), r) for rho, az, z, r in hole_table]
    tries = 0
    while len(clumps) < count and tries < 60000:
        tries += 1
        d = rand_unit(rnd)
        if d.z < -0.42:
            d.z = -d.z
        inner = rnd.random() < 0.13
        f = rnd.uniform(0.45, 0.72) if inner else 1.0 - 0.24 * rnd.random() ** 1.6
        lobe = 0.89 + 0.44 * noise.noise(d * 2.1 + seed) + 0.14 * noise.noise(d * 4.6 + seed)
        rz = dome["rz_up"] if d.z > 0 else dome["rz_down"]
        zz = math.copysign(abs(d.z) ** 0.86, d.z)
        flat = math.hypot(d.x, d.y) ** -0.14 if abs(d.z) < 0.995 else 1.0  # épaules pleines : dôme large
        p = Vector((d.x * dome["rx"] * flat * f * lobe * (1.0 + 0.04 * d.x) * shape.rs, d.y * dome["ry"] * flat * f * lobe * shape.rs,
                    (dome["z0"] + zz * rz * f * lobe) * shape.zs))
        if p.z < floor_z(p, shape, dome) or p.z > dome["zmax"] * shape.zs or math.hypot(p.x, p.y) > dome["rmax"] * shape.rs:
            continue
        r = rnd.uniform(*dome["clump_r"])
        if not free(p, r, 0.72 if tries < 30000 else 0.60):
            continue
        if noise.noise(p * 0.30 + seed * 1.7) > 0.30 and rnd.random() < 0.85:
            continue
        if any((p - h).length < hr for h, hr in holes):
            continue
        clumps.append(Clump(p, r))
    return clumps


def connect_clumps(rnd, wood, clumps):
    """Relie chaque touffe au bois : une branche sinueuse part du point porteur le plus naturel."""
    nodes = []  # (position, branche, indice)

    def register(limb, first=1):
        for i in range(first, len(limb.pts)):
            nodes.append((limb.pts[i], limb, i))

    for limb in wood:
        register(limb, 2)

    def nearest_dist(c):
        return min((c.c - n[0]).length for n in nodes)

    pending = sorted(clumps, key=nearest_dist)
    branches = []
    for cl in pending:
        pos = np.array([n[0][:] for n in nodes])
        delta = np.array(cl.c[:]) - pos
        dist = np.linalg.norm(delta, axis=1)
        if dist.min() < 0.55:  # le bois traverse déjà la touffe
            _, limb, i = nodes[int(np.argmin(dist))]
            cl.limb, cl.node = limb, i
            continue
        drop = np.clip(-delta[:, 2] / np.maximum(dist, 1e-3), 0, 1)  # branche qui retombe : pénalisée
        rho = np.hypot(pos[:, 0], pos[:, 1])
        inward = np.clip((rho - math.hypot(cl.c.x, cl.c.y)) / np.maximum(dist, 1e-3), 0, 1)
        thick = np.array([n[1].rads[n[2]] if n[1].level < 3 else 0.07 for n in nodes])
        cost = dist * (1 + 0.9 * drop + 0.7 * inward) + np.where(thick < 0.06, 0.8, 0.0) + np.where(pos[:, 2] < 1.0, 1.5, 0)
        _, parent, i = nodes[int(np.argmin(cost))]
        p0, p1 = parent.pts[i], cl.c
        span = (p1 - p0).length
        pd = (parent.pts[min(i + 1, len(parent.pts) - 1)] - parent.pts[i - 1]).normalized()
        side = rand_unit(rnd)
        m1 = p0.lerp(p1, 0.34) + (pd * 0.18 + UP * 0.12 + side * 0.13) * span
        m2 = p0.lerp(p1, 0.70) + (UP * rnd.uniform(0.0, 0.12) - side * 0.10) * span
        pts = catmull([p0.copy(), m1, m2, p1.copy()], 0.2)
        br = Limb(sinuate(rnd, pts, min(0.05 * span, 0.20), 1.1), 3, parent, i)
        br.end = br.pts[-1]
        cl.limb, cl.node = br, len(br.pts) - 1
        cl.c = br.pts[-1].copy()
        branches.append(br)
        register(br, 2)
    return branches


def branch_radii(rnd, branches, clumps):
    """Modèle des tubes : r² d'un tronçon = somme des r² de ce qu'il porte en aval."""
    load = {id(b): [0.0] * len(b.pts) for b in branches}
    for cl in clumps:
        if cl.limb.level == 3:
            load[id(cl.limb)][cl.node] += 1.0
    for br in reversed(branches):  # les filles sont créées après leur porteuse
        total = sum(load[id(br)])
        if br.parent.level == 3:
            load[id(br.parent)][br.at] += total
    for br in branches:
        acc = 0.0
        for i in range(len(br.pts) - 1, -1, -1):
            acc += load[id(br)][i]
            br.rads[i] = 0.046 + 0.060 * max(acc - 0.6, 0.0) ** 0.55
        base_len = br.lengths()
        for i, s in enumerate(base_len):
            br.rads[i] *= 1 + 0.25 * math.exp(-s / 0.3)
        limit = br.parent.rads[br.at] * 0.72
        br.rads = [max(min(r, limit), 0.030) for r in br.rads]
        for i in range(len(br.pts) - 1, -1, -1):  # fuselage en bout
            s = base_len[-1] - base_len[i]
            br.rads[i] *= 0.65 + 0.35 * smooth(0.0, 1.0, s)


def simplify(limb, tol, max_len):
    """Indices des anneaux gardés (Douglas-Peucker) : on ajoute un anneau là où la corde s'écarte du
    tracé (en proportion du rayon) ou s'allonge trop."""
    pts, rads = limb.pts, limb.rads

    def split(i, j):
        if j - i < 2:
            return []
        a, d = pts[i], pts[j] - pts[i]
        l2 = max(d.length_squared, 1e-9)
        worst, k = 0.0, (i + j) // 2
        for m in range(i + 1, j):
            e = (pts[m] - a - d * min(max((pts[m] - a).dot(d) / l2, 0), 1)).length / (tol + 0.34 * rads[m])
            if e > worst:
                worst, k = e, m
        if worst <= 1.0:
            if d.length <= max_len:
                return []
            k = (i + j) // 2
        return split(i, k) + [k] + split(k, j)

    return [0] + split(0, len(pts) - 1) + [len(pts) - 1]


def sides_for(r):
    for lim, n in ((0.065, 3), (0.115, 4), (0.19, 5), (0.30, 6), (0.44, 8), (0.60, 9)):
        if r < lim:
            return n
    return 11


class Geo:
    def __init__(self):
        self.v, self.f, self.uv, self.col, self.n, self.w = [], [], [], [], [], []

    def vert(self, p, n=UP, col=(1, 1, 1), w=(0.0, 0.0)):
        """`w` = (poids de branche bw, phase p) de la couche `wind`."""
        self.w.append(w)
        self.v.append(Vector(p))
        self.n.append(Vector(n))
        self.col.append(col)
        return len(self.v) - 1

    def tri(self, ids, uvs):
        self.f.append(tuple(ids))
        self.uv.append(tuple(uvs))

    def smooth_normals(self, first_v, first_f):
        """Normales lissées d'un tube, couture comprise (sommets confondus par position)."""
        acc = {}
        key = lambda i: (round(self.v[i].x, 4), round(self.v[i].y, 4), round(self.v[i].z, 4))
        for f in self.f[first_f:]:
            a, b, c = (self.v[i] for i in f)
            n = (b - a).cross(c - a)
            for i in f:
                acc[key(i)] = acc.get(key(i), Vector()) + n
        for i in range(first_v, len(self.v)):
            n = acc.get(key(i))
            if n and n.length > 1e-12:
                self.n[i] = n.normalized()


BARK_U, BARK_V = 1.2, 2.4  # mètres couverts par la texture


def stitch(geo, ring_a, ua, va, ring_b, ub, vb):
    """Raccorde deux anneaux de tailles différentes (couture dupliquée : n + 1 sommets)."""
    na, nb = len(ring_a) - 1, len(ring_b) - 1
    i = j = 0
    while i < na or j < nb:
        if j >= nb or (i < na and (i + 1) / na <= (j + 1) / nb + 1e-9):
            geo.tri((ring_a[i], ring_a[i + 1], ring_b[j]), ((ua[i], va), (ua[i + 1], va), (ub[j], vb)))
            i += 1
        else:
            geo.tri((ring_a[i], ring_b[j + 1], ring_b[j]), ((ua[i], va), (ub[j + 1], vb), (ub[j], vb)))
            j += 1


def tube(geo, rnd, limb, keep, shade, pointed=True, side_scale=1.0):
    pts = [limb.pts[i] for i in keep]
    rads = [limb.rads[i] for i in keep]
    m = len(pts)
    ls = limb.lengths()
    tang = [(pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(m)]
    nrm = perp(tang[0])
    first_v, first_f = len(geo.v), len(geo.f)
    rep = max(1, round(math.tau * sum(rads) / m / BARK_U * 1.15))
    v = rnd.uniform(0, 1)
    u0 = rnd.uniform(0, 1)
    twist = rnd.uniform(-0.05, 0.05)
    prev = None
    seed = rnd.uniform(0, 90)
    last = m - 1 if pointed else m
    for i in range(last):
        if i:
            d = (pts[i] - pts[i - 1]).length
            v += d / BARK_V * max(1.0, 0.45 / max(rads[i], 0.12))
            u0 += twist * d
            nrm = nrm - tang[i] * nrm.dot(tang[i])
            nrm = nrm.normalized() if nrm.length > 1e-6 else perp(tang[i])
        bi = tang[i].cross(nrm)
        n = max(3, int(round(sides_for(rads[i]) * side_scale)))
        if prev is not None:
            n = min(n, len(prev[0]) - 1)
        ring, us, radial = [], [], []
        for k in range(n + 1):
            a = math.tau * (k % n) / n
            out = nrm * math.cos(a) + bi * math.sin(a)
            lump = 1 + 0.20 * noise.noise(out * 1.6 + pts[i] * 1.3 + Vector((seed, 0, 0))) if rads[i] > 0.1 else 1.0
            p = pts[i] + out * rads[i] * lump
            ring.append(geo.vert(p, out, shade(p, out, rads[i]), limb.wind_at(ls, keep[i])))
            us.append(u0 + k / n * rep)
        if prev is not None:
            stitch(geo, prev[0], prev[1], prev[2], ring, us, v)
        prev = (ring, us, v)
    if pointed:
        end = pts[-1]
        vv = prev[2] + (end - pts[-2]).length / BARK_V
        tip = geo.vert(end, tang[-1], shade(end, tang[-1], rads[-1]), limb.wind_at(ls, keep[-1]))
        ring, us = prev[0], prev[1]
        for k in range(len(ring) - 1):
            geo.tri((ring[k], ring[k + 1], tip), ((us[k], prev[2]), (us[k + 1], prev[2]), ((us[k] + us[k + 1]) / 2, vv)))
    geo.smooth_normals(first_v, first_f)


# valeurs du chêne de Virginie ; une essence les remplace par les clés `trunk_*` de PARAMS
TRUNK_RINGS = ((-0.3, 1.62, 26), (0.0, 1.50, 26), (0.12, 1.37, 26), (0.30, 1.23, 24), (0.55, 1.13, 22),
               (0.90, 1.08, 20), (1.35, 1.07, 20), (1.80, 1.10, 18), (2.25, 0.98, 16), (2.70, 0.64, 12),
               (3.05, 0.20, 8))
TRUNK_LOD2_ROWS = (0, 3, 6, 9, 10)
TRUNK_LOBES = ((12, 0.50), (76, 0.34), (143, 0.46), (200, 0.62), (258, 0.40), (318, 0.55))
TRUNK_ROOTS = {"min_amp": (0.38, 0.45), "rads": (0.42, 0.28, 0.15, 0.05)}


def trunk_plan(params):
    """Anneaux (hauteur, rayon, côtés), contreforts, racines, inclinaison, sommet et gonflement du tronc.
    `trunk_straight` = (rayon à la base, rayon en haut, hauteur) : tronc droit et dégagé, sans contrefort ni racine."""
    straight = params.get("trunk_straight")
    if straight:
        r0, r1, h = straight
        zs = [h * k / 7 for k in range(8)]
        rings = [(-0.3, r0 * 1.04, 14)] + [(z, r0 + (r1 - r0) * z / h, 14) for z in zs]
        return {"rings": rings, "lod2": (0, 2, 4, 6, 8), "lobes": (), "roots": None, "lean": (0.0, 0.0),
                "top": (0.0, 0.0, h + 0.15), "flare": (0.0, 0.34, 0.0), "noise": params.get("trunk_noise", 0.10)}
    custom = "trunk_rings" in params
    rings = params.get("trunk_rings", TRUNK_RINGS)
    return {"rings": rings,
            "lod2": params.get("trunk_lod2", (0, len(rings) // 4, len(rings) // 2, 3 * len(rings) // 4, len(rings) - 1)
                               if custom else TRUNK_LOD2_ROWS),
            "lobes": params.get("trunk_lobes", TRUNK_LOBES), "roots": params.get("trunk_roots", TRUNK_ROOTS),
            "lean": params.get("trunk_lean", (0.07, -0.03)), "top": params.get("trunk_top", (0.2, -0.09, 3.2)),
            "flare": params.get("trunk_flare", (0.95, 0.34, 0.11)), "noise": params.get("trunk_noise", 0.22)}


def trunk(geo, rnd, shade, shape, lod=0, params=None):
    """Tronc : cannelures, contreforts évasés, départ des charpentières noyé (défauts : chêne de Virginie)."""
    plan = trunk_plan(params or {})
    lobes = [(math.radians(shape.az(a) + rnd.uniform(-9, 9)), amp) for a, amp in plan["lobes"]]
    seed = Vector((rnd.uniform(0, 20), rnd.uniform(0, 20), 0))
    first_v, first_f = len(geo.v), len(geo.f)
    prev = None
    rep = 5
    rows = list(plan["rings"])
    if lod == 1:
        rows = [(z, r, max(8, n // 2)) for z, r, n in rows[::2]]
    elif lod == 2:
        rows = [(rows[i][0], rows[i][1], 7) for i in plan["lod2"]]
    lean, (f_amp, f_len, f_base) = plan["lean"], plan["flare"]
    for z, r, n in rows:
        ring, us = [], []
        for k in range(n + 1):
            a = math.tau * (k % n) / n
            flare = 0.0
            for la, amp in lobes:
                da = math.atan2(math.sin(a - la - 0.12 * z), math.cos(a - la - 0.12 * z))
                flare += amp * math.exp(-(da / 0.24) ** 2)
            f = 1 + flare * (f_amp * math.exp(-max(z, 0) / f_len) + f_base)
            f *= 1 + plan["noise"] * noise.noise(Vector((math.cos(a) * 2.3, math.sin(a) * 2.3, z * 0.9)) + seed)
            centre = Vector((lean[0] * z, lean[1] * z, z))
            out = Vector((math.cos(a), math.sin(a), 0))
            p = centre + out * r * f
            if z < 0:
                p.z = z
            ring.append(geo.vert(p, out, shade(p, out, r)))
            us.append(k / n * rep)
        v = (z + 0.3) / BARK_V
        if prev is not None:
            stitch(geo, prev[0], prev[1], prev[2], ring, us, v)
        prev = (ring, us, v)
    tx, ty, tz = plan["top"]
    top = geo.vert((tx, ty, tz), UP, shade(Vector((0, 0, tz)), UP, 0.3))
    ring, us = prev[0], prev[1]
    for k in range(len(ring) - 1):
        geo.tri((ring[k], ring[k + 1], top), ((us[k], prev[2]), (us[k + 1], prev[2]), ((us[k] + us[k + 1]) / 2, prev[2] + 0.1)))
    geo.smooth_normals(first_v, first_f)
    roots = plan["roots"]
    if not roots:
        return
    # racines : prolongent les plus gros contreforts et plongent dans le sol
    for la, amp in lobes:
        if lod == 2 or amp < roots["min_amp"][0 if lod == 0 else 1]:
            continue
        a = la + rnd.uniform(-0.1, 0.1)
        out = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-out.y, out.x, 0)) * rnd.uniform(-0.35, 0.35)
        pts = [out * 1.10 + UP * 0.52, out * 1.85 + UP * 0.18 + side * 0.4, out * 2.6 + UP * 0.03 + side,
               out * 3.4 - UP * 0.18 + side * 1.3]
        root = Limb(pts, 0)
        root.rads = list(roots["rads"])
        root.fixed = (0.0, 0.0)
        tube(geo, rnd, root, [0, 1, 2, 3] if lod == 0 else [0, 2, 3], shade, side_scale=0.72 if lod == 0 else 0.45)


# ------------------------------------------------------------------ éclairement interne
def sky_visibility(rnd, points, clumps, strength=0.55):
    """Part de ciel vue depuis chaque point, les touffes faisant écran (occlusion cuite en sommets)."""
    centres = np.array([c.c[:] for c in clumps])
    radii = np.array([c.r * 0.80 for c in clumps])
    dirs = []
    while len(dirs) < 40:
        d = rand_unit(rnd)
        if d.z > -0.15:
            dirs.append(d[:])
    dirs = np.array(dirs)
    out = []
    for p in points:
        rel = centres - np.array(p[:])
        along = rel @ dirs.T  # (touffes, directions)
        d2 = (rel * rel).sum(1)[:, None] - along * along
        hit = (along > 0.5) & (d2 < radii[:, None] ** 2)
        trans = (1 - strength) ** hit.sum(0)
        out.append(float(trans.mean()))
    return np.array(out)


# ------------------------------------------------------------------ feuillage
class Crown:
    def __init__(self, shape, params=None):
        params = params or {}
        cz = params.get("crown_centre", 5.6)
        rx, ry, rz = params.get("crown_radii", (12.4, 11.6, 8.8))
        self.centre = Vector((0.0, 0.0, cz * shape.zs))
        self.radii = Vector((rx * shape.rs, ry * shape.rs, rz * shape.zs))
        self.card_k = params.get("card_scale", 1.0)  # taille des rameaux : < 1 pour un buisson

    def depth_normal(self, p):
        d, r = p - self.centre, self.radii
        q = Vector((d.x / r.x, d.y / r.y, d.z / r.z))
        g = Vector((q.x / r.x, q.y / r.y, q.z / r.z))
        return q.length, (g.normalized() if g.length > 1e-6 else UP.copy())


def card_spec(rnd, cl, axis, base, size, cell):
    """Tirages d'un rameau, indépendants du niveau de détail qui le dessinera."""
    roll = perp(axis)
    roll = Matrix.Rotation(rnd.uniform(0, math.tau), 3, axis) @ roll
    # orientation aléatoire, avec un léger biais vers le ciel (nappes de feuillage)
    face = roll
    if face.z < 0:
        face = -face
    view = Vector((cl.c.x, cl.c.y, 0)).normalized() * 0.9 - UP * 0.42  # regard type : sol, hors couronne
    view.normalize()
    for _ in range(2):  # un nouveau tirage si la carte se présente par la tranche
        if abs(face.dot(view)) > 0.34:
            break
        face = Matrix.Rotation(rnd.uniform(0.7, 2.4), 3, axis) @ face
    if face.z < 0:
        face = -face
    face = (face + UP * rnd.uniform(0.0, 0.14))
    face = (face - axis * face.dot(axis)).normalized()
    side = axis.cross(face).normalized()
    fold = math.tan(math.radians(rnd.uniform(28, 46)))
    droop = rnd.uniform(0.05, 0.16)
    mirror = rnd.random() < 0.5
    tint = rnd.uniform(0.93, 1.06)
    return (cl, axis, base, size, cell, face, side, view, fold, droop, mirror, tint)


def emit_card(geo, crown, polys, spec, scale=1.0, quad=False):
    """Hexagone ajusté à la découpe, plié sur sa nervure et un peu retombant (4 triangles), ou rectangle."""
    cl, axis, base, size, cell, face, side, view, fold, droop, mirror, tint = spec
    base = base + axis * (0.5 * size * (1.0 - scale))  # agrandi autour de son milieu : la couronne ne gonfle pas
    size *= scale
    cu, cv = (cell % 2) * 0.5, (cell // 2) * 0.5
    poly = polys[cell]
    if quad:  # niveaux lointains : rectangle englobant, sans pli (2 triangles)
        us, vs = [p[0] for p in poly], [p[1] for p in poly]
        poly = [(min(us), min(vs)), (max(us), min(vs)), (max(us), max(vs)), (min(us), max(vs))]
        fold = 0.0
    ids, uvs = [], []
    for u, v in poly:
        x = (u - 0.5) * (-1 if mirror else 1)
        p = base + axis * (v * size) + side * (x * size) - face * (fold * abs(x) * size) - UP * (droop * v * v * size)
        local = (p - cl.c)
        local = Vector((local.x, local.y, local.z * 1.45))
        ln = local.normalized() if local.length > 1e-5 else UP
        depth, cn = crown.depth_normal(p)
        n = (ln * 0.62 + cn * 0.42 + UP * 0.16).normalized()
        low = Vector((ln.x, ln.y, ln.z)).dot((cn + UP).normalized())
        ao = cl.ao * (0.62 + 0.38 * smooth(-0.8, 0.7, low)) * (0.55 + 0.45 * smooth(0.45, 1.0, depth))
        ao = min(max(ao * tint, 0.0), 1.0)
        ids.append(geo.vert(p, n, tuple(min(ao * t, 1.0) for t in cl.tint), cl.wind))
        uvs.append((cu + u * 0.5, cv + v * 0.5))
    # ordre : base 0, gauche bas 1, gauche haut 2, pointe 3, droite haut 4, droite bas 5
    # face avant (sens des triangles) vers un observateur au sol, hors de la couronne : un moteur glTF
    # standard retourne la normale au revers, on le lui montre le moins possible
    back = face.dot(view) < 0
    for tri in (((0, 1, 2), (0, 2, 3)) if quad else ((0, 3, 2), (0, 2, 1), (0, 5, 4), (0, 4, 3))):
        t = tri if mirror == back else (tri[0], tri[2], tri[1])
        geo.tri([ids[i] for i in t], [uvs[i] for i in t])


def foliage_specs(rnd, crown, clumps, n_cards):
    """Rameaux de chaque touffe : une liste par touffe."""
    weights = np.array([c.r ** 2 * (0.65 + 0.5 * c.ao) for c in clumps])
    exact = weights / weights.sum() * n_cards
    counts = np.floor(exact).astype(int)
    for i in np.argsort(counts - exact)[:n_cards - counts.sum()]:
        counts[i] += 1
    out = []
    for cl, n in zip(clumps, counts):
        specs = []
        out.append(specs)
        _, cn = crown.depth_normal(cl.c)
        golden = math.pi * (3 - math.sqrt(5))
        spin = rnd.uniform(0, math.tau)
        for k in range(n):  # axes répartis en spirale autour de la touffe, aléa par-dessus
            z = 1 - 2 * (k + 0.5) / n
            a = spin + golden * k
            d = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z * 0.75))
            d = (d + rand_unit(rnd) * 0.45 + cn * 0.30).normalized()
            if d.z < -0.55:
                d.z *= 0.4
                d.normalize()
            size = rnd.uniform(1.02, 1.42) * (0.55 + 0.38 * cl.r) * crown.card_k
            start = cl.c + Vector((d.x, d.y, d.z * 0.7)) * cl.r * rnd.uniform(0.02, 0.36)
            axis = (d + rand_unit(rnd) * 0.35).normalized()
            under = cl.c.z < 5.5 or d.z < -0.2
            cell = 3 if rnd.random() < (0.40 if under else 0.07) else rnd.randrange(3)
            specs.append(card_spec(rnd, cl, axis, start - axis * 0.10, size, cell))
    return out


def pick_cards(specs, want):
    """`want` rameaux répartis entre les touffes, pris à intervalles réguliers dans chacune."""
    total = sum(len(s) for s in specs)
    want = min(want, total)
    out, acc, done = [], 0.0, 0
    for s in specs:
        acc += len(s) * want / total
        k = int(round(acc)) - done
        done += k
        out += [s[int((j + 0.5) * len(s) / k)] for j in range(k)]
    return out, total


def clump_twigs(geo, rnd, clumps, shade):
    for cl in clumps:
        br, i = cl.limb, cl.node
        start = br.pts[i]
        for _ in range(2):
            d = (rand_unit(rnd) + UP * 0.2 + (start - br.pts[max(i - 3, 0)]).normalized() * 0.7).normalized()
            tw = Limb([start.copy(), start + d * cl.r * 0.75], 4)
            tw.rads = [min(br.rads[i], 0.040), 0.008]
            tw.fixed = cl.wind
            tube(geo, rnd, tw, [0, 1], shade)


def bare_twigs(geo, rnd, clumps, shade, target):
    """État nu : les cartes de feuillage disparaissent, le budget qu'elles occupaient va aux rameaux fins (fourches
    de deux ordres à partir de chaque touffe) jusqu'à `target` triangles dans `geo`."""
    if not clumps:
        return
    guard = 0
    while len(geo.f) < target and guard < 40:
        guard += 1
        for cl in clumps:
            if len(geo.f) >= target:
                return
            br, i = cl.limb, cl.node
            start = br.pts[i]
            for _ in range(2):
                d = (rand_unit(rnd) + UP * 0.25 + (start - br.pts[max(i - 3, 0)]).normalized() * 0.6).normalized()
                end = start + d * cl.r * rnd.uniform(0.55, 0.95)
                tw = Limb([start.copy(), end], 4)
                tw.rads = [min(br.rads[i], 0.030), 0.006]
                tw.fixed = cl.wind
                tube(geo, rnd, tw, [0, 1], shade)
                for _ in range(2):  # fourche de second ordre
                    d2 = (d + rand_unit(rnd) * 0.9).normalized()
                    sub_tw = Limb([end.copy(), end + d2 * cl.r * rnd.uniform(0.25, 0.45)], 4)
                    sub_tw.rads = [0.007, 0.004]
                    sub_tw.fixed = cl.wind
                    tube(geo, rnd, sub_tw, [0, 1], shade)


# ------------------------------------------------------------------ mousse espagnole
def moss_ribbons(rnd, wood, branches, clumps, widths, vis_fn, n_tufts, band=(2.1, 9.5, 0.35, 3.0, 11.0)):
    """`band` : hauteur mini d'une charpente, hauteur maxi d'une touffe, garde au sol, début et fin de l'atténuation."""
    z_limb, z_clump, z_ground, fade0, fade1 = band
    seed = Vector((rnd.uniform(0, 40), rnd.uniform(0, 40), rnd.uniform(0, 40)))
    cand = []
    for limb in wood + branches:
        ls = limb.lengths()
        for i in range(2, len(limb.pts) - 1, 3):
            if limb.pts[i].z > z_limb and ls[i] > 0.5:
                cand.append((limb.pts[i] - UP * limb.rads[i] * 0.75, 1.35, limb.wind_at(ls, i)))
    for cl in clumps:
        if cl.c.z < z_clump:
            for _ in range(2):
                cand.append((cl.c + Vector((rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), -cl.r * 0.38)), 0.75, cl.wind))
    w = []
    for p, bias, _ in cand:
        field = smooth(-0.10, 0.40, noise.noise(p * 0.17 + seed))  # inégal : paquets et zones nues
        front = 1.0 + 0.5 * smooth(3.0, -6.0, p.y)
        w.append(bias * front * (0.018 + field ** 2.1) * (1.45 - 0.9 * smooth(fade0, fade1, p.z)))
    order = sorted(range(len(cand)), key=lambda i: rnd.random() ** (1.0 / max(w[i], 1e-6)), reverse=True)
    chosen = []
    for i in order:
        if len(chosen) >= n_tufts:
            break
        p = cand[i][0]
        if all((p - q[0]).length > 0.85 for q in chosen):
            chosen.append((p, w[i], cand[i][2]))
    vis = vis_fn([c[0] for c in chosen])
    ribbons = []
    for (p, wt, wind), vs in zip(chosen, vis):
        field = min(wt, 1.0)
        for k in range(rnd.randint(3, 4)):
            top = p + Vector((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2), rnd.uniform(-0.04, 0.08)))
            length = rnd.uniform(0.55, 1.15) + rnd.uniform(0.3, 1.25) * field * (1.0 if k == 0 else 0.45)
            length = min(length, top.z - z_ground)
            if length < 0.3:
                continue
            strip = rnd.randrange(4)
            width = rnd.uniform(0.46, 0.66) * (0.6 + 0.4 * min(length, 1.2))
            az = rnd.uniform(0, math.pi)
            twist = rnd.choice([-1, 1]) * rnd.uniform(0.8, 1.35)
            sway = Vector((rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), 0))
            bright = (0.55 + 0.45 * vs ** 0.5) * rnd.uniform(0.88, 1.0)
            rows = []
            for j, (v, hw) in enumerate(zip((1.0, 0.55, 0.0), (widths[strip][2], widths[strip][1], widths[strip][0]))):
                a = az + twist * j * 0.5
                right = Vector((math.cos(a), math.sin(a), 0))
                c = top - UP * (length * (1 - v)) + sway * (1 - v) ** 1.5 * length
                sh = min(bright * (0.80 + 0.20 * (1 - v)), 1.0)
                rows.append((c, right, hw, v, sh))
            ribbons.append((strip, width, rows, wind))
    return ribbons


def emit_ribbon(geo, ribbon, lod=0):
    """Mèche vrillée en deux tronçons (4 triangles) ; au LOD1, un seul tronçon élargi (2 triangles)."""
    strip, width, rows, wind = ribbon
    if lod:
        mid = rows[1][2] * 0.8
        rows = [(c, right, mid, v, sh) for c, right, _, v, sh in (rows[0], rows[2])]
        width *= 1.35
    made = []
    for c, right, hw, v, sh in rows:
        row = []
        for sgn in (-1, 1):
            q = c + right * (sgn * hw * width)
            out = Vector((q.x, q.y, 0)).normalized()
            n = (out * 0.55 + right * sgn * 0.35 + UP * 0.45).normalized()
            row.append((geo.vert(q, n, (sh * 0.76, sh * 0.78, sh * 0.70), wind), ((strip + 0.5 + sgn * hw) / 4, v * 0.998 + 0.001)))
        made.append(row)
    for j in range(len(made) - 1):
        (a0, ua0), (a1, ua1) = made[j + 1]
        (b0, ub0), (b1, ub1) = made[j]
        for ids, uvs in (((a0, a1, b1), (ua0, ua1, ub1)), ((a0, b1, b0), (ua0, ub1, ub0))):
            p0, p1, p2 = (geo.v[i] for i in ids)
            if (p1 - p0).cross(p2 - p0).dot(Vector((p0.x, p0.y, 0))) < 0:  # face avant vers le dehors
                ids, uvs = (ids[0], ids[2], ids[1]), (uvs[0], uvs[2], uvs[1])
            geo.tri(ids, uvs)


# ------------------------------------------------------------------ matériaux glTF
def image(path, data=False):
    img = bpy.data.images.load(path, check_existing=False)
    img.name = os.path.splitext(os.path.basename(path))[0]
    if data:
        img.colorspace_settings.name = "Non-Color"
    return img


def material(name, color_path, normal_path=None, alpha=False, roughness=0.9, specular=0.3, glow=0.0,
             normal_strength=1.0):
    """Graphe reconnu par l'export glTF : couleur x COLOR_0, normale tangente, MASK à 0,5."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    new = nt.nodes.new
    out, bsdf = new("ShaderNodeOutputMaterial"), new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    tex = new("ShaderNodeTexImage")
    tex.image = image(color_path)
    vcol = new("ShaderNodeVertexColor")
    vcol.layer_name = "ao"
    mix = new("ShaderNodeMix")
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    rgba_in = [s for s in mix.inputs if s.type == "RGBA"]
    mix.inputs[0].default_value = 1.0
    nt.links.new(tex.outputs["Color"], rgba_in[0])
    nt.links.new(vcol.outputs["Color"], rgba_in[1])
    colour = next(s for s in mix.outputs if s.type == "RGBA")
    nt.links.new(colour, bsdf.inputs["Base Color"])
    if alpha:
        cut = new("ShaderNodeMath")
        cut.operation = "GREATER_THAN"
        cut.inputs[1].default_value = 0.5
        nt.links.new(tex.outputs["Alpha"], cut.inputs[0])
        nt.links.new(cut.outputs[0], bsdf.inputs["Alpha"])
        mat.use_backface_culling = False
        mat.surface_render_method = "DITHERED"
    else:
        mat.use_backface_culling = True
    normal_out = None
    if normal_path:
        ntex = new("ShaderNodeTexImage")
        ntex.image = image(normal_path, data=True)
        nmap = new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = normal_strength
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        normal_out = nmap.outputs["Normal"]
    if alpha:
        # revers d'une carte : même normale que la face (à reproduire dans le shader du jeu)
        geo = new("ShaderNodeNewGeometry")
        sign = new("ShaderNodeMath")
        sign.operation = "MULTIPLY_ADD"
        sign.inputs[1].default_value, sign.inputs[2].default_value = -2.0, 1.0
        unflip = new("ShaderNodeVectorMath")
        unflip.operation = "SCALE"
        nt.links.new(geo.outputs["Backfacing"], sign.inputs[0])
        nt.links.new(normal_out if normal_out else geo.outputs["Normal"], unflip.inputs[0])
        nt.links.new(sign.outputs[0], unflip.inputs["Scale"])
        normal_out = unflip.outputs[0]
    if normal_out:
        nt.links.new(normal_out, bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Specular IOR Level"].default_value = specular
    if glow:  # translucidité approchée, exportable : une fraction chaude de la couleur en émission
        warm = new("ShaderNodeMix")
        warm.data_type, warm.blend_type = "RGBA", "MULTIPLY"
        warm.inputs[0].default_value = 1.0
        sockets = [s for s in warm.inputs if s.type == "RGBA"]
        nt.links.new(tex.outputs["Color"], sockets[0])
        sockets[1].default_value = (1.0, 0.92, 0.45, 1.0)
        nt.links.new(next(s for s in warm.outputs if s.type == "RGBA"), bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = glow
    return mat


MATERIALS = {
    "Bark": {"roughness": 0.92, "specular": 0.2, "normal_strength": 1.2},
    "Leaves": {"roughness": 0.60, "specular": 0.12, "glow": 0.15, "normal_strength": 0.8},
    "Moss": {"roughness": 0.95, "specular": 0.05, "glow": 0.07},
}


def make_materials(out_dir, params):
    """Écrit les textures de l'essence dans `out_dir` et crée les matériaux, aux noms lus par le jeu.
    `params["materials"]` remplace les réglages d'un matériau ; sans mousse (`moss_tufts` à 0), pas de `Moss`."""
    use_moss = params.get("moss_tufts", 0) > 0
    meta = T.generate(params["seed"], out_dir, params, use_moss)
    ratio = C.seam_ratio(meta.pop("barkHeight"))
    if ratio > 1.6:
        raise C.BudgetError(f"écorce non raccordable (rapport {ratio:.2f})")
    p = lambda n: os.path.join(out_dir, n + ".png")
    over = params.get("materials", {})
    cfg = lambda name: {**MATERIALS[name], **over.get(name, {})}
    return {
        "Bark": material("Bark", p("bark"), p("bark_n"), **cfg("Bark")),
        "Leaves": material("Leaves", p("leaves"), p("leaves_n"), alpha=True, **cfg("Leaves")),
        "Moss": material("Moss", p("moss"), alpha=True, **cfg("Moss")) if use_moss else None,
        "meta": meta,
    }, ratio


def make_mesh(name, parts):
    verts, faces, uvs, wind, cols, nrms, slots = [], [], [], [], [], [], []
    me = bpy.data.meshes.new(name)
    for slot, (geo, mat) in enumerate(parts):
        off = len(verts)
        verts += [v[:] for v in geo.v]
        faces += [tuple(i + off for i in f) for f in geo.f]
        uvs += [c for f in geo.uv for p in f for c in p]
        wind += [c for f in geo.f for i in f for c in (geo.w[i][0], 1.0 - geo.w[i][1])]  # glTF inverse v : phase en 1 - p
        cols += [c for col in geo.col for c in (col[0], col[1], col[2], 1.0)]
        nrms += [n[:] for n in geo.n]
        slots += [slot] * len(geo.f)
        me.materials.append(mat)
    me.from_pydata(verts, [], faces)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uvs)
    me.uv_layers.new(name="wind").data.foreach_set("uv", wind)  # TEXCOORD_1 : u = poids de branche, v = phase
    col = me.color_attributes.new("ao", "FLOAT_COLOR", "POINT")
    col.data.foreach_set("color", cols)
    me.color_attributes.active_color = me.color_attributes["ao"]
    me.polygons.foreach_set("material_index", slots)
    me.polygons.foreach_set("use_smooth", [True] * len(faces))
    me.normals_split_custom_set_from_vertices(nrms)
    me.update()
    return me


# ------------------------------------------------------------------ variante et niveaux de détail
def build_variant(params, variant, materials, state="leaf"):
    """Les trois niveaux d'une variante. Renvoie (objets LOD0..2, plans). `state` : `leaf` (feuillue) ou `bare` (nue :
    même charpente, même écorce, sans cartes de feuillage ni mousse ; rameaux fins à la place, mêmes budgets)."""
    bare = state == "bare"
    spec = params["variants"][variant]
    shape, seed = Shape(spec), params["seed"] + 101 * variant
    sub = lambda k: random.Random(seed * 1000 + k)  # un flux par étape : retoucher l'une ne change pas les autres
    wood = build_primaries(sub(1), shape.table(params["primaries"]), params)
    clumps = build_clumps(sub(2), wood, params["holes"], shape, params["clumps"], {**DOME, **params.get("dome", {})})
    branches = connect_clumps(sub(3), wood, clumps)
    branch_radii(sub(4), branches, clumps)
    # couche `wind` : phase par charpentière (flux dédié, aucun autre tirage ne bouge), héritée par filles et cartes
    for k, limb in enumerate(wood):
        limb.p = random.Random(seed * 7919 + k).random() if limb.level == 1 else limb.parent.p
    for br in branches:
        br.p = br.parent.p
    for cl in clumps:
        cl.wind = cl.limb.wind_at(cl.limb.lengths(), cl.node)

    rv = sub(5)
    vis = sky_visibility(rv, [c.c for c in clumps], clumps, 0.42)
    lo, hi = np.percentile(vis, 3), np.percentile(vis, 90)
    for cl, v in zip(clumps, vis):
        cl.ao = float(0.50 + 0.50 * min(max((v - lo) / (hi - lo), 0), 1) ** 0.8)
        warm = noise.noise(cl.c * 0.23 + Vector((11.0, 2.0, 7.0))) * 1.4 + rv.uniform(-0.55, 0.55)
        warm = min(max(warm, -1.0), 1.0)
        b = rv.uniform(0.84, 1.0)
        tint = (1.0, 0.99, 0.78) if warm > 0 else (0.89, 0.95, 0.90)
        k = abs(warm)
        cl.tint = tuple(b * (0.93 * (1 - k) + t * k) for t in tint)

    cache = {}
    lichen = params.get("lichen", (0.30, -0.06, 0.48))  # part retirée à chaque canal sur les plaques

    def shade(p, out, r):
        key = (round(p.x * 1.2), round(p.y * 1.2), round(p.z * 1.2))
        if key not in cache:
            cache[key] = float(sky_visibility(random.Random(3), [p], clumps, 0.30)[0])
        ao = 0.52 + 0.48 * min(cache[key] / 0.75, 1.0)
        ao *= 0.60 + 0.40 * smooth(0.0, 1.3, p.z)
        col = [ao, ao, ao]
        # fougères et lichen sur le dos des grosses branches, par plaques
        green = smooth(0.35, 0.85, out.z) * smooth(0.10, 0.28, r) * smooth(-0.1, 0.35, noise.noise(p * 0.85))
        col[0] *= 1 - lichen[0] * green
        col[1] *= 1 - lichen[1] * green
        col[2] *= 1 - lichen[2] * green
        return tuple(min(c, 1.0) for c in col)

    meta, budgets = materials["meta"], params["budgets"]
    ribbons = []
    if params.get("moss_tufts", 0) > 0 and not bare:
        ribbons = moss_ribbons(sub(8), wood, branches, clumps, meta["moss"],
                               lambda pts: sky_visibility(random.Random(4), pts, clumps, 0.35), params["moss_tufts"],
                               params.get("moss_band", (2.1, 9.5, 0.35, 3.0, 11.0)))
    crown = Crown(shape, params)

    def wood_geo(lod):
        rb = sub(6)
        geo = Geo()
        trunk(geo, rb, shade, shape, lod, params)
        for limb in wood:
            low = limb.level == 1 and limb.low
            if lod == 0:
                tube(geo, rb, limb, simplify(limb, 0.045 if low else 0.062, 1.5 if low else 1.9), shade)
            elif lod == 1:
                tube(geo, rb, limb, simplify(limb, 0.16, 3.6), shade, side_scale=0.65)
            elif limb.level == 1:
                tube(geo, rb, limb, simplify(limb, 0.45, 7.0), shade, side_scale=0.4)
        for br in branches:
            if lod == 0:
                tube(geo, rb, br, simplify(br, 0.095, 2.1), shade)
            elif lod == 1 and max(br.rads) >= 0.085:
                tube(geo, rb, br, simplify(br, 0.35, 4.5), shade, side_scale=0.5)
        if lod == 0:
            clump_twigs(geo, sub(7), clumps, shade)
        if bare:  # remplit le budget laissé par le feuillage (±20 % des variantes feuillues)
            bare_twigs(geo, sub(10 + lod), clumps, shade, int(budgets[lod] * 0.93) - 40)
        return geo

    lods, plans, specs = [], [], None
    for lod in range(3):
        wg, mg, lg = wood_geo(lod), Geo(), Geo()
        if lod < 2:
            for ribbon in (ribbons if lod == 0 else ribbons[::4]):
                emit_ribbon(mg, ribbon, lod)
        per_card = 4 if lod == 0 else 2
        n_cards = (budgets[lod] - 40 - len(wg.f) - len(mg.f)) // per_card
        if n_cards <= 0:
            raise C.BudgetError(f"LOD{lod} : le bois et la mousse dépassent le budget {budgets[lod]}")
        if bare:
            cards, scale = [], 1.0
        else:
            if lod == 0:
                specs = foliage_specs(sub(9), crown, clumps, n_cards)
            cards, total = pick_cards(specs, n_cards)
            scale = 1.0 if lod == 0 else (total / len(cards)) ** 0.5 * (1.0 if lod == 1 else 0.95)
            for s in cards:
                emit_card(lg, crown, meta["polys"], s, scale, quad=lod > 0)
        parts = [(wg, materials["Bark"])] if bare else [(wg, materials["Bark"]), (lg, materials["Leaves"]), (mg, materials["Moss"])]
        parts = [p for p in parts if p[1] is not None]
        lods.append([p for p in parts if p[0].f])
        plans.append({"bois": len(wg.f), "cartes": len(cards), "agrandissement": round(scale, 2), "mousse": len(mg.f)})

    objs = []
    for lod, parts in enumerate(lods):
        me = make_mesh(f"hd_v{variant}_LOD{lod}", parts)
        tris = C.mesh_tris(me)
        if tris > budgets[lod]:
            raise C.BudgetError(f"LOD{lod} variante {variant} : {tris} triangles > {budgets[lod]}")
        obj = bpy.data.objects.new(f"v{variant}_LOD{lod}", me)
        bpy.context.scene.collection.objects.link(obj)
        objs.append(obj)
        plans[lod]["tris"] = tris
    pos = np.array([v.co[:] for v in objs[0].data.vertices])
    objs[0]["heightM"] = round(float(pos[:, 2].max()), 2)
    objs[0]["crownRadiusM"] = round(float(np.hypot(pos[:, 0], pos[:, 1]).max()), 2)
    objs[0]["trunkRadiusM"] = params["trunk_radius"]
    return objs, plans
