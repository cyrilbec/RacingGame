"""Textures des arbres « HD » (hd_tree.py), entièrement générées par script (numpy, graine fixe).

Convention des tableaux : ligne 0 = bas de l'image (v = 0), comme Blender ; le PNG est retourné à
l'écriture. Normales tangentes au format OpenGL (+Y vers v croissant), celui de glTF.
"""
import math
import os
import struct
import zlib

import numpy as np

ATLAS = 2048
CELL = ATLAS // 2


def write_png(path, arr):
    a = (np.clip(arr[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, c = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))

    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if c == 4 else 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 7)) + chunk(b"IEND", b""))


def periodic_noise(rng, h, w, sx, sy):
    spec = np.fft.fft2(rng.normal(size=(h, w)))
    fy, fx = np.fft.fftfreq(h)[:, None], np.fft.fftfreq(w)[None, :]
    out = np.fft.ifft2(spec * np.exp(-((fx / sx) ** 2 + (fy / sy) ** 2))).real
    return (out / out.std()).astype(np.float32)


def push_pull(rgb, alpha):
    """Étend la couleur des pixels opaques sous le transparent (pas de liseré aux mipmaps)."""
    levels = [(rgb * alpha[..., None], alpha.copy())]
    while levels[-1][1].shape[0] > 1:
        c, a = levels[-1]
        h, w = a.shape
        c = c.reshape(h // 2, 2, w // 2, 2, 3).sum(axis=(1, 3))
        a = a.reshape(h // 2, 2, w // 2, 2).sum(axis=(1, 3))
        k = np.minimum(1.0, 1.0 / np.maximum(a, 1e-6))
        levels.append((c * k[..., None], a * k))
    c, a = levels[-1]
    col = c / np.maximum(a, 1e-6)[..., None]
    for c, a in reversed(levels[:-1]):
        up = np.repeat(np.repeat(col, 2, axis=0), 2, axis=1)
        col = c + up * (1 - a)[..., None]
    return col


# ------------------------------------------------------------------ rameaux
def _s(*rgb):
    return np.array(rgb, np.float32) / 255.0


TOP = [_s(47, 62, 28), _s(60, 77, 33), _s(74, 92, 41), _s(94, 110, 52)]
TOP_W = [0.25, 0.37, 0.27, 0.11]
UNDER = [_s(103, 115, 87), _s(120, 131, 101), _s(138, 147, 117)]
TWIG = _s(84, 71, 57)

# réglages du chêne de Virginie ; une essence les remplace par les clés de PARAMS["textures"]
TEX = {
    "top": TOP, "top_w": TOP_W, "under": UNDER, "twig": TWIG,
    "rib_top": _s(128, 140, 76), "rib_under": _s(160, 164, 122),
    "leaf_length": (64, 98), "leaf_aspect": (0.38, 0.50), "leaf_shape": (2.2, 0.13),  # exposant du bord, obovale
    "under_share": (0.07, 0.14, 0.20, 0.62),  # part de revers de chacun des quatre rameaux
    "bark_cells": ((15, 4), (19, 22)),  # crêtes verticales, fentes transversales
    "bark_stops": (0.0, 0.22, 0.5, 0.75, 1.0),
    "bark_colors": ((34, 29, 25), (49, 43, 37), (66, 59, 52), (82, 76, 68), (104, 99, 91)),
    "bark_warm": (0.025, 0.010, -0.003), "bark_lichen": (0.50, 0.53, 0.43),
}


class Canvas:
    def __init__(self, size):
        self.rgb = np.zeros((size, size, 3), np.float32)
        self.a = np.zeros((size, size), np.float32)
        self.n = np.zeros((size, size, 3), np.float32)
        self.n[..., 2] = 1.0

    def window(self, cx, cy, r):
        s = self.a.shape[0]
        x0, x1 = max(int(cx - r), 0), min(int(cx + r) + 2, s)
        y0, y1 = max(int(cy - r), 0), min(int(cy + r) + 2, s)
        if x0 >= x1 or y0 >= y1:
            return None
        ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        return (slice(y0, y1), slice(x0, x1)), xs - cx, ys - cy

    def over(self, sl, cov, rgb, nrm):
        k = cov[..., None]
        self.rgb[sl] = self.rgb[sl] * (1 - k) + rgb * k
        self.n[sl] = self.n[sl] * (1 - k) + nrm * k
        self.a[sl] = self.a[sl] + cov * (1 - self.a[sl])

    def shade(self, sl, cov, amount):
        self.rgb[sl] *= (1 - amount * cov)[..., None]

    def segment(self, p0, p1, r0, r1, col):
        mid = (p0 + p1) * 0.5
        half = float(np.linalg.norm(p1 - p0)) * 0.5
        win = self.window(mid[0], mid[1], half + max(r0, r1) + 2)
        if win is None:
            return
        sl, dx, dy = win
        d = p1 - p0
        l2 = max(float(d @ d), 1e-6)
        px, py = dx + mid[0] - p0[0], dy + mid[1] - p0[1]
        t = np.clip((px * d[0] + py * d[1]) / l2, 0, 1)
        ex, ey = px - t * d[0], py - t * d[1]
        dist = np.hypot(ex, ey)
        r = r0 + (r1 - r0) * t
        cov = np.clip(r - dist + 0.5, 0, 1)
        nx, ny = ex / np.maximum(r, 1e-3), ey / np.maximum(r, 1e-3)
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0.05, 1))
        nrm = np.stack([nx, ny, nz], -1)
        rgb = col * (0.75 + 0.35 * nz)[..., None]
        self.over(sl, cov, rgb, nrm)

    def leaf(self, cx, cy, ang, length, width, col, rib, tilt, cup, light, shape=(2.2, 0.13)):
        half = length * 0.5
        c, s = math.cos(ang), math.sin(ang)
        off = 7.0  # ombre portée sur les feuilles du dessous
        win = self.window(cx + off * 0.3, cy - off, half + 3)
        if win is not None:
            sl, dx, dy = win
            u, v = (dx * c + dy * s) / half, -dx * s + dy * c
            w = width * 0.5 * np.sqrt(np.clip(1 - u * u, 0, 1))
            self.shade(sl, np.clip((w - np.abs(v)) / 5 + 0.5, 0, 1) * (np.abs(u) < 1), 0.30)
        win = self.window(cx, cy, half + 3)
        if win is None:
            return
        sl, dx, dy = win
        u, v = (dx * c + dy * s) / half, -dx * s + dy * c
        w = width * 0.5 * np.sqrt(np.clip(1 - np.abs(u) ** shape[0], 0, 1)) * (1 + shape[1] * u)  # elliptique, un peu obovale
        cov = np.clip(w - np.abs(v) + 0.5, 0, 1) * np.clip((1 - np.abs(u)) * half + 0.5, 0, 1)
        if not cov.any():
            return
        q = v / np.maximum(w, 1.0)
        veins = np.clip(np.sin((u * half - np.abs(v) * 1.3) * 0.55) * 6 - 5, 0, 1) * (np.abs(q) < 0.8)
        f = light * (1.0 + 0.10 * np.sign(q) * (1 - np.abs(q))) * (0.93 + 0.09 * u) * (1 - 0.14 * np.abs(q) ** 3)
        rgb = col * f[..., None]
        mid = np.clip(1.5 * (1 - 0.6 * (u * 0.5 + 0.5)) - np.abs(v) + 0.5, 0, 1)
        k = np.maximum(mid * 0.85, veins * 0.3)[..., None]
        rgb = rgb * (1 - k) + rib * light * k
        a_t = tilt[0] - 0.16 * u  # nervure courbée
        a_c = tilt[1] + cup * np.clip(q, -1, 1) - 0.25 * mid * np.sign(v)
        nx, ny = a_t * c - a_c * s, a_t * s + a_c * c
        nrm = np.stack([nx, ny, np.ones_like(nx)], -1)
        nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
        self.over(sl, cov, rgb, nrm)


