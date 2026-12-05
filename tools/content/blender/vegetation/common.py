"""Bibliothèque de génération des arbres 3D (Blender) : squelette, tubes, textures, cartes de
feuillage, niveaux de détail, export glTF et planche d'aperçu. Les essences (`species/<id>.py`)
ne fournissent que leur squelette ; `build.py` assemble.

Bois en tubes 3D, feuillage en cartes détourées (atlas 2x2 dessiné ici), mousse espagnole en
cartes pendantes. Ombrage interne de la couronne dans l'attribut de couleur « ao » (exporté en
COLOR_0) et normales sphériques sur le feuillage.
"""
import math
import os
import random
import struct
import zlib

import bpy
import numpy as np
from mathutils import Vector, noise

BUDGETS = {0: 32000, 1: 5000, 2: 1200}


class BudgetError(RuntimeError):
    pass


# ------------------------------------------------------------------ squelette
# ------------------------------------------------------------------ squelette
class Branch:
    __slots__ = ("level", "pts", "rads", "dirs")

    def __init__(self, level, pts, rads, dirs):
        self.level, self.pts, self.rads, self.dirs = level, pts, rads, dirs


def _perp(d):
    a = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    return d.cross(a).normalized()


def _deviate(d, angle, azimuth):
    """Direction à `angle` de d, tournée de `azimuth` autour de d."""
    p = _perp(d)
    q = d.cross(p)
    side = p * math.cos(azimuth) + q * math.sin(azimuth)
    return (d * math.cos(angle) + side * math.sin(angle)).normalized()


def _grow(rnd, start, d, length, r0, r1, level, step, wiggle, tropism, min_z=None, taper=0.8):
    n = max(2, int(length / step))
    seg = length / n
    p, d = start.copy(), d.normalized()
    pts, rads, dirs = [p.copy()], [r0], [d.copy()]
    for i in range(1, n + 1):
        t = i / n
        jitter = Vector((rnd.gauss(0, wiggle), rnd.gauss(0, wiggle), rnd.gauss(0, wiggle * 0.6)))
        d = (d + jitter + Vector((0, 0, tropism(t)))).normalized()
        if min_z is not None and p.z < min_z and d.z < 0.15:
            d = (d + Vector((0, 0, 0.35))).normalized()
        p = p + d * seg
        pts.append(p.copy())
        rads.append(r0 + (r1 - r0) * t ** taper)
        dirs.append(d.copy())
    return Branch(level, pts, rads, dirs)


def _pinch(branch):
    """Base du tube resserrée : son bouchon ne dépasse jamais de la branche porteuse."""
    branch.rads[0] *= 0.3
    return branch


def _children(rnd, parent, level, spacing, t_min, length_fn, angle_rng, up_bias, r_ratio, r_tip,
              step, wiggle, tropism, prob=1.0):
    out = []
    n = len(parent.pts)
    total = sum((parent.pts[i + 1] - parent.pts[i]).length for i in range(n - 1))
    acc, next_at = 0.0, spacing * rnd.uniform(0.3, 1.0)
    for i in range(1, n - 1):
        acc += (parent.pts[i] - parent.pts[i - 1]).length
        t = acc / total
        if acc < next_at or t < t_min:
            continue
        next_at = acc + spacing * rnd.uniform(0.7, 1.3)
        if rnd.random() > prob:
            continue
        d = _deviate(parent.dirs[i], math.radians(rnd.uniform(*angle_rng)), rnd.uniform(0, math.tau))
        d = Vector((d.x, d.y, abs(d.z) * 0.8 + up_bias)).normalized()
        r0 = parent.rads[i] * r_ratio  # départ en retrait : le bout du tube reste dans la branche porteuse
        out.append(_pinch(_grow(rnd, parent.pts[i] - d * r0, d, length_fn(t) + r0, r0, r_tip,
                               level, step, wiggle, tropism)))
    return out



def _fill_dome(rnd, hosts, trunk_h, height, spread, samples=360, gap=2.0, hmul=1.1, min_z=3.0, zc_off=1.5):
    """Échantillonne le dôme de la couronne ; là où aucun bois n'arrive à `gap` près, pousse une
    branche depuis le point de bois le plus proche : couronne continue, sans trou ni flèche."""
    zc = trunk_h + zc_off
    radii = np.array([spread * hmul, spread * hmul, height - zc])
    lobe_seed = Vector((rnd.uniform(0, 100), rnd.uniform(0, 100), rnd.uniform(0, 100)))
    pts, owners = [], []
    for b in hosts:
        for i in range(len(b.pts)):
            pts.append(b.pts[i][:])
            owners.append((b, i))
    pts = np.array(pts)
    added = []
    for _ in range(samples):
        d = _rand_unit(rnd)
        if d.z < -0.25:
            d.z = -d.z
        lobe = 0.78 + 0.3 * noise.noise(d * 1.7 + lobe_seed)  # contour bosselé, pas un œuf
        target = np.array([0, 0, zc]) + np.array(d[:]) * radii * lobe * rnd.uniform(0.88, 1.0)
        if target[2] < min_z:
            continue
        dist = np.linalg.norm(pts - target, axis=1)
        if dist.min() < gap:
            continue
        b, i = owners[int(np.argmin(dist))]
        start = b.pts[i]
        direction = Vector(target) - start
        r0 = min(max(b.rads[i] * 0.5, 0.03), 0.12)
        start = start - direction.normalized() * r0
        br = _pinch(_grow(rnd, start, direction, direction.length, r0, 0.02, 2, 0.6,
                          0.06, lambda t: 0.0))
        added.append(br)
        pts = np.vstack([pts, [p[:] for p in br.pts]])
        owners += [(br, k) for k in range(len(br.pts))]
    return added



