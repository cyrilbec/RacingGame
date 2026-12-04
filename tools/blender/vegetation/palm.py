"""Palmiers 3D (Blender) : tronc en tube arqué, palmes en rachis + folioles (LOD0), en deux cartes
courbées en V (LOD1) ou en une carte (LOD2), jupe de palmes sèches, textures dessinées avec numpy.

Une essence (`species/<id>.py`) fournit `PARAMS` et `build_parts(rnd, p)` ; tout le reste est ici.
Repère Blender : Z haut, pied à l'origine.
"""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Vector

import common as C

Z = Vector((0.0, 0.0, 1.0))
TAN_FOLD = math.tan(math.radians(15))  # pli central en V de 15°
ATLAS_W, ATLAS_H = 2048, 1024  # 4 colonnes de 512 : carte verte, carte brune, folioles vertes, folioles brunes
LEAFLET_UV_COL, DRY_UV_COL = 2, 3


# ------------------------------------------------------------------ folioles (spécification commune)
def leaflet_specs(L, t0, rb, fan, n, wmul, wmin=0.03):
    """Une moitié (gauche = droite) : (a, angle, t d'attache sur le rachis, longueur, largeur)."""
    half = max(1, n // 2)
    out = []
    for k in range(half):
        a = (k + 0.5) / half
        phi = max(a * fan, 0.1)
        t = t0 + (1 - t0) * (1 - a)
        ll = rb * (0.62 + 0.38 * (1 - a * a))
        dphi, dy = fan / half, (1 - t0) * L / half
        out.append((a, phi, t, ll, max(wmin, wmul * (0.4 * ll * dphi + dy * math.sin(phi)))))
    return out


def card_extent(L, specs):
    """Largeur et longueur (m) de la carte d'une palme de rachis L."""
    half_w = max(ll * math.sin(phi) + w for _, phi, _, ll, w in specs)
    length = max(t * L + ll * math.cos(phi) for _, phi, t, ll, _ in specs)
    return 2 * half_w + 0.1, max(length, L) + 0.1


def _profile(f):
    return 0.42 * np.sqrt(np.clip(f / 0.10, 0, 1)) * np.clip(1 - f, 0, 1) ** 0.6


# ------------------------------------------------------------------ textures
def _normal(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    dr = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    n = np.stack([-strength * dx, strength * dr, np.ones_like(dx)], axis=2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return np.concatenate([n * 0.5 + 0.5, np.ones(height.shape + (1,))], axis=2)


def trunk_textures(kind, rng, w=512, h=1024):
    """Albédo et normale raccordables : `rings` (washingtonia, écorce annelée fine) ou `diamonds`
    (sabal, gaines croisées en losange)."""
    yy, xx = np.mgrid[0:h, 0:w]
    u, v = (xx + 0.5) / w, (h - 1 - yy + 0.5) / h
    pn = C._periodic_noise
    if kind == "rings":
        ring = 0.5 + 0.5 * np.cos(math.tau * (44 * v + 0.10 * pn(rng, h, w, 0.02, 0.004)))
        height = 0.55 * ring ** 0.6 + 0.25 * pn(rng, h, w, 0.18, 0.012) * 0.3 + 0.12 * pn(rng, h, w, 0.4, 0.2) * 0.3
        c0, c1, strength = np.array((0.06, 0.052, 0.042)), np.array((0.27, 0.235, 0.19)), 4.0
    else:
        a, b = 8 * u + 10 * v, 8 * u - 10 * v
        da, db = np.abs(a - np.round(a)), np.abs(b - np.round(b))
        diamond = np.clip(np.minimum(da, db) / 0.20, 0, 1) ** 0.7
        height = 0.7 * diamond + 0.10 * pn(rng, h, w, 0.2, 0.01) + 0.08 * pn(rng, h, w, 0.5, 0.3)
        c0, c1, strength = np.array((0.04, 0.032, 0.025)), np.array((0.22, 0.165, 0.11)), 6.0
    height = (height - height.min()) / (height.max() - height.min())
    lin = c0 + (c1 - c0) * (height[..., None] ** 1.1)
    albedo = np.concatenate([C._srgb(lin), np.ones((h, w, 1))], axis=2)
    return albedo, _normal(height, strength), height


def _leaflet_strip(rng, w, h, col):
    """Une foliole lancéolée à nervure centrale, base en bas (v = 0), pointe en haut."""
    yy, xx = np.mgrid[0:h, 0:w]
    u, v = (xx + 0.5) / w, (h - 1 - yy + 0.5) / h
    d = np.abs(u - 0.5)
    hw = _profile(v)
    inside = d <= hw
    shade = (0.74 + 0.34 * v) * (1 - 0.30 * (d / np.maximum(hw, 1e-3)) ** 2)
    shade *= 0.93 + 0.07 * np.sin(d * w * 0.55) + rng.normal(0, 0.025, (h, w))
    shade = np.where(d < 0.03, shade * 1.32, shade)  # nervure : sert aussi de teinte au rachis
    img = np.zeros((h, w, 4), np.float32)
    for k in range(3):
        img[..., k] = np.where(inside, col[k] * shade, 0)
    img[..., 3] = inside
    return img


def _fan_card(rng, w, h, specs, L, wc, lc, col):
    """Carte d'une palme complète (folioles en éventail de part et d'autre du rachis), v = 0 au pied."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    X = ((xx + 0.5) / w - 0.5) * wc
    Y = (h - yy - 0.5) / h * lc
    img = np.zeros((h, w, 4), np.float32)
    for a, phi, t, ll, wl in sorted(specs, reverse=True):
        for sgn in (-1, 1):
            tint = col * rng.uniform(0.86, 1.12)
            dx, dy = sgn * math.sin(phi), math.cos(phi)
            rx, ry = X, Y - t * L
            s = rx * dx + ry * dy
            p = rx * dy - ry * dx
            f = s / ll
            hw = _profile(np.clip(f, 0, 1)) * wl
            m = (f >= 0) & (f <= 1) & (np.abs(p) <= hw)
            if not m.any():
                continue
            shade = (0.74 + 0.34 * np.clip(f, 0, 1)) * (1 - 0.30 * (np.abs(p) / np.maximum(hw, 1e-3)) ** 2)
            shade = np.where(np.abs(p) < 0.05 * wl, shade * 1.3, shade)
            for k in range(3):
                img[..., k] = np.where(m, tint[k] * shade, img[..., k])
            img[..., 3] = np.where(m, 1.0, img[..., 3])
    rib = (np.abs(X) <= 0.022 * (1 - 0.6 * np.clip(Y / L, 0, 1))) & (Y <= L)
    for k in range(3):
        img[..., k] = np.where(rib, col[k] * 1.1, img[..., k])
    img[..., 3] = np.where(rib, 1.0, img[..., 3])
    return img


def frond_atlas(rng, p, specs, wc, lc):
    """Atlas 2048x1024 : cartes verte et brune, folioles vertes et brunes."""
    green, brown = np.array(p["green"]), np.array(p["dry"])
    L0 = max(p["L"])
    atlas = np.zeros((ATLAS_H, ATLAS_W, 4), np.float32)
    atlas[:, 0:512] = _fan_card(rng, 512, 1024, specs, L0, wc, lc, green)
    atlas[:, 512:1024] = _fan_card(rng, 512, 1024, specs, L0, wc, lc, brown)
    atlas[:, 1024:1536] = _leaflet_strip(rng, 512, 1024, green)
    atlas[:, 1536:2048] = _leaflet_strip(rng, 512, 1024, brown)
    C._bleed(atlas)
    return atlas


def canonical(p):
    L0 = max(p["L"])
    specs = leaflet_specs(L0, p["t0"], p["rb"], math.radians(p["fan"]), p["nleaf"], p["wmul"])
    wc, lc = card_extent(L0, specs)
    return L0, specs, wc, lc


def make_materials(species_id, species_index, out_dir, params):
    rng = np.random.default_rng(1000 * species_index)
    albedo, normal, height = trunk_textures(params["bark"], rng)
    ratio = C.seam_ratio(height)
    if ratio > 1.6:
        raise C.BudgetError(f"écorce non raccordable (rapport {ratio:.2f})")
    C.write_png(os.path.join(out_dir, "bark.png"), albedo)
    C.write_png(os.path.join(out_dir, "bark_n.png"), normal)
    _, specs, wc, lc = canonical(params)
    C.write_png(os.path.join(out_dir, "fronds.png"), frond_atlas(rng, params, specs, wc, lc))
    mats = {
        "Bark": C.bark_material(C._load_image(os.path.join(out_dir, "bark.png"), "bark", "sRGB"),
                                C._load_image(os.path.join(out_dir, "bark_n.png"), "bark_n", "Non-Color")),
        "Leaves": C.card_material("Leaves", C._load_image(os.path.join(out_dir, "fronds.png"), "leaves_fronds", "sRGB"), 0.8),
        "Moss": None,
    }
    return mats, ratio


# ------------------------------------------------------------------ géométrie
def make_trunk(rnd, p):
    h = rnd.uniform(*p["trunk_h"])
    n = int(h / 0.5) + 1
    az, bow = rnd.uniform(0, math.tau), rnd.uniform(*p["bow"])
    ph = rnd.uniform(0, math.tau)
    pts, rads = [], []
    for i in range(n + 1):
        t = i / n
        z = -0.15 + (h + 0.15) * t
        off = bow * t * t
        wob = 0.10 * math.sin(math.tau * 1.3 * t + ph) * math.sin(math.pi * t)
        pts.append(Vector((math.cos(az) * off - math.sin(az) * wob, math.sin(az) * off + math.cos(az) * wob, z)))
        r = p["trunk_r"] * (1 + (p["taper"] - 1) * t) * (1 + 0.4 * max(0.0, 1 - max(z, 0.0) / 0.6) ** 2)
        rads.append(r)
    return C.Branch(0, pts, rads, [Z] * len(pts))


class Frond:
    """Rachis parabolique : P(t) = base + D·L·t - Z·sag·L·t²."""

    def __init__(self, base, az, elev, L, sag, droop, dry):
        self.base, self.L, self.sag, self.droop, self.dry = base, L, sag, droop, dry
        self.t0 = None  # attache des folioles : valeur de l'essence, sauf palme sèche
        e = math.radians(elev)
        self.D = Vector((math.cos(az) * math.cos(e), math.sin(az) * math.cos(e), math.sin(e)))
        self.S0 = Vector((-math.sin(az), math.cos(az), 0.0))

    def P(self, t):
        return self.base + self.D * (self.L * t) - Z * (self.sag * self.L * t * t)

    def T(self, t):
        return (self.D * self.L - Z * (2 * self.sag * self.L * t)).normalized()

    def frame(self, t):
        tt = self.T(t)
        n = tt.cross(self.S0).normalized()
        return tt, n, n.cross(tt).normalized()


def _merge(g, g2):
    off = len(g.v)
    g.v += g2.v
    g.f += [tuple(i + off for i in f) for f in g2.f]
    g.uv += g2.uv
    g.ao += g2.ao
    g.n += g2.n


def _add_quad(g, pts, uv, shade, along):
    base = len(g.v)
    g.f.append((base, base + 1, base + 2, base + 3))
    g.uv += uv
    for q, al in zip(pts, along):
        ao, n = shade(q, al)
        g.v.append(tuple(q))
        g.ao.append(ao)
        g.n.append(tuple(n))


def _uv_col(col, u0, u1, v0, v1):
    return [((col + u0) / 4, v0), ((col + u1) / 4, v0), ((col + u1) / 4, v1), ((col + u0) / 4, v1)]


def add_rachis(g, fr, shade, p):
    m = 8
    pts = [fr.P(k / m) for k in range(m + 1)]
    rads = [max(p["rachis_r"] * (1 - 0.85 * k / m), 0.006) for k in range(m + 1)]
    tg = C.tubes_geo([(C.Branch(1, pts, rads, [Z] * len(pts)), 4)], 1)
    col = DRY_UV_COL if fr.dry else LEAFLET_UV_COL
    tg.uv = [((col + 0.5) / 4, 0.5)] * len(tg.uv)
    for i, q in enumerate(tg.v):
        ao, n = shade(Vector(q), 0.6)
        tg.ao[i] = ao
        tg.n[i] = tuple(n)
    _merge(g, tg)


def add_leaflets(g, fr, specs, shade, rnd):
    col = DRY_UV_COL if fr.dry else LEAFLET_UV_COL
    for _, phi, t, ll, w in specs:
        for sgn in (-1, 1):
            p0 = fr.P(t)
            tt, n, s = fr.frame(t)
            d = tt * math.cos(phi) + s * (sgn * math.sin(phi))
            d = (d + n * (TAN_FOLD * math.sin(phi)) + Z * (-0.25 * fr.droop)).normalized()
            d2 = (d + Z * (-fr.droop * rnd.uniform(0.6, 1.0))).normalized()
            p1 = p0 + d * (ll * 0.5)
            p2 = p1 + d2 * (ll * 0.5)
            wv = n.cross(d)
            if wv.length < 1e-3:
                continue
            wv = wv.normalized() * (w * 0.5)
            off = n * rnd.uniform(-0.004, 0.004)
            a, b, c = p0 + off, p1 + off, p2 + off
            _add_quad(g, [a - wv, a + wv, b + wv, b - wv], _uv_col(col, 0, 1, 0, 0.5), shade, [0.45, 0.45, 0.8, 0.8])
            _add_quad(g, [b - wv, b + wv, c + wv, c - wv], _uv_col(col, 0, 1, 0.5, 1), shade, [0.8, 0.8, 1.0, 1.0])


def add_card(g, fr, wc, lc, segs, halves, shade):
    """Carte courbée le long du rachis ; `halves` : deux moitiés pliées en V (LOD1)."""
    t_end = lc / fr.L
    col = 1 if fr.dry else 0
    xs = (-1, 0, 1) if halves else (-1, 1)
    rows = []
    for k in range(segs + 1):
        t = t_end * k / segs
        pt = fr.P(t)
        _, n, s = fr.frame(t)
        half = wc * 0.5
        rows.append([pt + s * (x * half) + n * (TAN_FOLD * abs(x) * half) - Z * (0.3 * fr.droop * abs(x) * half)
                     for x in xs])
    for k in range(segs):
        for j in range(len(xs) - 1):
            u0, u1 = (xs[j] + 1) / 2, (xs[j + 1] + 1) / 2
            v0, v1 = k / segs, (k + 1) / segs
            _add_quad(g, [rows[k][j], rows[k][j + 1], rows[k + 1][j + 1], rows[k + 1][j]],
                      _uv_col(col, u0, u1, v0, v1), shade, [v0 + 0.2, v0 + 0.2, v1 + 0.2, v1 + 0.2])


def make_shade(top, p):
    centre = top + Vector((0, 0, -0.8))
    rh, rv = p["crown_rh"], p["crown_rv"]

    def shade_for(dry):
        def shade(v, along=1.0):
            d = v - centre
            ln = d.normalized() if d.length > 1e-6 else Z
            if dry:
                return 0.40 + 0.20 * min(along, 1.0), (Vector((ln.x, ln.y, 0.2)).normalized())
            dist = min(Vector((d.x / rh, d.y / rh, d.z / rv)).length, 1.0)
            return (0.5 + 0.5 * dist ** 1.3) * (0.72 + 0.28 * min(along, 1.0)), (ln * 0.5 + Z * 0.5).normalized()
        return shade
    return shade_for(False), shade_for(True)


def make_fronds(rnd, p, top):
    L0 = max(p["L"])
    fronds = []
    n = p["nfronds"]
    for i in range(n):
        f = i / max(n - 1, 1)
        az = math.radians(137.5) * i
        elev = p["elev"][0] + (p["elev"][1] - p["elev"][0]) * f ** 0.85 + rnd.uniform(-4, 4)
        L = (p["L"][0] + (p["L"][1] - p["L"][0]) * f) * rnd.uniform(0.94, 1.06)
        sag = p["sag"][0] + (p["sag"][1] - p["sag"][0]) * f ** 1.1
        droop = p["droop"][0] + (p["droop"][1] - p["droop"][0]) * f
        base = top + Vector((math.cos(az), math.sin(az), 0)) * 0.12 - Z * (p["drop"] * f)
        fronds.append((Frond(base, az, elev, L, sag, droop, False), L / L0))
    ns, sk = p.get("skirt", (0, 0.0))
    for i in range(ns):
        az = math.radians(137.5) * i + 0.7
        base = top + Vector((math.cos(az), math.sin(az), 0)) * 0.2 - Z * (0.3 + rnd.uniform(0, 0.9))
        ls = sk * rnd.uniform(0.85, 1.1)
        fr = Frond(base, az, rnd.uniform(-88, -78), ls, 0.04, 0.35, True)
        fr.t0 = 0.15  # palme sèche : folioles sur toute la longueur, plaquée au tronc
        fronds.append((fr, ls / L0))
    return fronds


def build_parts(rnd, p):
    """{niveau: [(Geo, nom de matériau)]} pour LOD0, LOD1, LOD2 et le tronc (Branch)."""
    trunk = make_trunk(rnd, p)
    top = trunk.pts[-1]
    shade_live, shade_dry = make_shade(top, p)
    fronds = make_fronds(rnd, p, top)
    L0, _, wc0, lc0 = canonical(p)
    fan = math.radians(p["fan"])
    leaf0, leaf1, leaf2 = C.Geo(), C.Geo(), C.Geo()
    for fr, k in fronds:
        shade = shade_dry if fr.dry else shade_live
        specs = leaflet_specs(fr.L, fr.t0 or p["t0"], p["rb"] * k * (0.55 if fr.dry else 1.0), math.radians(60 if fr.dry else p["fan"]),
                              p["nleaf"] // (2 if fr.dry else 1), p["wmul"])
        add_rachis(leaf0, fr, shade, p)
        add_leaflets(leaf0, fr, specs, shade, rnd)
        add_card(leaf1, fr, wc0 * k, lc0 * k, 6 if not fr.dry else 4, True, shade)
        add_card(leaf2, fr, wc0 * k, lc0 * k, 3 if not fr.dry else 2, False, shade)
    return trunk, {0: leaf0, 1: leaf1, 2: leaf2}


def build_variant(module, species_index, variant, materials):
    seed = 1000 * species_index + variant
    rnd = random.Random(seed)
    trunk, leaves = module.build_parts(rnd, module.PARAMS)
    sides, strides = {0: 12, 1: 6, 2: 4}, {0: 1, 1: 2, 2: 4}
    name = module.__name__.split(".")[-1]
    objs, plans = [], []
    for lod in range(3):
        bark = C.tubes_geo([(trunk, sides[lod])], strides[lod])
        me = C.make_mesh(f"{name}_v{variant}_LOD{lod}", [(bark, materials["Bark"]), (leaves[lod], materials["Leaves"])])
        tris = C.mesh_tris(me)
        if tris > C.BUDGETS[lod]:
            raise C.BudgetError(f"LOD{lod} variante {variant} : {tris} triangles > {C.BUDGETS[lod]}")
        obj = bpy.data.objects.new(f"v{variant}_LOD{lod}", me)
        bpy.context.scene.collection.objects.link(obj)
        objs.append(obj)
        plans.append({"tris": tris})
    allv = np.array([v.co[:] for v in objs[0].data.vertices])
    z = [q.z for q in trunk.pts]
    r_trunk = trunk.rads[min(range(len(z)), key=lambda i: abs(z[i] - 1.3))]
    objs[0]["heightM"] = round(float(allv[:, 2].max()), 2)
    objs[0]["crownRadiusM"] = round(float(np.hypot(allv[:, 0], allv[:, 1]).max()), 2)
    objs[0]["trunkRadiusM"] = round(float(r_trunk), 2)
    return objs, plans