def _spray(rng, under_share, tex=TEX):
    """Un rameau : axe, ramilles alternes, feuilles par bouquets, bouquet terminal."""
    S = CELL
    can = Canvas(S)
    twigs, leaves = [], []

    def inside(x, y):
        """Hexagone enveloppe généreux : les feuilles qui en sortent sont rejetées."""
        u, v = x / S, y / S
        if v < 0.022 or v > 0.978:
            return False
        e = abs(u - 0.5)
        if v < 0.30:
            lim = 0.03 + (0.48 - 0.03) * (v / 0.30)
        elif v < 0.76:
            lim = 0.48
        else:
            lim = 0.48 - (0.48 - 0.08) * ((v - 0.76) / 0.24)
        return e <= lim

    def add_leaf(p, ang, depth):
        length = rng.uniform(*tex["leaf_length"])
        width = length * rng.uniform(*tex["leaf_aspect"])
        c = p + np.array([math.cos(ang), math.sin(ang)]) * (length * 0.5 + rng.uniform(5, 14))
        tip = c + np.array([math.cos(ang), math.sin(ang)]) * length * 0.52
        side = np.array([-math.sin(ang), math.cos(ang)]) * width * 0.55
        if all(inside(*q) for q in (tip, c + side, c - side)):
            leaves.append((depth + rng.uniform(-0.35, 0.35), p, c, ang, length, width))

    def twig(p0, ang, length, r0, level, depth):
        n = max(3, int(length / 34))
        p, a = p0.copy(), ang
        pts = [p.copy()]
        for i in range(n):
            a += rng.normal(0, 0.17) + 0.05 * (math.pi / 2 - a)
            q = p + np.array([math.cos(a), math.sin(a)]) * length / n
            if not inside(*q):
                break
            p = q
            pts.append(p.copy())
        for i in range(len(pts) - 1):
            t0, t1 = i / n, (i + 1) / n
            twigs.append((pts[i], pts[i + 1], r0 * (1 - 0.72 * t0), r0 * (1 - 0.72 * t1)))
        for i in range(1, len(pts)):
            t = i / n
            d = pts[i] - pts[i - 1]
            a = math.atan2(d[1], d[0])
            if level == 0 and t < 0.22:
                continue
            for _ in range(int(rng.integers(2, 5))):
                side = 1 if rng.random() < 0.5 else -1
                add_leaf(pts[i - 1] + d * rng.random(), a + side * rng.uniform(0.35, 1.75), depth)
        for _ in range(int(rng.integers(5, 9))):  # bouquet terminal
            add_leaf(pts[-1], a + rng.uniform(-1.5, 1.5), depth + 0.2)
        return pts

    base = np.array([S * 0.5, S * 0.026])
    axis = twig(base, math.pi / 2 + rng.uniform(-0.12, 0.12), S * rng.uniform(0.70, 0.80), 11.0, 0, 0.3)
    k = int(rng.integers(8, 11))
    side = 1
    for j in range(k):
        t = 0.10 + 0.80 * (j + rng.uniform(0.1, 0.9)) / k
        p = axis[min(int(t * (len(axis) - 1)), len(axis) - 1)]
        side = -side
        ang = math.pi / 2 + side * rng.uniform(0.6, 1.25)
        depth = rng.uniform(-0.4, 0.6)
        pts = twig(p, ang, S * rng.uniform(0.25, 0.47) * (1 - 0.35 * t), 6.5, 1, depth)
        for _ in range(int(rng.integers(1, 3))):
            if len(pts) > 3:
                m = int(rng.integers(1, len(pts) - 1))
                twig(pts[m], ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.0), S * rng.uniform(0.09, 0.19), 3.5, 2,
                     depth + rng.uniform(-0.2, 0.2))
    for p0, p1, r0, r1 in twigs:
        can.segment(p0, p1, r0, r1, tex["twig"])
    leaves.sort(key=lambda e: e[0])
    lo, hi = leaves[0][0], leaves[-1][0]
    for depth, p, c, ang, length, width in leaves:
        z = (depth - lo) / (hi - lo)
        under = rng.random() < under_share
        if under:
            col = tex["under"][int(rng.integers(len(tex["under"])))] * rng.uniform(0.92, 1.06)
            rib, cup = tex["rib_under"], -0.30
        else:
            col = tex["top"][int(rng.choice(len(tex["top"]), p=tex["top_w"]))] * rng.uniform(0.9, 1.12)
            rib, cup = tex["rib_top"], 0.34
        if rng.random() < 0.012:
            col, rib = _s(138, 118, 52), _s(160, 140, 80)  # feuille jaunie
        can.segment(p, c - np.array([math.cos(ang), math.sin(ang)]) * length * 0.42, 1.8, 1.4, tex["twig"] * 1.25)
        tilt = (rng.normal(0, 0.30), rng.normal(0, 0.34))
        can.leaf(c[0], c[1], ang, length, width, col, rib, tilt, cup, 0.66 + 0.46 * z, tex["leaf_shape"])
    return can, len(leaves)


