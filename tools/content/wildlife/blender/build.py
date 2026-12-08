"""Oiseaux : un GLB par espèce (quatre maillages ground_lod0/1, fly_lod0/1), `rig.json` et `SOURCES.md`.

    blender -b --factory-startup --python-exit-code 1 --python tools/content/wildlife/blender/build.py -- \
        --species white_ibis --out content/wildlife

Une espèce = un fichier `species/<id>.py` qui définit `SPEC` (proportions en mètres, zones de couleur). Envergure et longueur
viennent de `content/wildlife/species.json`. Géométrie écrite dans le repère GLB (Y haut, bec vers -Z, droite +X), puis convertie.
Textures procédurales (graine fixe) : une seule texture 256x256 incorporée, une zone de 64x64 par partie du corps.
Code de sortie non nul si une exception survient ou si un budget de triangles est dépassé.
"""
import argparse
import importlib.util
import json
import math
import os
import sys
import tempfile
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "blender", "vegetation"))

import bpy  # noqa: E402
import numpy as np  # noqa: E402

import common as C  # noqa: E402

DATE = "2026-12-07"
BUDGET = (300, 60)  # triangles : niveau de détail 0, niveau de détail 1
TEX = 256
GRID = 4  # 4x4 zones de 64 px
ZONES = ["body", "neck", "head", "bill", "legs", "tail", "wing_top", "wing_bot", "wing_fold"]
MARGIN = 0.08


class BudgetError(Exception):
    pass


# ------------------------------------------------------------------ petits outils vectoriels
def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def mul(a, k):
    return (a[0] * k, a[1] * k, a[2] * k)


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def norm(a):
    n = math.sqrt(dot(a, a))
    return (a[0] / n, a[1] / n, a[2] / n)


def P(f, y, x=0.0):
    """Point du plan de symétrie : f = distance vers l'avant (bec), repère GLB (z = -f)."""
    return (x, y, -f)


def zuv(zone, a, b):
    cell = ZONES.index(zone)
    cx, cy = cell % GRID, cell // GRID
    return ((cx + MARGIN + a * (1 - 2 * MARGIN)) / GRID, 1.0 - (cy + MARGIN + b * (1 - 2 * MARGIN)) / GRID)


class Mesh:
    def __init__(self):
        self.v, self.vc, self.f, self.uv = [], [], [], []

    def vert(self, p, centre=None):
        self.v.append(tuple(float(c) for c in p))
        self.vc.append(None if centre is None else tuple(float(c) for c in centre))
        return len(self.v) - 1

    def tri(self, i, j, k, uvs, want=None):
        """Triangle orienté pour que sa normale regarde vers `want` (ou vers l'extérieur de l'axe de chaque sommet)."""
        a, b, c = self.v[i], self.v[j], self.v[k]
        n = cross(sub(b, a), sub(c, a))
        if want is None:
            want = (0.0, 0.0, 0.0)
            for idx in (i, j, k):
                if self.vc[idx] is not None:
                    want = add(want, sub(self.v[idx], self.vc[idx]))
        if dot(n, want) < 0:
            j, k = k, j
            uvs = [uvs[0], uvs[2], uvs[1]]
        self.f.append((i, j, k))
        self.uv.append(uvs)

    def tris(self):
        return len(self.f)


def plate(m, quad, zone, want):
    """Plaque double face (a, b, c, d) : quatre triangles."""
    ids = [m.vert(p) for p in quad]
    uvs = [zuv(zone, 0, 0), zuv(zone, 1, 0), zuv(zone, 1, 1), zuv(zone, 0, 1)]
    for sign in (1, -1):
        w = mul(want, sign)
        m.tri(ids[0], ids[1], ids[2], [uvs[0], uvs[1], uvs[2]], w)
        m.tri(ids[0], ids[2], ids[3], [uvs[0], uvs[2], uvs[3]], w)
    # les sommets sont partagés : la face arrière réutilise les mêmes indices avec l'ordre inverse (voir tri)


