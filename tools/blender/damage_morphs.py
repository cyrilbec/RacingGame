"""Modèle endommageable (plan 14, contrat-modele-3d.md) : pièces dmg_splitter / dmg_wing et formes dmg_<zone>.

Exécuté dans Blender 5.3 sur le GLB importé (scène vide + import) :
    blender --background --python tools/blender/damage_morphs.py -- <entrée.glb> <vehicle.json> <sortie.glb>
ou, via MCP, `import damage_morphs; damage_morphs.run(entrée, manifeste, sortie, PORSCHE)`.
Pour un autre véhicule : nouvelle configuration (mêmes clés que PORSCHE). Déterministe (graine fixe).
"""
import json
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import islands  # noqa: E402

# Repère Blender après import glTF : +Y = avant, -X = gauche (portière gauche à x < 0).
PORSCHE = {
    "body_meshes": ["Object_96", "Object_208", "Object_242", "Object_90", "Object_93"],
    "split_mesh": "Object_96",
    # Prédicats sur (min, max) monde d'un îlot de triangles.
    "splitter": lambda lo, hi: hi[2] < 0.5 and lo[1] > 1.5 and (hi[1] - lo[1] > 0.1),
    "wing": lambda lo, hi: lo[1] < -1.6 and lo[2] > 0.7,
    "parent": "MAIN_BODY_47",
    "min_tris": 40,
    "seed": 992,
    "falloff": 0.3,
}

ZONES = ["front", "frontLeft", "frontRight", "left", "right", "rearLeft", "rearRight", "rear", "floor", "roof"]


def _smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def _noise(p, seed):
    """Bruit de valeur déterministe 0..1 (grille 0,12 m)."""
    def h(i, j, k):
        r = random.Random((i * 73856093) ^ (j * 19349663) ^ (k * 83492791) ^ seed)
        return r.random()
    s = 1 / 0.12
    x, y, z = p[0] * s, p[1] * s, p[2] * s
    i, j, k = math.floor(x), math.floor(y), math.floor(z)
    fx, fy, fz = _smooth(x - i), _smooth(y - j), _smooth(z - k)
    acc = 0.0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = (fx if a else 1 - fx) * (fy if b else 1 - fy) * (fz if c else 1 - fz)
                acc += w * h(i + a, j + b, k + c)
    return acc


def zone_weight(zone, p, box, fall):
    """(poids 0..1, direction vers l'intérieur) du point monde p pour la zone."""
    (x0, y0, z0), (x1, y1, z1) = box
    x, y, z = p
    df, dr = y1 - y, y - y0            # distance à l'avant / l'arrière
    dl, dri = x - x0, x1 - x           # distance au flanc gauche (x<0) / droit
    cx = lambda c, w: _smooth(1 - abs(x - c) / w)
    cy = lambda c, w: _smooth(1 - abs(y - c) / w)
    fa = lambda d: _smooth(1 - d / fall)
    if zone == "front":
        return fa(df) * cx(0, 0.55), Vector((0, -1, 0))
    if zone == "rear":
        return fa(dr) * cx(0, 0.55), Vector((0, 1, 0))
    if zone == "frontLeft":
        return fa(min(df, dl * 1.3)) * cx(x0 + 0.35, 0.65) * _smooth((y - (y1 - 1.1)) / 0.6), Vector((0.6, -0.8, 0))
    if zone == "frontRight":
        return fa(min(df, dri * 1.3)) * cx(x1 - 0.35, 0.65) * _smooth((y - (y1 - 1.1)) / 0.6), Vector((-0.6, -0.8, 0))
    if zone == "rearLeft":
        return fa(min(dr, dl * 1.3)) * cx(x0 + 0.35, 0.65) * _smooth(((y0 + 1.1) - y) / 0.6), Vector((0.6, 0.8, 0))
    if zone == "rearRight":
        return fa(min(dr, dri * 1.3)) * cx(x1 - 0.35, 0.65) * _smooth(((y0 + 1.1) - y) / 0.6), Vector((-0.6, 0.8, 0))
    if zone == "left":
        return fa(dl) * cy((y0 + y1) / 2, (y1 - y0) / 2 - 0.5), Vector((1, 0, 0))
    if zone == "right":
        return fa(dri) * cy((y0 + y1) / 2, (y1 - y0) / 2 - 0.5), Vector((-1, 0, 0))
    if zone == "floor":
        return fa(z - z0), Vector((0, 0, 1))
    if zone == "roof":
        return fa(z1 - z), Vector((0, 0, -1)) if z1 - z < fall else Vector((0, 0, -1))
    raise ValueError(zone)


