"""Prépare le GLB Sketchfab de la Mercedes-AMG GT3 Evo pour RacingGame (Blender, arrière-plan).

Usage : blender --background --python tools/content/blender/prepare_amg_gt3.py -- <source.glb> <sortie.glb> [<sortie.blend>]
(chemins absolus conseillés)

1. Importe le GLB brut, supprime la chaîne de matrices Sketchfab, oriente le véhicule (avant +Y, haut +Z dans
   Blender, soit -Z / +Y dans Godot après export).
2. Sépare par îlots de triangles (sommets de même position regroupés, attributs conservés) : quatre roues
   (WheelFrontLeft... avec `Tire`, `Rim`, `<Roue>Caliper`, origine au moyeu), volant, écran, LED, filets,
   pare-brise, rétroviseurs, essuie-glaces, feux stop (matériau `BrakeLamps`).
3. Exporte le GLB, renomme les nœuds (suffixe `@...` retiré) et recopie l'attribution Sketchfab dans `asset.extras`.

Les règles de sélection (boîtes, numéros d'îlots) sont propres à ce modèle ; elles sont vérifiées par des
assertions sur les nombres de triangles. Le module `islands.py` voisin est réutilisable pour un autre modèle.
"""
import json
import math
import os
import struct
import sys
from collections import defaultdict

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import islands  # noqa: E402

PREFIX = "MI_Mercedes_AMG_GT3_Evo_"
ATTRIBUTION = {
    "author": "vecarz (https://sketchfab.com/heynic)",
    "license": "CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)",
    "source": "https://sketchfab.com/3d-models/mercedes-amg-gt3-evo-2020-wwwvecarzcom-39e77243109f4e5cb7134b6f31c8f619",
    "title": "Mercedes AMG GT3 Evo 2020 | www.vecarz.com",
}
STEER_BOX = ((-0.575, -0.22), (-0.185, 0.0), (0.6, 0.82))
WIPER_RIGHT = {0: 872, 6: 248, 7: 144, 9: 104, 5: 24, 10: 16, 13: 12}
WIPER_LEFT = {1: 872, 3: 248, 4: 144, 11: 184, 2: 24, 8: 16, 12: 12}


def mat_name(obj):
    if not obj.data.materials:
        return ""
    name = obj.data.materials[0].name
    return name[len(PREFIX):] if name.startswith(PREFIX) else name


def center(lo, hi):
    return [(a + b) / 2 for a, b in zip(lo, hi)]


def inside(lo, hi, box, eps=0.0):
    return all(box[k][0] - eps <= lo[k] and hi[k] <= box[k][1] + eps for k in range(3))