def _fit_hexagon(alpha):
    """Hexagone minimal (base, deux points par flanc, pointe) qui contient tous les pixels opaques ;
    les extrémités sont sur l'axe u = 0,5. Renvoie [(u,v)] : base, gauche bas, gauche haut, pointe,
    droite haut, droite bas."""
    S = alpha.shape[0]
    rows = np.where((alpha > 0.35).any(axis=1))[0]
    v0, v1 = max(rows[0] / S - 0.012, 0.0), min((rows[-1] + 1) / S + 0.012, 1.0)

    def side(mask):
        has = mask.any(axis=1)
        far = np.where(has, 0.5 - mask.argmax(axis=1) / S, -1.0)  # écart à l'axe, côté gauche
        ys = np.where(has & (far > 0))[0]
        y = np.concatenate([ys / S, (ys + 1) / S])
        need = np.concatenate([far[ys], far[ys]]) + 0.002
        y = np.clip(y, v0, v1)
        widths = np.linspace(0.02, 0.5, 49)
        best = None
        for va in np.linspace(v0 + 0.05, v0 + 0.55 * (v1 - v0), 14):
            for vb in np.linspace(va + 0.12, v1 - 0.03, 14):
                wa = np.zeros_like(y)
                wb = np.zeros_like(y)
                m0, m1 = y <= va, (y > va) & (y <= vb)
                m2 = y > vb
                wa[m0] = (y[m0] - v0) / (va - v0)
                t = (y[m1] - va) / (vb - va)
                wa[m1], wb[m1] = 1 - t, t
                wb[m2] = (v1 - y[m2]) / (v1 - vb)
                ok = np.ones((49, 49), bool)
                A = widths[:, None, None]
                B = widths[None, :, None]
                # la contrainte la plus forte par (a, b)
                for chunk in range(0, len(y), 256):
                    s = slice(chunk, chunk + 256)
                    ok &= (A * wa[s] + B * wb[s] >= need[s] - 1e-9).all(axis=2)
                if not ok.any():
                    continue
                area = 0.5 * (widths[:, None] * (vb - v0) + widths[None, :] * (v1 - va))
                area = np.where(ok, area, 9.0)
                i, j = np.unravel_index(np.argmin(area), area.shape)
                if best is None or area[i, j] < best[0]:
                    best = (area[i, j], (widths[i], va), (widths[j], vb))
        return best

    left = side(alpha > 0.35)
    right = side(alpha[:, ::-1] > 0.35)
    poly = [(0.5, v0), (0.5 - left[1][0], left[1][1]), (0.5 - left[2][0], left[2][1]), (0.5, v1),
            (0.5 + right[2][0], right[2][1]), (0.5 + right[1][0], right[1][1])]
    return [(float(u), float(v)) for u, v in poly], float(left[0] + right[0])


