"""Chêne de Virginie procédural (Quercus virginiana) pour la végétation de Sebring.

Bois en tubes 3D, feuillage en cartes détourées (atlas 2x2 dessiné ici), mousse espagnole
en cartes pendantes. Ombrage interne de la couronne dans l'attribut de couleur « ao »
(exporté en COLOR_0) et normales sphériques sur le feuillage.

Dans Blender :
    exec(open(r"<chemin>/live_oak.py", encoding="utf-8").read())
    build(seed=1, out_dir=r"<dossier des textures>")
    setup_preview()   # sol, ciel, soleil, caméra : aperçu seulement
"""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Vector, noise

COLLECTION = "LiveOak"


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


def build_skeleton(rnd, height, spread):
    """Tronc court et massif à empattement, 3-4 charpentières montantes qui fourchent,
    2-3 branches basses qui s'allongent presque jusqu'au sol."""
    trunk_h = rnd.uniform(2.2, 3.0)
    lean = Vector((rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), 1)).normalized()
    trunk = _grow(rnd, Vector((0, 0, -0.3)), lean, trunk_h + 0.3, 0.72, 0.56, 0, 0.2, 0.03, lambda t: 0)
    trunk.rads = [r + 0.45 * math.exp(-max(p.z, 0) / 0.35) for r, p in zip(trunk.rads, trunk.pts)]
    wood = [trunk]
    for k in range(5):  # contreforts bas, fondus dans l'empattement
        az = k / 5 * math.tau + rnd.uniform(-0.3, 0.3)
        radial = Vector((math.cos(az), math.sin(az), 0))
        wood.append(_grow(rnd, Vector((0, 0, 0.3)) + radial * 0.5, radial - Vector((0, 0, 0.35)),
                          rnd.uniform(0.6, 0.9), 0.28, 0.06, 0, 0.15, 0.02, lambda t: -0.02))

    def direction(az, elev):
        return Vector((math.cos(az) * math.cos(elev), math.sin(az) * math.cos(elev), math.sin(elev)))

    limbs = []
    az0 = rnd.uniform(0, math.tau)
    n_rise = rnd.randint(4, 5)
    for k in range(n_rise):  # charpentières montantes, qui s'ouvrent en arc
        az = az0 + k * math.tau / n_rise + rnd.uniform(-0.3, 0.3)
        start = trunk.pts[-1].lerp(trunk.pts[-4], rnd.uniform(0, 1))
        length = rnd.uniform(0.75, 0.95) * math.hypot(spread * 0.8, height - trunk_h)
        limb = _grow(rnd, start, direction(az, math.radians(rnd.uniform(38, 58))), length,
                     rnd.uniform(0.42, 0.5), 0.06, 1, 0.3, 0.09, lambda t: -0.022, taper=1.2)
        limbs.append(limb)
        i = int(len(limb.pts) * rnd.uniform(0.3, 0.5))  # fourche
        fd = _deviate(limb.dirs[i], math.radians(rnd.uniform(28, 45)), rnd.uniform(0, math.tau))
        fd = Vector((fd.x, fd.y, abs(fd.z))).normalized()
        limbs.append(_grow(rnd, limb.pts[i] - fd * limb.rads[i] * 0.5, fd, length * rnd.uniform(0.55, 0.7),
                           limb.rads[i] * 0.75, 0.05, 1, 0.3, 0.09, lambda t: -0.02, taper=1.2))
    n_low = rnd.randint(2, 3)
    for k in range(n_low):  # branches basses rampantes
        az = az0 + (k + 0.5) * math.tau / n_low + rnd.uniform(-0.4, 0.4)
        start = trunk.pts[-1].lerp(trunk.pts[len(trunk.pts) // 2], rnd.uniform(0.2, 0.8))
        droop = rnd.uniform(0.025, 0.04)

        def tropism(t, droop=droop):  # s'affaisse puis remonte en bout
            return -droop if t < 0.6 else 0.08 * (t - 0.6) / 0.4

        limbs.append(_grow(rnd, start, direction(az, math.radians(rnd.uniform(10, 22))),
                           spread * rnd.uniform(0.95, 1.15), rnd.uniform(0.3, 0.38), 0.05, 1, 0.3, 0.08,
                           tropism, min_z=1.2, taper=1.3))
    wood += limbs

    branches = []
    for limb in limbs:
        branches += _children(rnd, limb, 2, 0.55, 0.2, lambda t: rnd.uniform(2.5, 4.5) * (1 - 0.35 * t),
                              (30, 60), 0.3, 0.55, 0.02, 0.35, 0.09, lambda t: 0.02)
    branches += _fill_dome(rnd, limbs + branches, trunk_h, height, spread)
    twigs = []
    for br in branches:
        twigs += _children(rnd, br, 3, 0.45, 0.2, lambda t: rnd.uniform(0.8, 1.6), (30, 70), 0.2,
                           0.6, 0.008, 0.3, 0.12, lambda t: 0.02)
    return trunk_h, wood, branches, twigs


def _fill_dome(rnd, hosts, trunk_h, height, spread, samples=360, gap=2.0):
    """Échantillonne le dôme de la couronne ; là où aucun bois n'arrive à `gap` près, pousse une
    branche depuis le point de bois le plus proche : couronne continue, sans trou ni flèche."""
    zc = trunk_h + 1.5
    radii = np.array([spread * 1.1, spread * 1.1, height - zc])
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
        if target[2] < 3.0:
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


LEAF_PALETTE = np.array([(0.15, 0.23, 0.07), (0.22, 0.31, 0.10), (0.30, 0.39, 0.13), (0.36, 0.43, 0.15)])
LEAF_WEIGHTS = np.array([0.25, 0.35, 0.25, 0.15])


def leaf_atlas(rng, size=1024):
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
            for _ in range(950):
                a = rng.uniform(0, math.tau)
                r = edge(a) * math.sqrt(rng.uniform(0, 1)) * rng.uniform(0.9, 1.04)
                ll = rng.uniform(18, 30)
                r = min(r, cell * 0.5 - ll * 0.55)
                pos = centre + np.array([math.cos(a), math.sin(a)]) * r
                rel = (pos - centre) / (cell * 0.4)
                light = 0.78 + 0.1 * rel[1] + 0.08 * (1 - min(np.hypot(*rel), 1)) + rng.normal(0, 0.07)
                depth = (1 - min(np.hypot(*rel), 1)) + rng.uniform(0, 0.8)  # pose du fond vers l'avant
                leaves.append((depth, pos[0], pos[1], rng.uniform(0, math.tau), ll, ll * rng.uniform(0.38, 0.5), light))
            leaves.sort(key=lambda leaf: leaf[0])
            for _, x, y, a, ll, lw, light in leaves:
                col = LEAF_PALETTE[rng.choice(4, p=LEAF_WEIGHTS)] * rng.uniform(0.9, 1.08)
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


# ------------------------------------------------------------------ matériaux
def _node(nt, type_name):
    return nt.nodes.new(type_name)


def _principled(mat):
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def bark_material():
    mat = bpy.data.materials.get("LiveOak_Bark") or bpy.data.materials.new("LiveOak_Bark")
    mat.use_nodes = True
    nt = mat.node_tree
    for n in [n for n in nt.nodes if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL")]:
        nt.nodes.remove(n)
    bsdf = _principled(mat)
    coord = _node(nt, "ShaderNodeTexCoord")
    mapping = _node(nt, "ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (6.0, 6.0, 1.5)
    noise = _node(nt, "ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 6.0
    noise.inputs["Detail"].default_value = 8.0
    vor = _node(nt, "ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 9.0
    ramp = _node(nt, "ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (0.016, 0.014, 0.012, 1)
    ramp.color_ramp.elements[1].color = (0.075, 0.066, 0.056, 1)
    bump = _node(nt, "ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.85
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    nt.links.new(mapping.outputs["Vector"], noise.inputs["Vector"])
    nt.links.new(mapping.outputs["Vector"], vor.inputs["Vector"])
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(vor.outputs["Distance"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return mat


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
    bsdf.inputs["Specular IOR Level"].default_value = 0.25
    mat.use_backface_culling = False
    return mat


# ------------------------------------------------------------------ maillages
def _curve_mesh(name, branches, bevel_res, coll):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_mode = "ROUND"
    cu.bevel_depth = 1.0
    cu.bevel_resolution = bevel_res
    cu.use_fill_caps = True
    for br in branches:
        sp = cu.splines.new("POLY")
        sp.points.add(len(br.pts) - 1)
        sp.points.foreach_set("co", [c for p in br.pts for c in (p.x, p.y, p.z, 1.0)])
        sp.points.foreach_set("radius", br.rads)
    obj = bpy.data.objects.new(name + "_tmp", cu)
    coll.objects.link(obj)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(obj)
    bpy.data.curves.remove(cu)
    me.name = name
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return me


def _cards_mesh(name, quads, uvs, ao, normals=None):
    verts = [v for q in quads for v in q]
    faces = [(4 * i, 4 * i + 1, 4 * i + 2, 4 * i + 3) for i in range(len(quads))]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    uv = me.uv_layers.new(name="UVMap")
    uv.data.foreach_set("uv", [c for q in uvs for p in q for c in p])
    col = me.color_attributes.new("ao", "FLOAT_COLOR", "POINT")
    col.data.foreach_set("color", [c for a in ao for c in (a, a, a, 1.0)])
    if normals is not None:
        me.polygons.foreach_set("use_smooth", [True] * len(faces))
        me.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
    return me


def _quad(centre, right, up, w, h, anchor_bottom=False):
    r, u = right * (w * 0.5), up * h
    b = centre if anchor_bottom else centre - up * (h * 0.5)
    return [b - r, b + r, b + r + u, b - r + u]


def _rand_unit(rnd):
    v = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1)))
    return v.normalized() if v.length > 1e-6 else Vector((0, 0, 1))


def build_foliage(rnd, wood, branches, twigs, cards_per_clump=7):
    """Feuillage en touffes : chaque touffe est un paquet de cartes sur une demi-sphère tournée vers
    l'extérieur de la couronne ; normales = touffe + couronne, d'où le relief « chou-fleur »."""
    tips = [tw.pts[-1] for tw in twigs] + [tw.pts[len(tw.pts) // 2] for tw in twigs]
    tips += [br.pts[-1] for br in branches] + [b.pts[-1] for b in wood if b.level == 1]
    pts = np.array([p[:] for p in tips])
    lo, hi = pts.min(0), pts.max(0)
    centre = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2] + (hi[2] - lo[2]) * 0.35))
    radii = Vector(((hi[0] - lo[0]) / 2 + 1, (hi[1] - lo[1]) / 2 + 1, (hi[2] - lo[2]) * 0.65 + 1))

    def crown(v):
        q = Vector(((v - centre).x / radii.x, (v - centre).y / radii.y, (v - centre).z / radii.z))
        g = Vector((q.x / radii.x, q.y / radii.y, q.z / radii.z))
        return min(q.length, 1.0), (g.normalized() if g.length > 1e-6 else Vector((0, 0, 1)))

    quads, uvs, ao, normals = [], [], [], []
    for c in tips:
        depth, cn = crown(c)
        under = c.z < 3.2 + 2.5 * max(0.0, 1 - c.xy.length / 9.0)  # dessous dégagé : tronc et charpentières visibles
        if under or (depth < 0.55 and rnd.random() < 0.75):  # cœur de couronne : invisible, on éclaircit
            continue
        radius = rnd.uniform(0.8, 1.9)
        for _ in range(cards_per_clump):
            d = _rand_unit(rnd)
            if d.dot(cn) < -0.2:
                d = -d
            pos = c + d * radius * (0.45 + 0.55 * rnd.random() ** 0.5)
            n = _rand_unit(rnd)  # orientation libre : jamais toutes de tranche au bord ; la lumière vient des normales
            n = Vector((n.x, n.y, n.z * 0.5)).normalized()
            up = Vector((0, 0, 1)) - n * n.z
            up = up.normalized() if up.length > 0.2 else _perp(n)
            up = _deviate(up, math.radians(rnd.uniform(0, 40)), rnd.uniform(0, math.tau))
            up = (up - n * up.dot(n)).normalized()
            right = up.cross(n).normalized()
            size = rnd.uniform(1.1, 1.7)
            quads.append(_quad(pos, right, up, size, size))
            cu, cv = rnd.randint(0, 1) * 0.5, rnd.randint(0, 1) * 0.5
            uvs.append([(cu, cv), (cu + 0.5, cv), (cu + 0.5, cv + 0.5), (cu, cv + 0.5)])
            for v in quads[-1]:
                vd, vn = crown(v)
                local = v - c
                ln = local.normalized() if local.length > 1e-6 else cn
                height = min(max((v.z - lo[2]) / max(hi[2] - lo[2], 1e-3), 0), 1)
                clump_ao = 0.55 + 0.45 * min(max(ln.dot(cn) * 0.5 + 0.5, 0), 1)
                ao.append(clump_ao * (0.35 + 0.65 * vd ** 1.5) * (0.75 + 0.25 * height))
                normals.append((ln * 0.4 + vn * 0.6).normalized())
    return _cards_mesh("LiveOak_Leaves", quads, uvs, ao, normals)


def build_moss(rnd, wood, branches):
    hosts = [b for b in wood if b.level == 1] + branches
    quads, uvs, ao = [], [], []
    for br in hosts:
        n = len(br.pts)
        for i in range(n):
            t = i / (n - 1)
            if not 0.2 < t < 0.9 or rnd.random() > (0.05 if br.level == 1 else 0.015):
                continue
            top = br.pts[i] - Vector((0, 0, br.rads[i] * 0.8))
            h, w = rnd.uniform(0.9, 2.2), rnd.uniform(0.45, 0.8)
            az = rnd.uniform(0, math.pi)
            for a in (az, az + math.pi / 2):
                right = Vector((math.cos(a), math.sin(a), 0))
                quads.append(_quad(top - Vector((0, 0, h)), right, Vector((0, 0, 1)), w, h, anchor_bottom=True))
                uvs.append([(0, 0), (1, 0), (1, 1), (0, 1)])
                ao += [0.6, 0.6, 0.9, 0.9]
    return _cards_mesh("LiveOak_Moss", quads, uvs, ao)


# ------------------------------------------------------------------ assemblage
def _reset_collection():
    coll = bpy.data.collections.get(COLLECTION)
    if coll:
        for obj in list(coll.objects):
            data = obj.data
            bpy.data.objects.remove(obj)
            if data and data.users == 0:
                bpy.data.meshes.remove(data)
    else:
        coll = bpy.data.collections.new(COLLECTION)
        bpy.context.scene.collection.children.link(coll)
    return coll


def build(seed=1, height=13.0, spread=12.0, out_dir=None):
    rnd = random.Random(seed)
    rng = np.random.default_rng(seed)
    coll = _reset_collection()
    trunk_h, wood, branches, twigs = build_skeleton(rnd, height, spread)

    bark = bark_material()
    leaves_mat = card_material("LiveOak_Leaves", _to_image("live_oak_leaves", leaf_atlas(rng), out_dir), 0.6)
    moss_mat = card_material("LiveOak_Moss", _to_image("live_oak_moss", moss_texture(rng), out_dir), 0.85)

    parts = [
        _curve_mesh("LiveOak_Trunk", [b for b in wood if b.level == 0], 4, coll),
        _curve_mesh("LiveOak_Limbs", [b for b in wood if b.level == 1], 2, coll),
        _curve_mesh("LiveOak_Branches", branches, 1, coll),
    ]
    objs = []
    for me in parts:
        me.materials.append(bark)
        objs.append(bpy.data.objects.new(me.name, me))
    leaves = build_foliage(rnd, wood, branches, twigs)
    leaves.materials.append(leaves_mat)
    moss = build_moss(rnd, wood, branches)
    moss.materials.append(moss_mat)
    objs += [bpy.data.objects.new(leaves.name, leaves), bpy.data.objects.new(moss.name, moss)]
    for obj in objs:
        coll.objects.link(obj)

    stats = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs}
    allv = np.vstack([np.array([v.co[:] for v in o.data.vertices]) for o in objs])
    stats["total"] = sum(stats.values())
    stats["size_m"] = tuple(np.round(allv.max(0) - allv.min(0), 1))
    stats["cards"] = len(leaves.polygons)
    return stats


# ------------------------------------------------------------------ aperçu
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
        noise = _node(nt, "ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 0.4
        ramp = _node(nt, "ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = (0.05, 0.13, 0.02, 1)
        ramp.color_ramp.elements[1].color = (0.10, 0.21, 0.04, 1)
        nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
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

    cam = bpy.data.objects.get("Camera")
    if cam:
        cam.location = (8.0, -34.0, 1.6)
        cam.data.lens = 26
        target = Vector((0, 0, 5.5))
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    try:
        scene.eevee.use_raytracing = True
    except AttributeError:
        pass