# ------------------------------------------------------------------ textures
def _stamp_disc(img, cx, cy, r, col):
    h, w = img.shape[:2]
    x0, x1 = max(int(cx - r - 1), 0), min(int(cx + r + 2), w)
    y0, y1 = max(int(cy - r - 1), 0), min(int(cy + r + 2), h)
    if x0 >= x1 or y0 >= y1:
        return
    ys, xs = np.mgrid[y0:y1, x0:x1]
    m = (xs - cx) ** 2 + (ys - cy) ** 2 <= r * r
    sub = img[y0:y1, x0:x1]
    sub[m, :3] = col
    sub[m, 3] = 1.0


def _stamp_leaf(img, cx, cy, ang, length, width, col):
    h, w = img.shape[:2]
    r = int(length * 0.5) + 2
    x0, x1 = max(int(cx) - r, 0), min(int(cx) + r + 1, w)
    y0, y1 = max(int(cy) - r, 0), min(int(cy) + r + 1, h)
    if x0 >= x1 or y0 >= y1:
        return
    ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    dx, dy = xs - cx, ys - cy
    c, s = math.cos(ang), math.sin(ang)
    u = (dx * c + dy * s) / (length * 0.5)
    v = (-dx * s + dy * c) / (width * 0.5)
    prof = np.sqrt(np.clip(1 - u * u, 0, 1)) * (1 - 0.25 * np.clip(u, 0, 1))
    m = np.abs(v) <= prof
    if not m.any():
        return
    shade = (0.72 + 0.38 * (1 - np.abs(v) / np.maximum(prof, 1e-3))) * (0.9 + 0.12 * u)
    shade = np.where(np.abs(v) < 0.1, shade * 1.12, shade)
    sub = img[y0:y1, x0:x1]
    for k in range(3):
        sub[..., k] = np.where(m, col[k] * shade, sub[..., k])
    sub[..., 3] = np.where(m, 1.0, sub[..., 3])


def _bleed(img):
    """Couleur moyenne sous les pixels transparents : pas de liseré sombre au mipmapping."""
    opaque = img[..., 3] > 0.5
    img[~opaque, :3] = img[opaque, :3].mean(axis=0)


LEAF_PALETTE = np.array([(0.12, 0.20, 0.07), (0.17, 0.27, 0.09), (0.22, 0.33, 0.10), (0.28, 0.38, 0.12)])
LEAF_WEIGHTS = np.array([0.25, 0.35, 0.25, 0.15])


def leaf_atlas(rng, size=1024, aspect=0.45, tint=(1.0, 1.0, 1.0), size_mul=1.0):
    """Quatre touffes de feuilles (2x2) : dôme dense au contour bosselé, éclairé par le haut,
    avec des brindilles visibles dans les trous. Tout reste dans sa case (pas de fuite au mipmap)."""
    img = np.zeros((size, size, 4), np.float32)
    cell = size // 2
    for cy in range(2):
        for cx in range(2):
            ox, oy = cx * cell, cy * cell
            centre = np.array([ox + cell * 0.5, oy + cell * 0.5])
            lobes = [(rng.integers(3, 7), rng.uniform(0, math.tau), rng.uniform(0.05, 0.12)) for _ in range(3)]

            def edge(a):  # rayon du contour selon l'angle : bosses de touffes
                return cell * 0.40 * (0.88 + sum(amp * math.sin(k * a + ph) for k, ph, amp in lobes))

            for _ in range(rng.integers(4, 7)):  # brindilles sous les feuilles
                a0 = rng.uniform(0, math.tau)
                p = centre + rng.normal(0, cell * 0.05, 2)
                length = edge(a0) * rng.uniform(0.5, 0.85)
                for i in range(40):
                    t = i / 39
                    a = a0 + 0.4 * math.sin(3 * t + a0)
                    p = p + np.array([math.cos(a), math.sin(a)]) * length / 40
                    _stamp_disc(img, p[0], p[1], 2.2 * (1 - t) + 0.7, (0.12, 0.10, 0.07))
            leaves = []
            subs = []  # sous-touffes : masses denses séparées de trouées, contour découpé
            for _ in range(rng.integers(18, 26)):
                a = rng.uniform(0, math.tau)
                r = edge(a) * rng.uniform(0.05, 0.85) ** 0.8
                subs.append((centre + np.array([math.cos(a), math.sin(a)]) * r, cell * rng.uniform(0.10, 0.17)))
            for sc, sr in subs:
                for _ in range(int(rng.integers(90, 140))):
                    off = rng.normal(0, sr * 0.7, 2)
                    pos = sc + off
                    ll = rng.uniform(13, 22) * size_mul
                    pos = np.clip(pos, ox + ll * 0.6, ox + cell - ll * 0.6)
                    pos[1] = min(max(pos[1], oy + ll * 0.6), oy + cell - ll * 0.6)
                    rel = (pos - sc) / (sr * 1.5)
                    light = 0.78 + 0.16 * -rel[1] + rng.normal(0, 0.07)  # dessus plus clair, dessous sombre
                    depth = 1 - min(np.hypot(*rel), 1) + rng.uniform(0, 0.8)
                    leaves.append((depth, pos[0], pos[1], rng.uniform(0, math.tau), ll, ll * aspect * rng.uniform(0.9, 1.1), light))
            leaves.sort(key=lambda leaf: leaf[0])
            for _, x, y, a, ll, lw, light in leaves:
                col = LEAF_PALETTE[rng.choice(4, p=LEAF_WEIGHTS)] * np.array(tint) * rng.uniform(0.9, 1.08)
                _stamp_leaf(img, x, y, a, ll, lw, col * light)
    _bleed(img)
    return img


def moss_texture(rng, w=256, h=512):
    """Mousse espagnole (Tillandsia usneoides) : filaments gris-vert pendant depuis le haut."""
    img = np.zeros((h, w, 4), np.float32)
    base = np.array((0.50, 0.51, 0.44))
    for _ in range(110):
        x0 = w * 0.5 + rng.normal(0, w * 0.2)
        length = h * rng.uniform(0.3, 0.97)
        amp, fr, ph = rng.uniform(2, 8), rng.uniform(0.02, 0.06), rng.uniform(0, math.tau)
        drift, col = 0.0, base * rng.uniform(0.8, 1.15)
        for j in range(0, int(length), 2):
            t = j / length
            drift += rng.normal(0, 0.35)
            x, y = x0 + amp * math.sin(fr * j + ph) + drift, h - 1 - j
            _stamp_disc(img, x, y, 1.2 * (1 - t) + 0.5, col * (1 - 0.25 * t))
            if rng.random() < 0.25:
                _stamp_disc(img, x + rng.uniform(-5, 5), y + rng.uniform(-3, 3), 0.8, col)
    _bleed(img)
    return img