def _atlas(seed, tex):
    """Atlas 2x2 : trois rameaux vus de dessus, le quatrième montrant surtout le revers gris-vert."""
    rng = np.random.default_rng(seed)
    color = np.zeros((ATLAS, ATLAS, 4), np.float32)
    normal = np.zeros((ATLAS, ATLAS, 3), np.float32)
    polys, stats = [], []
    for i, under in enumerate(tex["under_share"]):
        can, n_leaves = _spray(rng, under, tex)
        cx, cy = i % 2, i // 2
        sl = (slice(cy * CELL, (cy + 1) * CELL), slice(cx * CELL, (cx + 1) * CELL))
        poly, area = _fit_hexagon(can.a)
        polys.append(poly)
        color[sl][..., :3] = push_pull(can.rgb / np.maximum(can.a, 1e-6)[..., None] * (can.a > 0)[..., None], can.a)
        color[sl][..., 3] = can.a
        n = can.n / np.linalg.norm(can.n, axis=-1, keepdims=True)
        n[can.a < 0.05] = (0, 0, 1)
        normal[sl] = n * 0.5 + 0.5
        stats.append((n_leaves, round(float((can.a > 0.5).mean()), 3), round(area, 3)))
    return color, normal, polys, stats


def foliage_atlas(seed, out_dir, tex=TEX):
    color, normal, polys, stats = _atlas(seed, tex)
    write_png(os.path.join(out_dir, "leaves.png"), color)
    write_png(os.path.join(out_dir, "leaves_n.png"), normal)
    print("[vegetation] rameaux (feuilles, couverture, aire du polygone) :", stats)
    if "bloom_top" in tex:  # atlas fleuri : même graine et même découpe, seule la teinte du dessus change
        bloom, _, _, _ = _atlas(seed, {**tex, "top": tex["bloom_top"]})
        write_png(os.path.join(out_dir, "leaves_bloom.png"), bloom)
    return polys