def fold_a(phi):
    phi = phi % (2 * math.pi)
    return min(phi, 2 * math.pi - phi) / math.pi


def loft(m, st, sides, zones, cap_end=False):
    """Tube le long de la polyligne `st` [{c, rx, ry, pt}] (de la queue vers l'avant) ; `zones` : une zone par tronçon.
    Les points (`pt`) referment le tube en un sommet. Origine des anneaux : en haut (angle 0), à plat dans le repère local."""
    n = len(st)
    tang = []
    for k in range(n):
        a, b = st[max(k - 1, 0)]["c"], st[min(k + 1, n - 1)]["c"]
        tang.append(norm(sub(b, a)))
    rings = []
    for k, s in enumerate(st):
        c = tuple(s["c"])
        if s.get("pt"):
            rings.append([m.vert(c, c)])
            continue
        nn = norm(cross((1.0, 0.0, 0.0), tang[k]))
        xx = norm(cross(tang[k], nn))
        ring = []
        for i in range(sides):
            phi = 2 * math.pi * i / sides
            p = add(c, add(mul(xx, s["rx"] * math.sin(phi)), mul(nn, s["ry"] * math.cos(phi))))
            ring.append(m.vert(p, c))
        rings.append(ring)
    # plages de zones contiguës, pour étaler la coordonnée b
    runs = []
    for k in range(n - 1):
        if k > 0 and zones[k] == zones[k - 1]:
            runs[-1][1] = k
        else:
            runs.append([k, k])
    run_of = {}
    for r in runs:
        for k in range(r[0], r[1] + 1):
            run_of[k] = r
    for k in range(n - 1):
        r0, r1 = run_of[k]
        cnt = r1 - r0 + 1
        b0, b1 = (k - r0) / cnt, (k - r0 + 1) / cnt
        zone = zones[k]
        A, B = st[k], st[k + 1]
        for i in range(sides):
            i2 = (i + 1) % sides
            a0, a1 = fold_a(2 * math.pi * i / sides), fold_a(2 * math.pi * (i + 1) / sides)
            am = 0.5 * (a0 + a1)
            if A.get("pt") and B.get("pt"):
                continue
            if A.get("pt"):
                m.tri(rings[k][0], rings[k + 1][i], rings[k + 1][i2],
                      [zuv(zone, am, b0), zuv(zone, a0, b1), zuv(zone, a1, b1)])
            elif B.get("pt"):
                m.tri(rings[k][i], rings[k][i2], rings[k + 1][0],
                      [zuv(zone, a0, b0), zuv(zone, a1, b0), zuv(zone, am, b1)])
            else:
                u00, u01, u11, u10 = zuv(zone, a0, b0), zuv(zone, a1, b0), zuv(zone, a1, b1), zuv(zone, a0, b1)
                m.tri(rings[k][i], rings[k][i2], rings[k + 1][i2], [u00, u01, u11])
                m.tri(rings[k][i], rings[k + 1][i2], rings[k + 1][i], [u00, u11, u10])
    if cap_end and not st[-1].get("pt"):
        c = tuple(st[-1]["c"])
        apex = m.vert(c, None)
        zone = zones[-1]
        for i in range(sides):
            i2 = (i + 1) % sides
            m.tri(apex, rings[-1][i], rings[-1][i2], [zuv(zone, 0.5, 1), zuv(zone, 0.2, 1), zuv(zone, 0.8, 1)], tang[-1])
    return rings


# ------------------------------------------------------------------ construction d'un oiseau
def deg(x):
    return math.radians(x)