def _to_image(name, arr, out_dir):
    h, w = arr.shape[:2]
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.pixels.foreach_set(np.clip(arr, 0, 1).ravel())
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)
        img.filepath_raw = os.path.join(out_dir, name + ".png")
        img.file_format = "PNG"
        img.save()
    else:
        img.pack()
    return img

# ------------------------------------------------------------------ écorce (numpy, raccordable)
def _periodic_noise(rng, h, w, sx, sy):
    """Bruit périodique en x et y (filtré dans le domaine de Fourier), écart-type 1."""
    spec = np.fft.fft2(rng.normal(size=(h, w)))
    fy, fx = np.fft.fftfreq(h)[:, None], np.fft.fftfreq(w)[None, :]
    out = np.fft.ifft2(spec * np.exp(-((fx / sx) ** 2 + (fy / sy) ** 2))).real
    return out / out.std()


def _srgb(lin):
    lin = np.clip(lin, 0, 1)
    return np.where(lin <= 0.0031308, lin * 12.92, 1.055 * lin ** (1 / 2.4) - 0.055)


def bark_textures(rng, w=512, h=1024):
    """Albédo et normale (OpenGL, +Y haut) de l'écorce : sillons verticaux sombres, teinte linéaire du
    prototype (0,016 -> 0,075). Les deux images se raccordent en x et en y."""
    groove = np.exp(-(_periodic_noise(rng, h, w, 0.035, 0.004) / 0.38) ** 2)  # lignes de passage par zéro
    height = (-0.8 * groove + 0.25 * _periodic_noise(rng, h, w, 0.12, 0.03)
              + 0.10 * _periodic_noise(rng, h, w, 0.30, 0.10))
    height = (height - height.min()) / (height.max() - height.min())
    c0, c1 = np.array((0.016, 0.014, 0.012)), np.array((0.075, 0.066, 0.056))
    lin = c0 + (c1 - c0) * (height[..., None] ** 1.15)
    albedo = np.concatenate([_srgb(lin), np.ones((h, w, 1))], axis=2)
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    dr = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5  # par ligne (vers le bas)
    s = 5.0
    n = np.stack([-s * dx, s * dr, np.ones_like(dx)], axis=2)  # y haut = -ligne
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    normal = np.concatenate([n * 0.5 + 0.5, np.ones((h, w, 1))], axis=2)
    return albedo, normal, height


def seam_ratio(height):
    """Rapport entre la discontinuité au raccord et celle entre pixels voisins (≈ 1 si raccordable)."""
    inner = (np.abs(np.diff(height, axis=0)).mean() + np.abs(np.diff(height, axis=1)).mean()) / 2
    seam = (np.abs(height[0] - height[-1]).mean() + np.abs(height[:, 0] - height[:, -1]).mean()) / 2
    return seam / inner


def write_png(path, arr):
    """PNG 8 bits RGBA, première ligne en haut ; `arr` flottant 0..1 (h, w, 4)."""
    a = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w = a.shape[:2]
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))

    def chunk(tag, data):
        c = struct.pack(">I", len(data)) + tag + data
        return c + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def _load_image(path, name, colorspace):
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    img = bpy.data.images.load(path)
    img.name = name
    img.colorspace_settings.name = colorspace
    return img