# ------------------------------------------------------------------ écorce
def _cells(w, h, nx, ny, rng, wx, wy):
    """Cellules de Worley périodiques et anisotropes : renvoie F2 - F1 et l'identifiant de cellule."""
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    gx = ((xs + wx) / w * nx) % nx
    gy = ((ys + wy) / h * ny) % ny
    jx, jy = rng.uniform(0.05, 0.95, (ny, nx)), rng.uniform(0.0, 1.0, (ny, nx))
    shift = rng.uniform(0, 1, nx)  # colonnes décalées : pas de quadrillage
    ix = np.floor(gx).astype(int) % nx
    f1 = np.full((h, w), 9.0, np.float32)
    f2 = f1.copy()
    ident = np.zeros((h, w), np.int32)
    for ox in (-1, 0, 1):
        cx = (ix + ox) % nx
        gys = (gy - shift[cx]) % ny
        iy = np.floor(gys).astype(int) % ny
        for oy in (-1, 0, 1):
            cy = (iy + oy) % ny
            dx = gx - (np.floor(gx) + ox + jx[cy, cx])
            dy = gys - (np.floor(gys) + oy + jy[cy, cx])
            d = np.sqrt(dx * dx + (dy * 1.25) ** 2).astype(np.float32)
            closer = d < f1
            f2 = np.where(closer, f1, np.minimum(f2, d))
            ident = np.where(closer, cy * nx + cx, ident)
            f1 = np.where(closer, d, f1)
    return f2 - f1, ident


