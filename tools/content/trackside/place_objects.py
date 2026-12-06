"""Placement des objets de bord de piste (contrat-objets.md) : remplace par des instances de `content/trackside/` les pneus, glissières
et poteaux d'origine du lot, écrit `content/stages/<id>/trackside.json` et retire leurs triangles du GLB.

Repère : GLB monde (Y haut), identique à Godot. `yawDeg` : rotation autour de +Y au sens de Godot (X local -> (cos, 0, -sin),
Z local -> (sin, 0, cos)). Une famille qui ne s'y prête pas reste d'origine (TYREBARRIERFRONTS : murs de 48 à 92 m, pas des pneus).
Les triangles d'origine sont lus dans l'état d'origine du GLB (`glb_edit.OriginalGlb`).
"""
import json
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
from road_projection import project  # noqa: E402

LOT_MARGIN = 40.0         # faces lues au-delà du lot pour ne pas couper une composante
MAX_AXIS_DISTANCE = 80.0  # un objet plus loin de l'axe ne fait pas partie du lot
TYRE_SLICE = 0.22         # hauteur d'un pneu de la pile
TYRE_CELL = 0.60          # emprise d'un pneu dans une grappe
TYRE_MAX_CELL = (0.30, 0.85)
TYRE_MAX_EXTENT = 2.5
RAIL_MIN_LENGTH = 1.0
RAIL_PITCH = 2.0
RAIL_BACK_SHIFT = 0.05    # le maillage d'origine est centré sur l'onde ; l'origine de l'asset est son plan arrière
POST_MAX_FOOTPRINT = 0.4
POST_MIN_HEIGHT = 0.8
FENCE_MIN_HEIGHT = 1.0
FOOT_BAND = 0.05
TINT_RANGE = (0.25, 2.5)
GAP_LIMIT = 0.15



# ---------------------------------------------------------------- bibliothèque

def asset_boxes(library_dir):
    """{id: (min[3], max[3])} : boîte du nœud LOD0 de chaque GLB de la bibliothèque."""
    with open(os.path.join(library_dir, "assets.json"), encoding="utf-8") as handle:
        assets = json.load(handle)["assets"]
    boxes = {}
    for asset in assets:
        with open(os.path.join(library_dir, asset["file"]), "rb") as handle:
            data = handle.read()
        length = struct.unpack_from("<I", data, 12)[0]
        gltf = json.loads(data[20:20 + length].decode("utf-8"))
        node = next(n for n in gltf["nodes"] if n.get("name") == "LOD0")
        position = gltf["meshes"][node["mesh"]]["primitives"][0]["attributes"]["POSITION"]
        accessor = gltf["accessors"][position]
        boxes[asset["id"]] = (np.array(accessor["min"], dtype=np.float64), np.array(accessor["max"], dtype=np.float64))
    return boxes


# ---------------------------------------------------------------- géométrie plane

def oriented_box(points):
    """Rectangle d'aire minimale autour de points (n, 2) : (u, v, (u0, u1), (v0, v1)), v = perpendiculaire droite de u."""
    best = None
    for degrees in range(90):
        a = math.radians(degrees)
        u = np.array([math.cos(a), math.sin(a)])
        v = np.array([-u[1], u[0]])
        pu, pv = points @ u, points @ v
        area = (pu.max() - pu.min()) * (pv.max() - pv.min())
        if best is None or area < best[0] - 1e-12:
            best = (area, u, v, (pu.min(), pu.max()), (pv.min(), pv.max()))
    _, u, v, ur, vr = best
    if (ur[1] - ur[0]) < (vr[1] - vr[0]):  # u : côté long (v = perpendiculaire droite : (-uz, ux))
        u, v, ur, vr = v, -u, vr, (-ur[1], -ur[0])
    return u, v, ur, vr


def yaw_from_x(direction):
    """Lacet Godot dont l'axe X local suit `direction` (plan x, z)."""
    return math.degrees(math.atan2(-direction[1], direction[0]))


def yaw_from_z(direction):
    """Lacet Godot dont l'axe Z local suit `direction` (plan x, z)."""
    return math.degrees(math.atan2(direction[0], direction[1]))


def local_axes(yaw_degrees):
    a = math.radians(yaw_degrees)
    return np.array([math.cos(a), -math.sin(a)]), np.array([math.sin(a), math.cos(a)])  # X', Z' dans le plan (x, z)