# ------------------------------------------------------------------ matériaux
def bark_material(albedo, normal):
    mat = bpy.data.materials.get("Bark") or bpy.data.materials.new("Bark")
    mat.use_nodes = True
    nt = mat.node_tree
    for n in [n for n in nt.nodes if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL")]:
        nt.nodes.remove(n)
    bsdf = _principled(mat)
    tex = _node(nt, "ShaderNodeTexImage")
    tex.image = albedo
    nrm_tex = _node(nt, "ShaderNodeTexImage")
    nrm_tex.image = normal
    nmap = _node(nt, "ShaderNodeNormalMap")
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(nrm_tex.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return mat


def _node(nt, type_name):
    return nt.nodes.new(type_name)


def _principled(mat):
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")



def card_material(name, image, roughness):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    for n in [n for n in nt.nodes if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL")]:
        nt.nodes.remove(n)
    bsdf = _principled(mat)
    tex = _node(nt, "ShaderNodeTexImage")
    tex.image = image
    ao = _node(nt, "ShaderNodeVertexColor")
    ao.layer_name = "ao"
    mul = _node(nt, "ShaderNodeVectorMath")
    mul.operation = "MULTIPLY"
    clip = _node(nt, "ShaderNodeMath")
    clip.operation = "GREATER_THAN"
    clip.inputs[1].default_value = 0.5
    nt.links.new(tex.outputs["Color"], mul.inputs[0])
    nt.links.new(ao.outputs["Color"], mul.inputs[1])
    nt.links.new(mul.outputs[0], bsdf.inputs["Base Color"])
    if "Emission Color" in bsdf.inputs and image.name.startswith("leaves"):  # translucidité : grappes à contre-jour
        nt.links.new(mul.outputs[0], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 6.0
    nt.links.new(tex.outputs["Alpha"], clip.inputs[0])
    nt.links.new(clip.outputs[0], bsdf.inputs["Alpha"])
    # revers d'une carte : même normale que la face (sinon la normale retournée l'assombrit)
    geo = _node(nt, "ShaderNodeNewGeometry")
    sign = _node(nt, "ShaderNodeMath")
    sign.operation = "MULTIPLY_ADD"
    sign.inputs[1].default_value = -2.0
    sign.inputs[2].default_value = 1.0
    unflip = _node(nt, "ShaderNodeVectorMath")
    unflip.operation = "SCALE"
    nt.links.new(geo.outputs["Backfacing"], sign.inputs[0])
    nt.links.new(geo.outputs["Normal"], unflip.inputs[0])
    nt.links.new(sign.outputs[0], unflip.inputs["Scale"])
    nt.links.new(unflip.outputs[0], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Specular IOR Level"].default_value = 0.1
    mat.use_backface_culling = False
    return mat


# ------------------------------------------------------------------ géométrie brute
class Geo:
    """Sommets, faces, UV par coin, ombrage `ao` et normales par sommet, avant création du maillage."""

    def __init__(self):
        self.v, self.f, self.uv, self.ao, self.n = [], [], [], [], []

    def tris(self):
        return sum(len(f) - 2 for f in self.f)


def _sel(n, stride):
    idx = list(range(0, n, stride))
    if idx[-1] != n - 1:
        idx.append(n - 1)
    return idx


def tube_tris(branch, sides, stride=1):
    return (len(_sel(len(branch.pts), stride)) - 1) * sides * 2 + sides


def _tube(geo, br, sides, stride):
    """Un anneau de `sides` sommets (couture dupliquée) par point, repère transporté parallèlement."""
    idx = _sel(len(br.pts), stride)
    pts = [br.pts[i] for i in idx]
    rads = [max(br.rads[i], 0.004) for i in idx]
    m = len(pts)
    tang = []
    for i in range(m):
        t = pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]
        tang.append(t.normalized() if t.length > 1e-9 else Vector((0, 0, 1)))
    a = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(a).normalized()
    cum, base, vs = 0.0, len(geo.v), [0.0]
    vscale = 1.0 / (2 * math.pi * max(br.rads[0], 0.05))
    for i in range(m):
        if i:
            cum += (pts[i] - pts[i - 1]).length
            vs.append(cum * vscale)
            nrm = nrm - tang[i] * nrm.dot(tang[i])
            nrm = nrm.normalized() if nrm.length > 1e-6 else tang[i].cross(a).normalized()
        bin_ = tang[i].cross(nrm)
        for k in range(sides + 1):
            ang = math.tau * k / sides
            radial = nrm * math.cos(ang) + bin_ * math.sin(ang)
            geo.v.append(tuple(pts[i] + radial * rads[i]))
            geo.n.append(tuple(radial))
            geo.ao.append(1.0)
    ring = sides + 1
    for i in range(m - 1):
        v0, v1 = vs[i], vs[i + 1]
        for k in range(sides):
            a0 = base + i * ring + k
            geo.f.append((a0, a0 + 1, a0 + ring + 1, a0 + ring))
            geo.uv += [(k / sides, v0), ((k + 1) / sides, v0), ((k + 1) / sides, v1), (k / sides, v1)]
    tip = base + m * ring
    geo.v.append(tuple(pts[-1] + tang[-1] * rads[-1]))
    geo.n.append(tuple(tang[-1]))
    geo.ao.append(1.0)
    last = base + (m - 1) * ring
    vend = vs[-1]
    for k in range(sides):
        geo.f.append((tip, last + k, last + k + 1))
        geo.uv += [((k + 0.5) / sides, vend + 0.02), (k / sides, vend), ((k + 1) / sides, vend)]


def tubes_geo(items, stride=1):
    """`items` : liste de (branche, côtés)."""
    geo = Geo()
    for br, sides in items:
        _tube(geo, br, sides, stride(br) if callable(stride) else stride)
    return geo


# ------------------------------------------------------------------ cartes
def _quad(centre, right, up, w, h, anchor_bottom=False):
    r, u = right * (w * 0.5), up * h
    b = centre if anchor_bottom else centre - up * (h * 0.5)
    return [b - r, b + r, b + r + u, b - r + u]


def _rand_unit(rnd):
    v = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1)))
    return v.normalized() if v.length > 1e-6 else Vector((0, 0, 1))


def cards_geo(cards):
    """`cards` : (quad, uv, ao, normales) ; normales None = face plane."""
    geo = Geo()
    for quad, uv, ao, normals in cards:
        base = len(geo.v)
        geo.v += [tuple(v) for v in quad]
        geo.f.append((base, base + 1, base + 2, base + 3))
        geo.uv += uv
        geo.ao += ao
        if normals is None:
            fn = (quad[1] - quad[0]).cross(quad[3] - quad[0]).normalized()
            normals = [fn] * 4
        geo.n += [tuple(n) for n in normals]
    return geo


class Frame:
    """Couronne ellipsoïdale déduite des bouts de branches, pour l'ombrage et les normales du feuillage."""

    def __init__(self, wood, branches, twigs):
        tips = [tw.pts[-1] for tw in twigs] + [tw.pts[len(tw.pts) // 2] for tw in twigs]
        tips += [br.pts[-1] for br in branches] + [b.pts[-1] for b in wood if b.level == 1]
        pts = np.array([p[:] for p in tips])
        lo, hi = pts.min(0), pts.max(0)
        self.tips, self.lo, self.hi = tips, lo, hi
        self.centre = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2] + (hi[2] - lo[2]) * 0.35))
        self.radii = Vector(((hi[0] - lo[0]) / 2 + 1, (hi[1] - lo[1]) / 2 + 1, (hi[2] - lo[2]) * 0.65 + 1))

    def crown(self, v):
        d, r = v - self.centre, self.radii
        q = Vector((d.x / r.x, d.y / r.y, d.z / r.z))
        g = Vector((q.x / r.x, q.y / r.y, q.z / r.z))
        return min(q.length, 1.0), (g.normalized() if g.length > 1e-6 else Vector((0, 0, 1)))


GAP_SEED = Vector((17.3, 4.1, 9.7))