def _smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bark_textures(seed, out_dir, w=1024, h=2048, tex=TEX):
    """Écorce gris-brun foncé à crêtes verticales et sillons profonds. 1,2 m x 2,4 m, raccordable."""
    rng = np.random.default_rng(seed + 1)
    wx = periodic_noise(rng, h, w, 0.008, 0.004) * 11 + periodic_noise(rng, h, w, 0.05, 0.025) * 4.5
    wy = periodic_noise(rng, h, w, 0.012, 0.012) * 12
    (ax, ay), (bx, by) = tex["bark_cells"]
    edge, ident = _cells(w, h, ax, ay, rng, wx, wy)      # longues crêtes verticales (8 cm x 60 cm)
    edge2, _ = _cells(w, h, bx, by, rng, wx * 1.2, wy)  # fentes transversales
    ridge = _smooth(0.01, 0.34, edge)
    cross = _smooth(0.0, 0.10, edge2)
    fine = periodic_noise(rng, h, w, 0.20, 0.025)
    grain = periodic_noise(rng, h, w, 0.30, 0.18)
    lift = rng.uniform(0.75, 1.0, ident.max() + 1).astype(np.float32)[ident]
    height = ridge * lift * (0.80 + 0.20 * cross) + 0.090 * fine * (0.4 + ridge) + 0.030 * grain
    height = (height - height.min()) / (height.max() - height.min())
    tone = rng.uniform(-1, 1, ident.max() + 1).astype(np.float32)[ident]
    stops = np.array(tex["bark_stops"])
    cols = np.array(tex["bark_colors"], np.float32) / 255
    rgb = np.stack([np.interp(height, stops, cols[:, k]) for k in range(3)], -1).astype(np.float32)
    rgb *= (1 + 0.05 * tone * ridge + 0.05 * grain)[..., None]
    warm = periodic_noise(rng, h, w, 0.006, 0.004)
    rgb *= 1 + np.clip(warm, -2, 2)[..., None] * np.array(tex["bark_warm"], np.float32)
    lichen = _smooth(1.5, 2.5, periodic_noise(rng, h, w, 0.010, 0.006) + 0.40 * grain) * _smooth(0.4, 0.8, height)
    rgb = rgb * (1 - 0.6 * lichen[..., None]) + np.array(tex["bark_lichen"], np.float32) * 0.6 * lichen[..., None]
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    s = 22.0
    n = np.stack([-s * gx, -s * gy, np.ones_like(gx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    write_png(os.path.join(out_dir, "bark.png"), rgb)
    write_png(os.path.join(out_dir, "bark_n.png"), n * 0.5 + 0.5)
    return height


# ------------------------------------------------------------------ mousse espagnole
def moss_texture(seed, out_dir, size=1024):
    """Quatre mèches de Tillandsia en bandes de 256 px, accrochées en haut. Renvoie les largeurs
    utiles (demi-largeur en u de bande) en bas, au milieu et en haut de chaque mèche."""
    rng = np.random.default_rng(seed + 2)
    can = Canvas(size)
    strip = size // 4
    base = _s(128, 138, 114)
    for s in range(4):
        cx = strip * (s + 0.5)
        lo, hi = s * strip + 5, (s + 1) * strip - 5

        def walk(p, ang, length, r, col, wob, step=7.0):
            pts = [p.copy()]
            phase = rng.uniform(0, math.tau)
            for i in range(int(length / step)):
                ang += rng.normal(0, 0.22) + 0.24 * (-math.pi / 2 - ang)
                a = ang + wob * math.sin(i * 0.9 + phase)
                q = pts[-1] + np.array([math.cos(a), math.sin(a)]) * step
                q[0] = min(max(q[0], lo), hi)
                if q[1] < 6:
                    break
                pts.append(q)
            for i in range(len(pts) - 1):
                t = i / max(len(pts) - 1, 1)
                can.segment(pts[i], pts[i + 1], r * (1 - 0.45 * t), r * (1 - 0.45 * (t + 0.05)), col * (0.88 + 0.25 * t))
            return pts

        n = 17
        for j in range(n):
            x = cx + rng.normal(0, strip * 0.13)
            length = size * rng.uniform(0.30, 0.98) * (1 - 0.35 * abs(x - cx) / (strip * 0.5))
            col = base * rng.uniform(0.82, 1.14)
            pts = walk(np.array([x, size - rng.uniform(2, 60)]), -math.pi / 2 + rng.normal(0, 0.25), length, 2.1, col, 0.35)
            for i in range(1, len(pts), 2):  # boucles latérales
                t = i / len(pts)
                for _ in range(int(rng.integers(1, 3))):
                    walk(pts[i], -math.pi / 2 + rng.choice([-1, 1]) * rng.uniform(0.7, 1.9),
                         rng.uniform(18, 62) * (1 - 0.4 * t), 1.5, col * rng.uniform(0.92, 1.18), 0.9, 5.0)
    rgb = push_pull(can.rgb / np.maximum(can.a, 1e-6)[..., None] * (can.a > 0)[..., None], can.a)
    out = np.concatenate([rgb, can.a[..., None]], -1)
    write_png(os.path.join(out_dir, "moss.png"), out)
    widths = []
    for s in range(4):
        m = can.a[:, s * strip:(s + 1) * strip] > 0.35
        cols_at = np.abs(np.arange(strip) + 0.5 - strip / 2) / strip
        row_w = np.array([cols_at[r].max() + 0.01 if r.any() else 0.0 for r in m])
        # largeurs en bas, milieu, haut telles que les deux trapèzes englobent la mèche
        y = np.arange(size) / (size - 1)
        w_mid = min(row_w[int(size * 0.55)] + 0.12, 0.5)
        w_bot, w_top = 0.04, 0.04
        for r in range(size):
            if row_w[r] == 0:
                continue
            w_mid = max(w_mid, row_w[r] if 0.3 < y[r] < 0.8 else 0)
        for r in range(size):
            if y[r] < 0.55 and row_w[r] > 0:
                t = y[r] / 0.55
                w_bot = max(w_bot, (row_w[r] - w_mid * t) / max(1 - t, 0.05))
            elif row_w[r] > 0:
                t = (y[r] - 0.55) / 0.45
                w_top = max(w_top, (row_w[r] - w_mid * (1 - t)) / max(t, 0.05))
        widths.append((min(w_bot, 0.5), min(w_mid, 0.5), min(w_top, 0.5)))
    return widths


def generate(seed, out_dir, params=None, use_moss=True):
    """Textures de l'essence ; `params["textures"]` remplace des clés de TEX ; sans mousse, pas de `moss.png`."""
    tex = {**TEX, **(params or {}).get("textures", {})}
    polys = foliage_atlas(seed, out_dir, tex)
    height = bark_textures(seed, out_dir, tex=tex)
    widths = moss_texture(seed, out_dir) if use_moss else []
    return {"polys": polys, "moss": widths, "barkHeight": height}