def _unique_data(o):
    if o.data.users > 1:
        o.data = o.data.copy()


def separate_parts(cfg):
    """Sépare dmg_splitter et dmg_wing de la carrosserie ; retourne {nom: objet}."""
    obj = bpy.data.objects[cfg["split_mesh"]]
    labels, n = islands.face_islands(obj.data)
    stats = islands.island_stats(obj, (labels, n))
    kinds = {}
    for i, cnt, lo, hi in stats:
        if cnt < cfg["min_tris"]:
            continue
        if cfg["splitter"](lo, hi):
            kinds[i] = "dmg_splitter"
        elif cfg["wing"](lo, hi):
            kinds[i] = "dmg_wing"
    groups = [kinds.get(lab) for lab in labels]
    parts = islands.split_faces(obj, groups, lambda k: k)
    parent = bpy.data.objects[cfg["parent"]]
    for name, o in parts.items():
        o.parent = parent
        o.matrix_world = obj.matrix_world.copy()
        print("separé", name, len(o.data.polygons), "triangles")
    return parts


def add_morphs(cfg, specs):
    """Ajoute une forme dmg_<zone> par zone sur chaque maillage de carrosserie."""
    objs = [bpy.data.objects[n] for n in cfg["body_meshes"]]
    pts = []
    for o in objs:
        pts += [o.matrix_world @ v.co for v in o.data.vertices]
    box = ((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)),
           (max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    for o in objs:
        _unique_data(o)
        if o.data.shape_keys is None:
            o.shape_key_add(name="Basis", from_mix=False)
        inv = o.matrix_world.inverted().to_3x3()
        for zone in ZONES:
            crush = specs[zone]["maxCrushMeters"]
            sk = o.shape_key_add(name="dmg_" + zone, from_mix=False)
            moved = 0
            for i, v in enumerate(o.data.vertices):
                p = o.matrix_world @ v.co
                w, d = zone_weight(zone, p, box, cfg["falloff"])
                if w <= 1e-4:
                    continue
                d = d.normalized()
                crinkle = 0.7 + 0.3 * _noise(p, cfg["seed"] + ZONES.index(zone))
                disp = d * (crush * w * crinkle)
                sk.data[i].co = v.co + inv @ disp
                moved += 1
            if moved == 0:
                o.shape_key_remove(sk)
            else:
                print(o.name, "dmg_" + zone, moved, "sommets")


def export(path):
    for o in list(bpy.data.objects):
        if o.type in {"CAMERA", "LIGHT"} or o.name == "Cube":
            bpy.data.objects.remove(o, do_unlink=True)
    for o in bpy.data.objects:
        o.hide_viewport = False
        o.hide_set(False)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_morph=True,
                              export_morph_normal=False, export_apply=False, export_cameras=False,
                              export_lights=False, use_visible=False)


def run(glb_in, manifest, glb_out, cfg=PORSCHE, do_export=True):
    specs = json.load(open(manifest, encoding="utf-8"))["physics"]["damage"]["zones"]
    separate_parts(cfg)
    add_morphs(cfg, specs)
    if do_export:
        export(glb_out)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=a[0])
    run(a[0], a[1], a[2])