def _leaf_card(rnd, fr, c, cn, radius, size_mul):
    d = _rand_unit(rnd)
    if d.dot(cn) < -0.2:
        d = -d
    pos = c + d * radius * (0.45 + 0.55 * rnd.random() ** 0.5)
    # cartes dans un cône autour de la direction extérieure de la touffe : jamais de tranche vue de dehors
    n = Vector((cn.x, cn.y, cn.z * 0.6 + 0.75)).normalized()  # feuilles tournées vers le haut et le dehors
    n = _deviate(n, math.radians(rnd.uniform(0, 40)), rnd.uniform(0, math.tau))
    n = Vector((n.x, n.y, max(n.z, 0.5))).normalized()  # jamais de carte vue de tranche depuis l'horizontale
    up = Vector((0, 0, 1)) - n * n.z
    up = up.normalized() if up.length > 0.2 else _perp(n)
    up = _deviate(up, math.radians(rnd.uniform(0, 40)), rnd.uniform(0, math.tau))
    up = (up - n * up.dot(n)).normalized()
    right = up.cross(n).normalized()
    size = rnd.uniform(0.8, 1.3) * size_mul
    quad = _quad(pos, right, up, size, size)
    cu, cv = rnd.randint(0, 1) * 0.5, rnd.randint(0, 1) * 0.5
    uv = [(cu, cv), (cu + 0.5, cv), (cu + 0.5, cv + 0.5), (cu, cv + 0.5)]
    ao, normals = [], []
    for v in quad:
        vd, vn = fr.crown(v)
        local = v - c
        ln = local.normalized() if local.length > 1e-6 else cn
        height = min(max((v.z - fr.lo[2]) / max(fr.hi[2] - fr.lo[2], 1e-3), 0), 1)
        clump_ao = 0.62 + 0.38 * min(max(ln.dot(cn) * 0.5 + 0.5, 0), 1)
        ao.append(clump_ao * (0.5 + 0.5 * vd ** 1.5) * (0.8 + 0.2 * height))
        # normales de ciel : le dessus de la couronne reste clair, les grappes à contre-jour ne noircissent pas
        normals.append((ln * 0.3 + vn * 0.3 + Vector((0, 0, 0.45))).normalized())
    return quad, uv, ao, normals


def build_foliage(rnd, fr, cards_per_clump=7, opt=None):
    """LOD0 : feuillage en touffes, chacune un paquet de cartes sur une demi-sphère tournée vers
    l'extérieur de la couronne. Renvoie (cartes, touffes) ; touffe = (centre, normale, rayon)."""
    opt = opt or {}
    under_z, under_f, under_r = opt.get("under", (3.2, 2.5, 9.0))
    r_lo, r_hi = opt.get("clump_radius", (1.0, 2.2))
    core_skip = opt.get("core_skip", 0.75)
    gap_thr, gap_p = opt.get("gap", (0.18, 0.8))
    cards, clumps = [], []
    for c in fr.tips:
        depth, cn = fr.crown(c)
        under = c.z < under_z + under_f * max(0.0, 1 - c.xy.length / under_r)  # dessous dégagé : tronc et charpentières visibles
        if under or (depth < 0.55 and rnd.random() < core_skip):  # cœur de couronne : invisible, on éclaircit
            continue
        if noise.noise(c * 0.45 + GAP_SEED) > gap_thr and rnd.random() < gap_p:  # trouées : le bois se voit au travers
            continue
        radius = rnd.uniform(r_lo, r_hi)
        clumps.append((c, cn, radius))
        for _ in range(cards_per_clump):
            cards.append(_leaf_card(rnd, fr, c, cn, radius, 1.0))
    return cards, clumps


def foliage_lod(rnd, fr, clumps, cards_per_clump, size_mul, keep=1.0, group=1, max_cards=None):
    """LOD1/LOD2 : mêmes touffes que le LOD0, moins de cartes, plus grandes. `group` touffes voisines
    se fondent en une seule ; `keep` ne retient qu'une fraction régulière des touffes."""
    src = clumps
    if group > 1:
        src = []
        for i in range(0, len(clumps) - group + 1, group):
            part = clumps[i:i + group]
            c = sum((p[0] for p in part), Vector()) / group
            cn = sum((p[1] for p in part), Vector())
            src.append((c, cn.normalized() if cn.length > 1e-6 else part[0][1], sum(p[2] for p in part) / group))
    n = len(src)
    want = n if max_cards is None else min(n, max(1, int(max_cards / cards_per_clump)))
    want = max(1, int(want * keep))
    pick = [src[int(i * n / want)] for i in range(want)]
    scale = size_mul * math.sqrt(n / want) ** 0.5
    return [_leaf_card(rnd, fr, c, cn, radius, scale) for c, cn, radius in pick for _ in range(cards_per_clump)]


def build_moss(rnd, wood, branches):
    """Mousse espagnole : liste de pendants, chacun deux cartes croisées."""
    hosts = [b for b in wood if b.level == 1] + branches
    out = []
    for br in hosts:
        n = len(br.pts)
        for i in range(n):
            t = i / (n - 1)
            if not 0.2 < t < 0.9 or rnd.random() > (0.05 if br.level == 1 else 0.015):
                continue
            top = br.pts[i] - Vector((0, 0, br.rads[i] * 0.8))
            h, w = rnd.uniform(0.9, 2.2), rnd.uniform(0.45, 0.8)
            az = rnd.uniform(0, math.pi)
            pair = []
            for a in (az, az + math.pi / 2):
                right = Vector((math.cos(a), math.sin(a), 0))
                pair.append((_quad(top - Vector((0, 0, h)), right, Vector((0, 0, 1)), w, h, anchor_bottom=True),
                             [(0, 0), (1, 0), (1, 1), (0, 1)], [0.6, 0.6, 0.9, 0.9], None))
            out.append(pair)
    return out