def head_and_bill(m, sp, lod, J, hdir_deg, sides, zone_head, S_zones):
    """Anneaux de la tête (J, H1, H2, bout) et bec. Retourne les stations de tête et ajoute le bec à `m`."""
    hl = sp["head_len"]
    hd = deg(hdir_deg)
    hdir = (math.cos(hd), -math.sin(hd))
    hr, hy = sp["head_r"], sp["head_ry"]

    def at(t):
        return (J[0] + hdir[0] * hl * t, J[1] + hdir[1] * hl * t)

    head = [dict(c=P(*at(0.38)), rx=hr, ry=hy), dict(c=P(*at(0.78)), rx=0.7 * hr, ry=0.7 * hy), dict(c=P(*at(1.02)), pt=True)]
    if lod == 1:
        head = [head[0], head[2]]
    # bec
    bd = deg(hdir_deg + sp["bill_down_deg"])
    bdir = (math.cos(bd), -math.sin(bd))
    start = at(0.70)
    bl, br = sp["bill_len"], sp["bill_r"]

    def bp(t):
        return (start[0] + bdir[0] * bl * t, start[1] + bdir[1] * bl * t - sp["bill_curve"] * t * t)

    fl = sp.get("bill_flat", 0.7)
    if lod == 0:
        bst = [dict(c=P(*bp(0.0)), rx=br * 1.15 * fl, ry=br * 1.15), dict(c=P(*bp(0.4)), rx=br * 0.85 * fl, ry=br * 0.85),
               dict(c=P(*bp(0.75)), rx=br * 0.55 * fl, ry=br * 0.55), dict(c=P(*bp(1.0)), pt=True)]
    else:
        bst = [dict(c=P(*bp(0.0)), rx=br * 1.15 * fl, ry=br * 1.15), dict(c=P(*bp(1.0)), pt=True)]
    return head, bst