def instance(asset, position, yaw, scale, tint, rect):
    """`rect` : (x0, x1, z0, z1) de l'emprise locale de l'asset, déjà mise à l'échelle (mesure d'écart)."""
    return {"asset": asset, "x": float(position[0]), "y": float(position[1]), "z": float(position[2]), "yawDeg": float(yaw),
            "scale": [float(s) for s in scale], "tint": list(tint), "rect": rect}


def facing(yaw, toward):
    """Retourne yaw ou yaw+180 : la face +Z locale regarde `toward` (plan)."""
    return yaw if float(local_axes(yaw)[1] @ toward) >= 0 else yaw + 180.0


def scaled_rect(box, scale):
    lo, hi = box
    return (float(lo[0] * scale[0]), float(hi[0] * scale[0]), float(lo[2] * scale[2]), float(hi[2] * scale[2]))


# ---------------------------------------------------------------- familles

def tyre_instances(verts, boxes, tint, max_cell=TYRE_MAX_CELL):
    """Pile ou grappe de pneus : une grille de cellules, un `tyre` par tranche de TYRE_SLICE de hauteur. None si la forme ne convient pas.
    `max_cell` : bornes de la cellule (clé `objects.tyreMaxCell` du lot ; défaut TYRE_MAX_CELL)."""
    plan = verts[:, [0, 2]]
    u, v, ur, vr = oriented_box(plan)
    ex, ez = ur[1] - ur[0], vr[1] - vr[0]
    y0, height = float(verts[:, 1].min()), float(verts[:, 1].max() - verts[:, 1].min())
    if max(ex, ez) > TYRE_MAX_EXTENT or height < 0.1:
        return None
    nx, nz = max(1, round(ex / TYRE_CELL)), max(1, round(ez / TYRE_CELL))
    cell_x, cell_z = ex / nx, ez / nz
    if not (max_cell[0] <= cell_x <= max_cell[1] and max_cell[0] <= cell_z <= max_cell[1]):
        return None
    levels = max(1, round(height / TYRE_SLICE))
    lo, hi = boxes["tyre"]
    size = hi - lo
    scale = (cell_x / size[0], height / levels / size[1], cell_z / size[2])
    yaw = yaw_from_x(u)
    out = []
    for i in range(nx):
        for k in range(nz):
            centre = u * (ur[0] + (i + 0.5) * cell_x) + v * (vr[0] + (k + 0.5) * cell_z)
            for level in range(levels):
                out.append(instance("tyre", (centre[0], y0 + level * height / levels, centre[1]), yaw, scale, tint, scaled_rect(boxes["tyre"], scale)))
    return out