# ------------------------------------------------------------------ maillages et niveaux
def make_mesh(name, parts):
    """`parts` : liste de (Geo, matériau). Un seul maillage, un emplacement de matériau par partie."""
    verts, faces, uvs, ao, nrm, mats = [], [], [], [], [], []
    me = bpy.data.meshes.new(name)
    parts = [(g, m) for g, m in parts if g.f]
    for slot, (geo, mat) in enumerate(parts):
        off = len(verts)
        verts += geo.v
        faces += [tuple(i + off for i in f) for f in geo.f]
        uvs += geo.uv
        ao += geo.ao
        nrm += geo.n
        mats += [slot] * len(geo.f)
        me.materials.append(mat)
    me.from_pydata(verts, [], faces)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for p in uvs for c in p])
    col = me.color_attributes.new("ao", "FLOAT_COLOR", "POINT")
    col.data.foreach_set("color", [c for a in ao for c in (a, a, a, 1.0)])
    me.polygons.foreach_set("material_index", mats)
    me.polygons.foreach_set("use_smooth", [True] * len(faces))
    me.normals_split_custom_set_from_vertices(nrm)
    me.update()
    return me


def mesh_tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


# (cartes par touffe LOD0, pas des points des branches, pas des charpentières)
LOD0_PLANS = [(10, 1, 1), (10, 2, 1), (10, 3, 1), (10, 4, 1), (10, 4, 2), (9, 5, 2), (8, 5, 2), (7, 5, 2), (6, 6, 3), (5, 6, 3)]
# (fraction de touffes, pas charpentières, pas branches, rayon minimal des branches gardées)
LOD1_PLANS = [(1.0, 1, 1, 0.04), (1.0, 2, 2, 0.04), (0.85, 2, 2, 0.05), (0.7, 2, 2, 0.06), (0.7, 3, 2, 0.08),
              (0.6, 3, 3, 0.08), (0.6, 3, 3, 0.12), (0.5, 3, 3, 0.12), (0.5, 4, 3, 9.0), (0.4, 4, 3, 9.0),
              (0.3, 5, 5, 9.0)]
# (cartes au plus, pas du tronc et des charpentières)
LOD2_PLANS = [(300, 3), (300, 4), (250, 5), (200, 6), (150, 8), (100, 10)]


def _first_fit(level, plans, tris_of):
    seen = []
    for plan in plans:
        t = tris_of(plan)
        if t <= BUDGETS[level]:
            return plan, t
        seen.append(t)
    raise BudgetError(f"LOD{level} : budget {BUDGETS[level]} triangles dépassé par tous les plans ({seen})")