def build_pose(sp, lod, pose, info):
    """Maillage `ground` ou `fly` au niveau `lod`. `info` reçoit les mesures du rig."""
    m = Mesh()
    sides = (8 if pose == "ground" else 6) if lod == 0 else 4
    bl, rx, ry = sp["body_len"], sp["body_rx"], sp["body_ry"]
    nl, nr = sp["neck_len"], sp["neck_r"]
    if pose == "ground":
        s = deg(sp["stance_deg"])
        d, nrm = (math.cos(s), math.sin(s)), (-math.sin(s), math.cos(s))
        hc = sp["leg_len"] + 0.55 * ry + 0.25 * bl * math.sin(s)

        def at(t, off=0.0):
            return (d[0] * t + nrm[0] * off, hc + d[1] * t + nrm[1] * off)

        S = at(bl / 2)
        nd = deg(sp["neck_deg"])
        N1 = (S[0] + math.cos(nd) * nl * 0.5 + sp["neck_bend"], S[1] + math.sin(nd) * nl * 0.5)
        J = (S[0] + math.cos(nd) * nl, S[1] + math.sin(nd) * nl)
        hdir_deg = sp["head_down_deg"]
        tail_dir = d
        tail_root, tail_end = at(-0.4 * bl), at(-bl / 2 - sp["tail_len"])
    else:
        d = (1.0, 0.0)

        def at(t, off=0.0):
            return (t, off)

        S = at(bl / 2)
        fn = sp["fly_neck"]
        N1 = (S[0] + nl * fn * 0.5, 0.02)
        J = (S[0] + nl * fn, 0.03)
        hdir_deg = sp["fly_head_down_deg"]
        tail_root, tail_end = at(-0.4 * bl), at(-bl / 2 - sp["tail_len"])
    head, bill = head_and_bill(m, sp, lod, J, hdir_deg, sides, "head", None)
    sr = max(nr * 1.5, 0.55 * rx)
    if lod == 0:
        st = [dict(c=P(*at(-bl / 2)), pt=True), dict(c=P(*at(-0.32 * bl)), rx=0.75 * rx, ry=0.8 * ry), dict(c=P(*at(0)), rx=rx, ry=ry),
              dict(c=P(*at(0.32 * bl)), rx=0.9 * rx, ry=0.92 * ry), dict(c=P(*S), rx=sr, ry=sr),
              dict(c=P(*N1), rx=nr * 1.15, ry=nr * 1.15), dict(c=P(*J), rx=nr, ry=nr)] + head
        zones = ["body"] * 4 + ["neck"] * 2 + ["head"] * 3
    else:
        st = [dict(c=P(*at(-bl / 2)), pt=True), dict(c=P(*at(0)), rx=rx, ry=ry)]
        if pose == "ground":
            st.append(dict(c=P(*S), rx=sr, ry=sr))
        st += [dict(c=P(*J), rx=nr, ry=nr)] + head
        zones = ["body"] + (["body", "neck"] if pose == "ground" else ["neck"]) + ["head", "head"]
    loft(m, st, sides, zones)
    loft(m, bill, 4, ["bill"] * (len(bill) - 1))
    # queue
    tr, tw = 0.55 * rx, sp["tail_w"] / 2
    if lod == 0:
        loft(m, [dict(c=P(*tail_root), rx=tr, ry=0.012), dict(c=P(*tail_end), rx=tw, ry=0.004)], 4, ["tail"], cap_end=True)
    else:
        plate(m, [P(*tail_root, x=-tr), P(*tail_root, x=tr), P(*tail_end, x=tw), P(*tail_end, x=-tw)], "tail", (0, 1, 0))
    # pattes
    lr = sp["leg_r"]
    if pose == "ground":
        f0 = 0.02
        for sx in (-1, 1):
            x = sx * rx * 0.45
            top = hc - 0.6 * ry
            if lod == 0:
                loft(m, [dict(c=(x, top, -f0), rx=lr, ry=lr), dict(c=(x, 0.0, -f0), rx=lr, ry=lr)], 4, ["legs"])
                toe = min(0.35 * sp["leg_len"], 0.07)
                plate(m, [(x - 0.012, 0.0, -f0), (x + 0.012, 0.0, -f0), (x + 0.012, 0.0, -(f0 + toe)), (x - 0.012, 0.0, -(f0 + toe))],
                      "legs", (0, 1, 0))
            else:
                plate(m, [(x, top, -f0 + 2 * lr), (x, top, -f0 - 2 * lr), (x, 0.0, -f0 - 2 * lr), (x, 0.0, -f0 + 2 * lr)], "legs", (1, 0, 0))
        info["neckForwardMeters"] = J[0]
        info["neckHeightMeters"] = J[1]
        info["headPitchDownDeg"] = sp["head_pitch_deg"]
    else:
        if lod == 0:
            for sx in (-1, 1):
                x = sx * rx * 0.4
                loft(m, [dict(c=(x, -0.45 * ry, 0.25 * bl), rx=lr, ry=lr),
                         dict(c=(x, -0.45 * ry, 0.25 * bl + sp["fly_leg_trail"]), rx=lr, ry=lr)], 4, ["legs"])
    if pose == "ground":
        if lod == 0:
            for sx in (-1, 1):
                x = sx * rx * 0.88
                f_ = [dict(c=(x, at(0.3 * bl, 0.35 * ry)[1], -at(0.3 * bl, 0.35 * ry)[0]), pt=True),
                      dict(c=(x, at(0.12 * bl, 0.35 * ry)[1], -at(0.12 * bl, 0.35 * ry)[0]), rx=0.28 * rx, ry=0.75 * ry),
                      dict(c=(x, at(-0.2 * bl, 0.3 * ry)[1], -at(-0.2 * bl, 0.3 * ry)[0]), rx=0.25 * rx, ry=0.65 * ry),
                      dict(c=(x, at(-0.55 * bl, 0.2 * ry)[1], -at(-0.55 * bl, 0.2 * ry)[0]), pt=True)]
                # les stations vont de l'avant vers l'arrière : on les inverse (queue vers l'avant)
                f2 = []
                for e in reversed(f_):
                    e = dict(e)
                    e["c"] = (x, e["c"][1], e["c"][2])
                    f2.append(e)
                loft(m, f2, 4, ["wing_fold"] * 3)
    return m


def sh_of(m):
    return max(abs(v[0]) for v in m.v)