def rail_instances(verts, boxes, tint, road):
    """Lisse allongée : un `armco_rail` tous les ~2 m le long de son axe, à sa hauteur. `road(point)` -> (tangente, vers la route)."""
    plan = verts[:, [0, 2]]
    centre = plan.mean(axis=0)
    axis = np.linalg.svd(plan - centre, full_matrices=False)[2][0]
    if axis[0] < 0 or (axis[0] == 0 and axis[1] < 0):
        axis = -axis
    side = np.array([-axis[1], axis[0]])
    s = (plan - centre) @ axis
    lateral = (plan - centre) @ side
    length = float(s.max() - s.min())
    if length < RAIL_MIN_LENGTH:
        return None
    count = max(1, round(length / RAIL_PITCH))
    lo, hi = boxes["armco_rail"]
    # profils le long de s : décalage latéral et hauteurs (groupes de sommets à 5 cm près)
    key = np.round(s / 0.05).astype(np.int64)
    groups = np.unique(key)
    gs = np.array([s[key == g].mean() for g in groups])
    glat = np.array([lateral[key == g].mean() for g in groups])
    gmin = np.array([verts[key == g, 1].min() for g in groups])
    gmax = np.array([verts[key == g, 1].max() for g in groups])
    centres_s = s.min() + (np.arange(count) + 0.5) * length / count
    lat_i = np.interp(centres_s, gs, glat)
    y_lo, y_hi = np.interp(centres_s, gs, gmin), np.interp(centres_s, gs, gmax)
    positions = centre[None, :] + centres_s[:, None] * axis[None, :] + lat_i[:, None] * side[None, :]
    tangents = np.gradient(positions, axis=0) if count > 1 else axis[None, :]
    tangents = tangents / np.linalg.norm(tangents, axis=1, keepdims=True)
    if count > 1:  # les chords suivent l'axe : même sens que `axis`
        tangents = np.where((tangents @ axis)[:, None] < 0, -tangents, tangents)
    _, toward = road(positions[count // 2])
    out = []
    size = hi - lo
    for i in range(count):
        yaw = facing(yaw_from_x(tangents[i]), toward)
        scale = ((length / count) / size[0], max((y_hi[i] - y_lo[i]) / size[1], 0.05), 1.0)
        z_axis = local_axes(yaw)[1]
        origin = positions[i] - RAIL_BACK_SHIFT * z_axis
        out.append(instance("armco_rail", (origin[0], (y_lo[i] + y_hi[i]) / 2.0, origin[1]), yaw, scale, tint, scaled_rect(boxes["armco_rail"], scale)))
    return out


def post_instance(verts, boxes, tint, road, asset):
    """Poteau isolé (emprise < 0,4 m, hauteur suffisante) : un `armco_post` au pied, de face vers la route."""
    plan = verts[:, [0, 2]]
    ext = plan.max(axis=0) - plan.min(axis=0)
    y0, height = float(verts[:, 1].min()), float(verts[:, 1].max() - verts[:, 1].min())
    if ext.max() >= POST_MAX_FOOTPRINT or height < POST_MIN_HEIGHT:
        return None
    lo, hi = boxes[asset]
    centre = (plan.max(axis=0) + plan.min(axis=0)) / 2.0
    tangent, toward = road(centre)
    yaw = facing(yaw_from_x(tangent), toward)
    scale = (1.0, height / (hi[1] - lo[1]), 1.0)
    z_axis = local_axes(yaw)[1]
    mid_z = (lo[2] + hi[2]) / 2.0  # centre de l'asset en Z local : on le recentre sur l'objet d'origine
    origin = centre - mid_z * z_axis
    return [instance(asset, (origin[0], y0, origin[1]), yaw, scale, tint, scaled_rect(boxes[asset], scale))]


def fence_instance(verts, boxes, tint):
    """Poteau de grillage (emprise < 0,4 m, hauteur > 1 m) : un `fence_post` au pied, incliné vers le sommet d'origine s'il penche."""
    plan = verts[:, [0, 2]]
    ext = plan.max(axis=0) - plan.min(axis=0)
    y0, y1 = float(verts[:, 1].min()), float(verts[:, 1].max())
    if ext.max() >= POST_MAX_FOOTPRINT or y1 - y0 <= FENCE_MIN_HEIGHT:
        return None
    foot = plan[verts[:, 1] < y0 + FOOT_BAND].mean(axis=0)
    top = plan[verts[:, 1] > y1 - 0.1].mean(axis=0)
    lean = top - foot
    yaw = yaw_from_z(lean) if np.linalg.norm(lean) > 0.05 else 0.0
    lo, hi = boxes["fence_post"]
    scale = (1.0, (y1 - y0) / (hi[1] - lo[1]), 1.0)
    return [instance("fence_post", (foot[0], y0, foot[1]), yaw, scale, tint, scaled_rect(boxes["fence_post"], scale))]


def footprint_gap(points, instances):
    """Plus grande distance plane d'un point d'origine à l'union des emprises des instances."""
    best = np.full(len(points), np.inf)
    for item in instances:
        x_axis, z_axis = local_axes(item["yawDeg"])
        d = points - np.array([item["x"], item["z"]])
        lx, lz = d @ x_axis, d @ z_axis
        x0, x1, z0, z1 = item["rect"]
        dist = np.hypot(np.maximum(np.maximum(x0 - lx, lx - x1), 0.0), np.maximum(np.maximum(z0 - lz, lz - z1), 0.0))
        best = np.minimum(best, dist)
    return float(best.max())


def classify(family, image_material, verts, boxes, tint, road, max_cell=TYRE_MAX_CELL, armco_rails=True):
    """(actif, instances, points de mesure d'écart) ; instances None : la composante reste d'origine."""
    if family == "tyres":
        found = tyre_instances(verts, boxes, tint, max_cell)
        return "tyre", found, verts[:, [0, 2]]
    if family == "fence":
        found = fence_instance(verts, boxes, tint)
        foot = verts[verts[:, 1] < verts[:, 1].min() + FOOT_BAND][:, [0, 2]] if found else None
        return "fence_post", found, foot
    if family == "armco":
        plan = verts[:, [0, 2]]
        u, _, ur, _ = oriented_box(plan)
        if ur[1] - ur[0] >= RAIL_MIN_LENGTH:
            if not armco_rails:  # clé de lot `objects.armcoRails: false` : lisses d'origine, seuls les poteaux sont remplacés
                return "armco_rail", None, plan
            return "armco_rail", rail_instances(verts, boxes, tint, road), plan
        return "armco_post", post_instance(verts, boxes, tint, road, "armco_post"), plan
    return None, None, None


# ---------------------------------------------------------------- lecture du GLB

def label_components(faces, weld):
    """Composante connexe (par sommets soudés) de chaque face."""
    label = np.arange(weld.max() + 1)
    wf = weld[faces]
    while True:
        low = label[wf].min(axis=1)
        new = label.copy()
        for k in range(3):
            np.minimum.at(new, wf[:, k], low)
        new = new[new]
        if np.array_equal(new, label):
            return label[wf[:, 0]]
        label = new


def image_name(gltf, material):
    texture = material.get("pbrMetallicRoughness", {}).get("baseColorTexture", {}).get("index")
    if texture is None:
        return ""
    source = gltf["textures"][texture]["source"]
    image = gltf["images"][source]
    name = os.path.splitext(str(image.get("uri") or image.get("name") or ""))[0].upper()
    return name or ("IMAGE%d" % source if "bufferView" in image else "")  # image intégrée sans nom (Sketchfab) : son rang, comme l'inventaire


def find_components(original, frames, lot):
    """Composantes des familles dans le lot : (famille, mesh, prim, lignes de triangles, sommets monde, uv, image).
    Les familles de mobilier urbain relèvent de `street_furniture`."""
    from street_furniture import FAMILIES as furniture
    gltf, glb = original.gltf, original.glb
    worlds = bru.mesh_world_matrices(gltf)
    a = frames.glb_to_iso
    objects = lot["objects"]
    found = []
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        matrices = worlds.get(mesh_index, [])
        for prim_index, prim in enumerate(mesh["primitives"]):
            if "material" not in prim or len(matrices) != 1 or prim.get("mode", 4) != 4 or "TEXCOORD_0" not in prim["attributes"]:
                continue
            image = image_name(gltf, gltf["materials"][prim["material"]])
            family = lot["objects"]["families"].get(image)
            if family is None or family in furniture:
                continue
            attrs = prim["attributes"]
            pos = bru.to_float(bru.read_accessor(glb, attrs["POSITION"]), gltf["accessors"][attrs["POSITION"]])
            world = pos @ matrices[0][:3, :3].T + matrices[0][:3, 3]
            ids = bru.read_accessor(glb, prim["indices"])[:, 0].astype(np.int64) if "indices" in prim else np.arange(len(pos))
            faces = ids.reshape(-1, 3)
            iso = world @ a[:3, :3].T + a[:3, 3]
            station, _, dist = project(iso[faces].mean(axis=1), frames)
            near = (station >= objects["stationStart"] - LOT_MARGIN) & (station <= objects["stationEnd"] + LOT_MARGIN) & (dist < MAX_AXIS_DISTANCE)
            rows = np.nonzero(near)[0]
            if not len(rows):
                continue
            key = np.round(world / 0.002).astype(np.int64)
            _, weld = np.unique(key, axis=0, return_inverse=True)
            weld = weld.reshape(-1)
            labels = label_components(faces[rows], weld)
            uv = bru.to_float(bru.read_accessor(glb, attrs["TEXCOORD_0"]), gltf["accessors"][attrs["TEXCOORD_0"]])
            for label in np.unique(labels):
                part = rows[labels == label]
                used = np.unique(faces[part])
                verts = world[used]
                centre_station = project((verts.mean(axis=0) @ a[:3, :3].T + a[:3, 3])[None, :], frames)[0][0]
                if not objects["stationStart"] <= centre_station <= objects["stationEnd"]:
                    continue
                found.append((family, mesh_index, prim_index, part, verts, uv[used], image))
    return found


def road_function(frames):
    """`road(point_xz)` -> (tangente, direction vers la route) en repère GLB (plan x, z)."""
    a = frames.glb_to_iso
    inverse = np.linalg.inv(a)

    def to_glb(iso):
        return iso @ inverse[:3, :3].T + inverse[:3, 3]

    def road(point):
        iso = np.array([[point[0], 0.0, point[1]]]) @ a[:3, :3].T + a[:3, 3]
        station = float(project(iso, frames)[0][0])
        s = frames.frames[:, 0]
        at = lambda st: to_glb(np.array([[np.interp(st, s, frames.frames[:, c]) for c in (1, 2, 3)]]))[0][[0, 2]]  # noqa: E731
        foot = at(station)
        tangent = at(station + 1.0) - at(station - 1.0)
        norm = np.linalg.norm(tangent)
        tangent = tangent / norm if norm > 1e-9 else np.array([1.0, 0.0])
        toward = foot - np.asarray(point)
        norm = np.linalg.norm(toward)
        return tangent, (toward / norm if norm > 1e-9 else np.array([0.0, 1.0]))

    return road


# ---------------------------------------------------------------- teinte

class Tints:
    """Couleur linéaire moyenne de la zone de texture d'origine, rapportée à celle de l'albédo de l'asset."""

    def __init__(self, stage_dir, library_dir, assets, original=None):
        self.stage_dir, self.library_dir = stage_dir, library_dir
        self.original = original  # GLB d'origine : images intégrées (`IMAGE<n>`)
        self.images, self.reference = {}, {}
        self.assets = assets

    @staticmethod
    def linear(rgb):
        c = rgb / 255.0
        return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)

    def _load(self, path):
        from PIL import Image
        with Image.open(path) as handle:
            return np.asarray(handle.convert("RGBA"))

    def _image(self, stem):
        if stem not in self.images:
            path = next((os.path.join(self.stage_dir, f) for f in sorted(os.listdir(self.stage_dir))
                         if f.upper().endswith("_" + stem + ".PNG") or f.upper().endswith("_" + stem + ".JPG")), None)
            self.images[stem] = self._load(path) if path else self._embedded(stem)
        return self.images[stem]

    def _embedded(self, stem):
        if self.original is None or not stem.startswith("IMAGE") or not stem[5:].isdigit():
            return None
        import io
        from PIL import Image
        gltf, glb = self.original.gltf, self.original.glb
        index = int(stem[5:])
        if index >= len(gltf.get("images", [])) or "bufferView" not in gltf["images"][index]:
            return None
        view = gltf["bufferViews"][gltf["images"][index]["bufferView"]]
        start = glb.bin_start + view.get("byteOffset", 0)
        with Image.open(io.BytesIO(bytes(glb.map[start:start + view["byteLength"]]))) as handle:
            return np.asarray(handle.convert("RGBA"))

    def _mean(self, pixels):
        opaque = pixels[pixels[..., 3] >= 128] if pixels.shape[-1] == 4 else pixels.reshape(-1, 3)
        rgb = (opaque if len(opaque) else pixels.reshape(-1, pixels.shape[-1]))[:, :3].astype(np.float64)
        return self.linear(rgb).mean(axis=0)

    def reference_color(self, asset):
        if asset not in self.reference:
            path = os.path.join(self.library_dir, asset, asset + "_albedo.png")
            self.reference[asset] = self._mean(self._load(path)) if os.path.isfile(path) else None
        return self.reference[asset]

    def tint(self, stem, uv, asset):
        image, reference = self._image(stem), self.reference_color(asset)
        if image is None or reference is None:
            return [1.0, 1.0, 1.0]
        height, width = image.shape[:2]
        lo, hi = uv.min(axis=0), uv.max(axis=0)
        if (hi - lo).max() > 0.5 or lo.min() < 0.0 or hi.max() > 1.0:
            lo, hi = np.zeros(2), np.ones(2)
        x0, x1 = int(lo[0] * width), max(int(lo[0] * width) + 1, int(math.ceil(hi[0] * width)))
        y0, y1 = int(lo[1] * height), max(int(lo[1] * height) + 1, int(math.ceil(hi[1] * height)))
        crop = image[y0:y1, x0:x1]
        step = max(1, int(max(crop.shape[:2]) / 64))
        color = self._mean(crop[::step, ::step])
        tint = np.clip(color / np.maximum(reference, 1e-3), TINT_RANGE[0], TINT_RANGE[1])
        return [round(float(t), 2) for t in tint]


# ---------------------------------------------------------------- générateur

def percentile95(values):
    return float(np.percentile(values, 95)) if len(values) else 0.0


def write_instances(path, instances):
    """trackside.json : une instance par ligne, ordre stable ; réécrit seulement si le contenu change."""
    lines = []
    for item in instances:
        lines.append(json.dumps({"asset": item["asset"], "x": round(item["x"], 3), "y": round(item["y"], 3), "z": round(item["z"], 3),
                                 "yawDeg": round(item["yawDeg"] % 360.0, 2), "scale": [round(s, 4) for s in item["scale"]],
                                 "tint": item["tint"]}, separators=(",", ":")))
    text = '{"schemaVersion":1,"instances":[\n' + ",\n".join(lines) + "\n]}\n"
    if os.path.isfile(path):
        with open(path, encoding="utf-8", newline="") as handle:
            if handle.read() == text:
                return False
    with open(path + ".tmp", "w", encoding="utf-8", newline="") as handle:
        handle.write(text)
    os.replace(path + ".tmp", path)
    return True


def generate_factory(stage_dir, lot, frames, library_dir, log=print):
    """Générateur `generate(original, edits)` : retire les composantes remplacées, écrit trackside.json. None sans bibliothèque."""
    if ("objects" not in lot and not lot.get("buildings")) or not os.path.isfile(os.path.join(library_dir, "assets.json")):
        return None
    boxes = asset_boxes(library_dir)
    road = road_function(frames)
    max_cell = tuple(lot.get("objects", {}).get("tyreMaxCell", TYRE_MAX_CELL))
    armco_rails = lot.get("objects", {}).get("armcoRails", True)

    def generate(original, edits):
        tints = Tints(stage_dir, library_dir, boxes, original)
        instances, removed_total = [], 0
        stats = {}
        for family, mesh, prim, rows, verts, uv, image in (find_components(original, frames, lot) if "objects" in lot else []):
            asset = {"tyres": "tyre", "fence": "fence_post", "armco": "armco_rail"}.get(family)
            entry = stats.setdefault(family, {"components": 0, "replaced": 0, "kept": 0, "instances": {}, "gaps": [], "removed": 0})
            entry["components"] += 1
            if asset is None:
                entry["kept"] += 1
                continue
            tint = tints.tint(image, uv, asset)
            _, found, points = classify(family, image, verts, boxes, tint, road, max_cell, armco_rails)
            if not found:
                entry["kept"] += 1
                continue
            entry["replaced"] += 1
            entry["removed"] += len(rows)
            for item in found:
                entry["instances"][item["asset"]] = entry["instances"].get(item["asset"], 0) + 1
            entry["gaps"].append(footprint_gap(points, found))
            instances.extend(found)
            edits.remove_triangles(mesh, prim, rows)
            removed_total += len(rows)
        import street_furniture
        furniture, furniture_gaps, furniture_removed = (street_furniture.place(original, edits, lot, boxes, road, footprint_gap, log)
                                                        if "objects" in lot else ([], {}, 0))
        instances.extend(furniture)
        removed_total += furniture_removed
        instances.extend(getattr(edits, "extra_instances", []))  # bâtiments posés par replace_building (générateur exécuté avant)
        instances.sort(key=lambda i: (i["asset"], round(i["x"], 3), round(i["z"], 3), round(i["y"], 3), round(i["yawDeg"], 2)))
        changed = write_instances(os.path.join(stage_dir, "trackside.json"), instances)
        for family, entry in sorted(stats.items()):
            log("objets %s : %d composantes, %d remplacées, %d d'origine conservées, %d triangles retirés, instances %s, écart d'emprise p95 %.3f m max %.3f m" %
                (family, entry["components"], entry["replaced"], entry["kept"], entry["removed"], json.dumps(entry["instances"], sort_keys=True),
                 percentile95(entry["gaps"]), max(entry["gaps"], default=0.0)))
        log("objets : %d instances, %d triangles retirés, trackside.json %s" % (len(instances), removed_total, "écrit" if changed else "inchangé"))
        for family, gaps in furniture_gaps.items():
            if percentile95(gaps) >= GAP_LIMIT:
                raise ValueError("écart d'emprise p95 %.3f m >= %.2f m (famille %s)" % (percentile95(gaps), GAP_LIMIT, family))
        for family, entry in stats.items():
            if percentile95(entry["gaps"]) >= GAP_LIMIT:
                raise ValueError("écart d'emprise p95 %.3f m >= %.2f m (famille %s)" % (percentile95(entry["gaps"]), GAP_LIMIT, family))

    return generate