def build_variant(module, species_index, variant, materials):
    """Construit les 3 niveaux d'une variante. Renvoie (maillages, plans retenus, extras)."""
    if hasattr(module, "build_variant"):  # essence qui construit elle-même ses niveaux (hd_tree.py)
        return module.build_variant(species_index, variant, materials)
    if hasattr(module, "build_parts"):  # palmier : géométrie dans palm.py
        import palm
        return palm.build_variant(module, species_index, variant, materials)
    seed = 1000 * species_index + variant
    rnd = random.Random(seed)
    trunk_h, wood, branches, twigs = module.skeleton(rnd, module.PARAMS)
    state = rnd.getstate()
    fr = Frame(wood, branches, twigs)
    trunks, limbs = [b for b in wood if b.level == 0], [b for b in wood if b.level == 1]
    bark, leaves_m, moss_m = materials["Bark"], materials["Leaves"], materials["Moss"]

    def branch_sides(b, lod):
        thin = max(b.rads) < 0.06
        return (3 if thin else 5) if lod == 0 else 3

    def wood_tris(items, stride):
        return sum(tube_tris(b, s, stride(b)) for b, s in items)

    # ---- LOD0 : flux aléatoire identique au prototype (squelette, feuillage, mousse)
    best = None
    for cpc, s_br, s_limb in LOD0_PLANS:
        rnd.setstate(state)
        cards, clumps = build_foliage(rnd, fr, cpc, module.PARAMS)
        moss = build_moss(rnd, wood, branches) if module.PARAMS.get("moss", True) else []
        items = ([(b, 12) for b in trunks] + [(b, 8) for b in limbs]
                 + [(b, branch_sides(b, 0)) for b in branches])
        st = lambda b: s_br if b.level == 2 else (s_limb if b.level == 1 else 1)
        tris = wood_tris(items, st) + 2 * len(cards) + 2 * sum(len(p) for p in moss)
        if tris <= BUDGETS[0]:
            best = (cpc, s_br, s_limb, cards, clumps, moss, items, st)
            break
    if best is None:
        raise BudgetError(f"LOD0 : budget {BUDGETS[0]} triangles dépassé par tous les plans")
    cpc, s_br, s_limb, cards, clumps, moss, items, st = best
    lods = [([(tubes_geo(items, st), bark), (cards_geo(cards), leaves_m),
              (cards_geo([c for p in moss for c in p]), moss_m)], {"cartes_par_touffe": cpc, "pas_branches": s_br,
                                                                 "pas_charpentieres": s_limb, "cartes": len(cards)})]

    # ---- LOD1
    r1 = random.Random(seed * 7 + 1)
    def items_for(min_r):
        return ([(b, 6) for b in trunks] + [(b, 5) for b in limbs]
                + [(b, 3) for b in branches if max(b.rads) >= min_r])

    moss1 = [c for i, p in enumerate(moss) if i % 2 == 0 for c in p]

    def lod1_tris(plan):
        keep, sl, sb, min_r = plan
        st1 = lambda b: sb if b.level == 2 else (sl if b.level == 1 else 1)
        n_clump = max(1, int(len(clumps) * keep))
        return wood_tris(items_for(min_r), st1) + 2 * 3 * n_clump + 2 * len(moss1)

    plan1, _ = _first_fit(1, LOD1_PLANS, lod1_tris)
    keep, sl, sb, min_r = plan1
    items1 = items_for(min_r)
    st1 = lambda b: sb if b.level == 2 else (sl if b.level == 1 else 1)
    cards1 = foliage_lod(r1, fr, clumps, 3, 1.9, keep=keep)
    lods.append(([(tubes_geo(items1, st1), bark), (cards_geo(cards1), leaves_m), (cards_geo(moss1), moss_m)],
                 {"keep": keep, "pas_charpentieres": sl, "pas_branches": sb, "rayon_min": min_r, "cartes": len(cards1)}))

    # ---- LOD2
    r2 = random.Random(seed * 7 + 2)
    items2 = [(b, 4) for b in trunks + limbs]

    def lod2_tris(plan):
        cap, s = plan
        n = min(len(clumps) // 3, cap)
        return wood_tris(items2, lambda b: s) + 2 * n

    plan2, _ = _first_fit(2, LOD2_PLANS, lod2_tris)
    cap, s2 = plan2
    cards2 = foliage_lod(r2, fr, clumps, 1, 2.8, group=3, max_cards=cap)
    lods.append(([(tubes_geo(items2, lambda b: s2), bark), (cards_geo(cards2), leaves_m)],
                 {"cartes_max": cap, "pas": s2, "cartes": len(cards2)}))

    # ---- maillages, objets, extras
    objs, plans = [], []
    for lod, (parts, plan) in enumerate(lods):
        me = make_mesh(f"{module.__name__.split('.')[-1]}_v{variant}_LOD{lod}", parts)
        tris = mesh_tris(me)
        if tris > BUDGETS[lod]:
            raise BudgetError(f"LOD{lod} variante {variant} : {tris} triangles > {BUDGETS[lod]}")
        obj = bpy.data.objects.new(f"v{variant}_LOD{lod}", me)
        bpy.context.scene.collection.objects.link(obj)
        objs.append(obj)
        plan["tris"] = tris
        plans.append(plan)
    allv = np.array([v.co[:] for v in objs[0].data.vertices])
    tr = trunks[0]
    z = [p.z for p in tr.pts]
    r_trunk = tr.rads[min(range(len(z)), key=lambda i: abs(z[i] - 1.3))]
    objs[0]["heightM"] = round(float(allv[:, 2].max()), 2)
    objs[0]["crownRadiusM"] = round(float(np.hypot(allv[:, 0], allv[:, 1]).max()), 2)
    objs[0]["trunkRadiusM"] = round(float(r_trunk), 2)
    return objs, plans


def make_materials(species_id, species_index, out_dir, params=None):
    """Textures et matériaux partagés par toutes les variantes de l'essence."""
    rng = np.random.default_rng(1000 * species_index)
    albedo, normal, height = bark_textures(rng)
    ratio = seam_ratio(height)
    if ratio > 1.6:
        raise BudgetError(f"écorce non raccordable (rapport {ratio:.2f})")
    write_png(os.path.join(out_dir, "bark.png"), albedo)
    write_png(os.path.join(out_dir, "bark_n.png"), normal)
    params = params or {}
    leaves = _to_image("leaves", leaf_atlas(rng, **params.get("leaf", {})), out_dir)
    use_moss = params.get("moss", True)
    moss = _to_image("moss", moss_texture(rng), out_dir) if use_moss else None
    mats = {
        "Bark": bark_material(_load_image(os.path.join(out_dir, "bark.png"), "bark", "sRGB"),
                              _load_image(os.path.join(out_dir, "bark_n.png"), "bark_n", "Non-Color")),
        "Leaves": card_material("Leaves", leaves, 0.9),
        "Moss": card_material("Moss", moss, 0.85) if use_moss else None,
    }
    return mats, ratio


def export_variant(objs, path):
    """GLB d'une variante : nœuds racine LOD0, LOD1, LOD2 ; textures non incorporées."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    olds = [o.name for o in objs]
    bpy.ops.object.select_all(action="DESELECT")
    for i, o in enumerate(objs):
        o.name = f"LOD{i}"
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    try:
        bpy.ops.export_scene.gltf(
            filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_apply=True,
            export_normals=True, export_texcoords=True, export_vertex_color="NAME",
            export_vertex_color_name="ao", export_image_format="NONE", export_extras=True,
            export_cameras=False, export_lights=False, export_materials="EXPORT")
    finally:
        for o, n in zip(objs, olds):
            o.name = n


# ------------------------------------------------------------------ planche
GLYPHS = {
    "0": " ### |#   #|#  ##|# # #|##  #|#   #| ### ", "1": "  #  | ##  |  #  |  #  |  #  |  #  | ### ",
    "2": " ### |#   #|    #|   # |  #  | #   |#####", "3": " ### |#   #|    #|  ## |    #|#   #| ### ",
    "4": "   # |  ## | # # |#  # |#####|   # |   # ", "5": "#####|#    |#### |    #|    #|#   #| ### ",
    "6": " ### |#    |#### |#   #|#   #|#   #| ### ", "7": "#####|    #|   # |  #  | #   | #   | #   ",
    "8": " ### |#   #|#   #| ### |#   #|#   #| ### ", "9": " ### |#   #|#   #| ####|    #|    #| ### ",
    "L": "#    |#    |#    |#    |#    |#    |#####", "O": " ### |#   #|#   #|#   #|#   #|#   #| ### ",
    "D": "#### |#   #|#   #|#   #|#   #|#   #|#### ", "v": "     |     |#   #|#   #|#   #| # # |  #  ",
    "a": "     |     | ### |    #| ####|#   #| ####", "r": "     |     |# ## |##  #|#    |#    |#    ",
    "i": "  #  |     | ##  |  #  |  #  |  #  | ### ", "n": "     |     |# ## |##  #|#   #|#   #|#   #",
    "t": " #   | #   |#### | #   | #   | #  #|  ## ", "e": "     |     | ### |#   #|#####|#    | ### ",
    "c": "     |     | ### |#    |#    |#   #| ### ", "o": "     |     | ### |#   #|#   #|#   #| ### ",
    "m": "     |     |## # |# # #|# # #|# # #|# # #", ":": "     |  #  |  #  |     |  #  |  #  |     ",
    ".": "     |     |     |     |     |  #  |  #  ", " ": "     |     |     |     |     |     |     ",
}


def draw_text(img, x, y, text, scale=3, color=(1, 1, 1)):
    """Texte en police 5x7 sur `img` (h, w, 3), contour sombre ; (x, y) = coin haut gauche."""
    h, w = img.shape[:2]
    for pass_color, offs in (((0.0, 0.0, 0.0), [(-1, 0), (1, 0), (0, -1), (0, 1), (1, 1), (-1, -1)]), (color, [(0, 0)])):
        cx = x
        for ch in text:
            rows = GLYPHS.get(ch, GLYPHS[" "]).split("|")
            for ry, row in enumerate(rows):
                for rx, px in enumerate(row):
                    if px != "#":
                        continue
                    for ox, oy in offs:
                        x0, y0 = cx + rx * scale + ox, y + ry * scale + oy
                        if 0 <= x0 and 0 <= y0 and x0 + scale <= w and y0 + scale <= h:
                            img[y0:y0 + scale, x0:x0 + scale] = pass_color
            cx += 6 * scale


SUN_FROM = Vector((-0.55, -1.0, 0.9)).normalized()  # vers le soleil : côté caméra, en biais


def setup_preview():
    scene = bpy.context.scene
    for name in ("Cube",):
        if name in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[name])
    ground = bpy.data.objects.get("Preview_Ground")
    if not ground:
        me = bpy.data.meshes.new("Preview_Ground")
        s = 80
        me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
        ground = bpy.data.objects.new("Preview_Ground", me)
        scene.collection.objects.link(ground)
        mat = bpy.data.materials.new("Preview_Grass")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = _principled(mat)
        noise_n = _node(nt, "ShaderNodeTexNoise")
        noise_n.inputs["Scale"].default_value = 0.4
        ramp = _node(nt, "ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = (0.05, 0.13, 0.02, 1)
        ramp.color_ramp.elements[1].color = (0.10, 0.21, 0.04, 1)
        nt.links.new(noise_n.outputs["Fac"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.95
        me.materials.append(mat)

    sun = bpy.data.objects.get("Light")
    if sun and sun.type == "LIGHT":
        sun.data.type = "SUN"
        sun.data.energy = 3.2
        sun.data.angle = math.radians(1.5)
        sun.rotation_euler = (-SUN_FROM).to_track_quat("-Z", "Y").to_euler()

    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    sky = next((n for n in nt.nodes if n.type == "TEX_SKY"), None) or _node(nt, "ShaderNodeTexSky")
    nt.links.new(sky.outputs["Color"], bg.inputs["Color"])
    if hasattr(sky, "sun_elevation"):
        sky.sun_elevation = math.asin(SUN_FROM.z)
        sky.sun_rotation = math.atan2(SUN_FROM.x, SUN_FROM.y) % math.tau
    bg.inputs["Strength"].default_value = 0.25
    scene.view_settings.exposure = -0.9
    for look in ("AgX - Medium High Contrast", "Medium High Contrast"):  # liste dynamique, illisible d'avance
        try:
            scene.view_settings.look = look
            break
        except TypeError:
            pass
    try:
        scene.eevee.use_raytracing = True
    except AttributeError:
        pass
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.color_depth = "8"
    cam = bpy.data.objects.get("Camera")
    cam.data.sensor_fit = "HORIZONTAL"
    cam.data.sensor_width = 36
    scene.camera = cam


def _render_cell(scene, tmp, shown, all_objs, cam_pos, target, lens, w, h):
    for o in all_objs:
        o.hide_render = o not in shown
    cam = scene.camera
    cam.location = cam_pos
    cam.data.lens = lens
    cam.rotation_euler = (target - cam_pos).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = w, h
    scene.render.filepath = tmp
    try:
        bpy.ops.render.render(write_still=True)
    except RuntimeError:  # EEVEE indisponible sans interface : Cycles
        scene.render.engine = "CYCLES"
        scene.cycles.samples = 32
        bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp)
    img.colorspace_settings.name = "Non-Color"
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1, :, :3].copy()


def render_planche(species_id, variants, path, dist=31.0, look=0.30):
    """`variants` : liste de (objets LOD0..2, plans). 1920x1080 : trois variantes de face, puis
    variante 0 en LOD0, LOD1, LOD2 (même échelle) et vue rapprochée du tronc à 12 m."""
    import tempfile
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            pass
    scene.eevee.taa_render_samples = 32
    setup_preview()
    all_objs = [o for objs, _ in variants for o in objs]
    tmp = os.path.join(tempfile.gettempdir(), f"{species_id}_cell.png")
    d, eye = dist, 1.7
    side = Vector((0.23, -1.0, 0)).normalized()
    pos = lambda dist, z=eye: Vector((side.x * dist, side.y * dist, z))
    canvas = np.zeros((1080, 1920, 3), np.float32)
    height0 = variants[0][0][0].get("heightM", 10.0)
    target = Vector((0, 0, height0 * look))
    for i, (objs, plans) in enumerate(variants[:3]):
        cell = _render_cell(scene, tmp, [objs[0]], all_objs, pos(d), target, 28, 640, 540)
        canvas[0:540, i * 640:(i + 1) * 640] = cell
        draw_text(canvas, i * 640 + 12, 10, f"variante {i}", 3)
    objs0, plans0 = variants[0]
    for lod in range(3):
        cell = _render_cell(scene, tmp, [objs0[lod]], all_objs, pos(d), target, 28, 480, 540)
        canvas[540:1080, lod * 480:(lod + 1) * 480] = cell
        draw_text(canvas, lod * 480 + 12, 550, f"LOD{lod} : {plans0[lod]['tris']} tri", 3)
    cell = _render_cell(scene, tmp, [objs0[0]], all_objs, pos(12.0), Vector((0, 0, 2.2)), 35, 480, 540)
    canvas[540:1080, 1440:1920] = cell
    draw_text(canvas, 1440 + 12, 550, "tronc 12 m", 3)
    out = np.concatenate([_srgb_passthrough(canvas), np.ones((1080, 1920, 1), np.float32)], axis=2)
    write_png(path, out)


def _srgb_passthrough(a):
    return a  # le rendu est déjà en valeurs d'affichage (transformation de vue appliquée), lu sans conversion