def add_wings(m, sp, lod, sh, yS, hs):
    """Ailes à plat : grille span x corde, faces haute et basse ; au moins 4 segments au-delà de l'épaule en lod0."""
    N = 6 if lod == 0 else 3
    R = 3 if lod == 0 else 2
    xs = ([0.5 * sp["body_rx"]] if lod == 0 else []) + [sh + (hs - sh) * i / N for i in range(N + 1)]
    cr, ct, lead, sweep, thick = sp["wing_chord_root"], sp["wing_chord_tip"], sp["wing_lead"], sp["wing_sweep"], sp["wing_thick"]
    for sign in (1, -1):
        top, bot = [], []
        for i, x in enumerate(xs):
            u = max(0.0, (x - sh) / (hs - sh))
            ch = cr + (ct - cr) * (u ** 1.2)
            z_le = -lead + sweep * u
            t = thick * (1 - 0.75 * u)
            rt, rb = [], []
            for j in range(R):
                fr = j / (R - 1)
                z = z_le + ch * fr
                mid = 0.0 if j in (0, R - 1) else 1.0
                rt.append(m.vert((sign * x, yS + t * mid, z)))
                rb.append(m.vert((sign * x, yS - 0.6 * t * mid, z)))
            top.append(rt)
            bot.append(rb)
        n = len(xs)
        for i in range(n - 1):
            for j in range(R - 1):
                a0, a1 = i / (n - 1), (i + 1) / (n - 1)
                b0, b1 = j / (R - 1), (j + 1) / (R - 1)
                for grid, zone, want in ((top, "wing_top", (0, 1, 0)), (bot, "wing_bot", (0, -1, 0))):
                    p00, p10, p11, p01 = grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]
                    u00, u10, u11, u01 = zuv(zone, a0, b0), zuv(zone, a1, b0), zuv(zone, a1, b1), zuv(zone, a0, b1)
                    m.tri(p00, p10, p11, [u00, u10, u11], want)
                    m.tri(p00, p11, p01, [u00, u11, u01], want)


# ------------------------------------------------------------------ textures
def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def paint(sp, seed):
    """Atlas RGBA (TEX, TEX, 4) : une zone par partie, dégradé c -> c2, bout de couleur, grain de plumes. Couleurs sRGB 0-255."""
    rng = np.random.default_rng(seed)
    grain = C._periodic_noise(rng, TEX, TEX, 0.12, 0.05)
    fine = C._periodic_noise(rng, TEX, TEX, 0.35, 0.35)
    img = np.ones((TEX, TEX, 4))
    cell = TEX // GRID
    for idx, name in enumerate(ZONES):
        z = sp["zones"][name]
        cx, cy = idx % GRID, idx // GRID
        yy, xx = np.mgrid[0:cell, 0:cell]
        a, b = (xx + 0.5) / cell, (yy + 0.5) / cell
        c1 = np.array(z["c"], float) / 255.0
        c2 = np.array(z.get("c2", z["c"]), float) / 255.0
        coord = a if z.get("axis", "a") == "a" else b
        e0, e1 = z.get("edge", (0.0, 1.0))
        t = smooth(coord, e0, e1)[..., None]
        col = c1 * (1 - t) + c2 * t
        if "tip" in z:
            tc, start = z["tip"]
            tcoord = a if z.get("tip_axis", "a") == "a" else b
            tt = smooth(tcoord, start, start + 0.08)[..., None]
            col = col * (1 - tt) + (np.array(tc, float) / 255.0) * tt
        sl = (slice(cy * cell, (cy + 1) * cell), slice(cx * cell, (cx + 1) * cell))
        n = z.get("noise", 0.05)
        lum = 1.0 + n * (0.8 * grain[sl] + 0.4 * fine[sl])
        img[sl][..., :3] = np.clip(col * lum[..., None], 0, 1)
    return img


# ------------------------------------------------------------------ Blender
def to_blender(p):
    return (p[0], -p[2], p[1])