def load_and_orient(src):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in [o for o in bpy.data.objects if o.type != 'MESH']:
        bpy.data.objects.remove(o)
    rot = Matrix.Rotation(math.radians(90), 4, 'Z')
    bpy.context.view_layer.update()
    for o in bpy.data.objects:
        o.data.transform(rot @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    bpy.context.view_layer.update()


def wheel_hubs():
    tyre = next(o for o in bpy.data.objects if mat_name(o) == "Tyre_Inst")
    hubs = []
    for _, n, lo, hi in islands.island_stats(tyre):
        assert n == 1848
        hubs.append(Vector(center(lo, hi)))
    assert len(hubs) == 4
    return hubs


def wheel_name(hub):
    return ("WheelFront" if hub.y > 0 else "WheelRear") + ("Left" if hub.x < 0 else "Right")


def classify(hubs):
    """Retourne ({clé: [objets]}, LED) après séparation par îlots des maillages concernés."""
    out = defaultdict(list)
    leds = []

    def near_hub(c):
        best = None
        for h, hub in enumerate(hubs):
            d = math.hypot(c[1] - hub.y, c[2] - hub.z)
            if d < 0.37 and abs(c[0] - hub.x) < 0.25:
                best = (h, d) if best is None or d < best[1] else best
        return best

    for obj in list(bpy.data.objects):
        mat = mat_name(obj)
        labels_n = islands.face_islands(obj.data)
        stats = islands.island_stats(obj, labels_n)
        key_of = {}
        for i, n, lo, hi in stats:
            c = center(lo, hi)
            key = None
            nh = near_hub(c)
            if mat == "Tyre_Inst":
                key = ("tire", nh[0])
            elif mat in ("Rim_Inst", "Brake_Disc_Inst"):
                key = ("wheel", nh[0])
            elif mat == "Caliper_Inst":
                key = ("caliper", nh[0])
            elif mat == "Suspension_Inst" and nh and n <= 160 and nh[1] <= 0.17 and abs(c[0] - hubs[nh[0]].x) <= 0.1:
                key = ("wheel", nh[0])
            elif mat == "Grille_Logo" and nh:
                key = ("wheel", nh[0])
            elif "Steering_Wheel" in mat:
                key = ("steer",)
            elif mat == "Cockpit_Screen":
                key = ("display",)
            elif mat == "Interactive_Lights":
                leds.append((c[0], i))
                key = ("led", i)
            elif mat in ("Net_Share", "stitches_Share"):
                key = ("netdoor",) if c[0] < -0.5 else ("harness",)
            elif mat == "windows_Glass_Inst" and n >= 400 and lo[1] > -0.12 and hi[1] > 0.5:
                key = ("windshield",)
            elif mat == "WorldGridMaterial":
                if n == 63:
                    key = ("mirL",) if c[0] < 0 else ("mirR",)
                elif n == 44:
                    key = ("mirC",)
            elif mat == "Interior_Details" and n == 938 and inside(lo, hi, ((-0.12, 0.12), (0.05, 0.13), (1.0, 1.11))):
                key = ("mirCbox",)
            elif mat == "Interior_Details" and len(obj.data.polygons) == 2920:
                if i in WIPER_RIGHT:
                    assert n == WIPER_RIGHT[i], (i, n)
                    key = ("wiperR",)
                elif i in WIPER_LEFT:
                    assert n == WIPER_LEFT[i], (i, n)
                    key = ("wiperL",)
            elif mat == "Lights" and len(obj.data.polygons) == 4348 and (n == 450 or (n <= 50 and abs(c[2] - 0.7) < 0.02)):
                key = ("brake",)
            if (key is None and "Steering_Wheel" not in mat and mat not in ("Cockpit_Screen", "Interactive_Lights")
                    and mat not in ("Interior_Chassis", "Seat") and inside(lo, hi, STEER_BOX, 0.005)):
                key = ("steer",)
            key_of[i] = key
        groups = [key_of[l] for l in labels_n[0]]
        if all(g is None for g in groups):
            continue
        parts = islands.split_faces(obj, groups, lambda k, o=obj: f"{o.name}~{'_'.join(map(str, k))}")
        for k, p in parts.items():
            out[k].append(p)
        if len(obj.data.polygons) == 0:
            bpy.data.objects.remove(obj)
    return out, leds


def join(objs):
    first = objs[0]
    if len(objs) > 1:
        with bpy.context.temp_override(active_object=first, selected_editable_objects=objs, selected_objects=objs):
            bpy.ops.object.join()
    return first


def set_origin(obj, origin):
    obj.data.transform(Matrix.Translation(-Vector(origin)))
    obj.location = origin


def make_empty(name, location=(0, 0, 0)):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.location = location
    return e


def solid_material(name, color, emission=None, metallic=0.0, roughness=0.5):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = color
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = roughness
    if emission:
        b.inputs["Emission Color"].default_value = emission
        b.inputs["Emission Strength"].default_value = 2.0
    return m


def assemble(parts, leds, hubs):
    body, cockpit, cabin = make_empty("Body"), make_empty("Cockpit"), make_empty("Cabin")
    report = {}

    def single(key, name, parent, origin=None, material=None):
        objs = parts.get(key)
        if not objs:
            return None
        o = join(objs)
        o.name = o.data.name = name
        if material:
            o.data.materials.clear()
            o.data.materials.append(material)
        if origin is not None:
            set_origin(o, origin)
        o.parent = parent
        report[name] = len(o.data.polygons)
        return o

    for h, hub in enumerate(hubs):
        wname = wheel_name(hub)
        grp = make_empty(wname, hub)
        # Godot rend les noms uniques dans toute la scène importée : noms explicites par roue.
        suffix = wname[len("Wheel"):]
        for kind, final in (("tire", f"Tire{suffix}"), ("wheel", f"Rim{suffix}"), ("caliper", f"{wname}Caliper")):
            objs = parts.get((kind, h))
            assert objs, (kind, h)
            o = join(objs)
            o.name = o.data.name = f"{final}@{wname}"
            set_origin(o, hub)
            o.parent = grp
            o.location = (0, 0, 0)
            report[f"{wname}/{final}"] = len(o.data.polygons)
    pts = [v.co for o in parts[("steer",)] for v in o.data.vertices]
    lo = [min(p[k] for p in pts) for k in range(3)]
    hi = [max(p[k] for p in pts) for k in range(3)]
    single(("steer",), "SteeringWheel", cockpit, origin=center(lo, hi))
    single(("display",), "Display", cockpit)
    for rank, (_, i) in enumerate(sorted(leds)):
        single(("led", i), f"Led_{rank:02d}", cockpit)
    mirror = solid_material("MirrorGlass", (0.8, 0.8, 0.8, 1), metallic=1.0, roughness=0.03)
    single(("mirC",), "CenterMirror", cockpit, material=mirror)
    single(("mirCbox",), "CenterMirrorHousing", cockpit)
    single(("mirL",), "MirrorLeft", body, material=mirror)
    single(("mirR",), "MirrorRight", body, material=mirror)
    single(("windshield",), "Windshield", body)
    for side, key in (("Left", ("wiperL",)), ("Right", ("wiperR",))):
        o = join(parts[key])
        small = [s for s in islands.island_stats(o) if s[1] == 16]
        pivot = center(*min(small, key=lambda s: center(s[2], s[3])[0])[2:4])
        o.name = o.data.name = f"Wiper{side}"
        set_origin(o, pivot)
        o.parent = body
        report[o.name] = (len(o.data.polygons), [round(x, 3) for x in pivot])
    lamp = solid_material("BrakeLamps", (0.6, 0.0, 0.0, 1), emission=(1.0, 0.0, 0.0, 1), roughness=0.3)
    single(("brake",), "BrakeLamps", body, material=lamp)
    single(("harness",), "Harness", cabin)
    single(("netdoor",), "WindowNet", cabin)
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.parent is None:
            o.name = o.data.name = o.name.split("~")[0]
            o.parent = body
    return report


def rewrite_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, version, _ = struct.unpack("<4sII", data[:12])
    jlen, _ = struct.unpack("<I4s", data[12:20])
    doc = json.loads(data[20:20 + jlen])
    rest = data[20 + jlen:]
    for coll in ("nodes", "meshes", "materials"):
        for item in doc.get(coll, ()):
            if "name" in item:
                item["name"] = item["name"].split("@")[0]
    doc["asset"].setdefault("extras", {}).update(ATTRIBUTION)
    blob = json.dumps(doc, separators=(",", ":")).encode()
    blob += b" " * (-len(blob) % 4)
    head = struct.pack("<4sII", magic, version, 20 + len(blob) + len(rest))
    with open(path, "wb") as f:
        f.write(head + struct.pack("<I4s", len(blob), b"JSON") + blob + rest)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    src, dst = args[0], args[1]
    load_and_orient(src)
    hubs = wheel_hubs()
    parts, leds = classify(hubs)
    for k, v in assemble(parts, leds, hubs).items():
        print("PART", k, v)
    if len(args) > 2:
        bpy.ops.wm.save_as_mainfile(filepath=args[2])
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_yup=True, export_apply=False,
                              export_image_format='AUTO', export_cameras=False, export_lights=False)
    rewrite_glb(dst)
    print("EXPORTED", dst, os.path.getsize(dst))


main()