def make_object(name, m, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([to_blender(p) for p in m.v], [], [list(f) for f in m.f])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for f in m.uv for uv in f for c in uv])
    me.materials.append(mat)
    me.update()
    for p in me.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def make_material(sid, png):
    mat = bpy.data.materials.new(f"bird_{sid}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = C._principled(mat)
    node = nt.nodes.new("ShaderNodeTexImage")
    node.image = C._load_image(png, f"bird_{sid}", "sRGB")
    node.image.pack()
    node.interpolation = "Linear"
    nt.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def load_spec(sid):
    path = os.path.join(HERE, "species", f"{sid}.py")
    if not os.path.isfile(path):
        raise SystemExit(f"[wildlife] espèce sans modèle : {path}")
    spec = importlib.util.spec_from_file_location(f"wl_{sid}", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod.SPEC


def build_species(sid, out_root, species_info):
    sp = load_spec(sid)
    hs = species_info["wingspanMeters"] / 2
    out = os.path.join(out_root, sid)
    os.makedirs(out, exist_ok=True)
    meshes, info = {}, {}
    for pose in ("ground", "fly"):
        for lod in (0, 1):
            m = build_pose(sp, lod, pose, info)
            if pose == "fly":
                sh = round(sh_of(m) + 0.0005, 4)
                yS = 0.25 * sp["body_ry"]
                add_wings(m, sp, lod, sh, yS, hs)
                info["shoulderHalfWidthMeters"] = sh
                info["shoulderHeightMeters"] = yS
                info["halfSpanMeters"] = hs
            if m.tris() > BUDGET[lod]:
                raise BudgetError(f"{sid} {pose}_lod{lod} : {m.tris()} triangles, budget {BUDGET[lod]}")
            meshes[f"{pose}_lod{lod}"] = m
    tmp = tempfile.mkdtemp(prefix="wildlife_")
    png = os.path.join(tmp, f"{sid}.png")
    C.write_png(png, paint(sp, int(sp.get("seed", 1))))
    mat = make_material(sid, png)
    objs = [make_object(name, m, mat) for name, m in meshes.items()]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"{sid}.glb"), export_format="GLB", use_selection=True, export_yup=True,
                              export_apply=True, export_normals=True, export_texcoords=True, export_image_format="AUTO",
                              export_materials="EXPORT", export_cameras=False, export_lights=False)
    rig = {k: round(float(info[k]), 4) for k in ("shoulderHalfWidthMeters", "shoulderHeightMeters", "halfSpanMeters",
                                                  "neckForwardMeters", "neckHeightMeters", "headPitchDownDeg")}
    with open(os.path.join(out, "rig.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(rig, f, indent=2)
        f.write("\n")
    with open(os.path.join(out, "SOURCES.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# Sources du modèle {sid}\n\n"
                "Aucune ressource externe : maillage et texture sont générés par `tools/content/wildlife/blender/build.py` "
                f"d'après `tools/content/wildlife/blender/species/{sid}.py`. Aucune image de référence copiée.\n\n"
                "| Fichier | Source | Licence | Date |\n|---|---|---|---|\n"
                f"| {sid}.glb | maillage généré (ground/fly, lod0/lod1), texture procédurale incorporée (graine fixe) | CC0 (œuvre du projet) | {DATE} |\n"
                f"| rig.json | mesures du maillage généré | CC0 (œuvre du projet) | {DATE} |\n")
    counts = {k: v.tris() for k, v in meshes.items()}
    print(f"[wildlife] {sid} : triangles {counts} budgets {list(BUDGET)} rig {rig}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--species", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = os.path.abspath(args.out)
    with open(os.path.join(out, "species.json"), encoding="utf-8") as f:
        known = {s["id"]: s for s in json.load(f)["species"]}
    if args.species not in known:
        raise SystemExit(f"[wildlife] espèce inconnue de species.json : {args.species}")
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    t0 = time.time()
    build_species(args.species, out, known[args.species])
    print(f"[wildlife] {args.species} construit en {time.time() - t0:.1f} s")


if __name__ == "__main__":
    try:
        main()
    except BaseException:
        traceback.print_exc()
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(1)
