"""Geometric candidates in the shipped scene, its placements and its static collision boxes."""
from collections import defaultdict
import hashlib
import json
from pathlib import Path
import re
import sys

import numpy as np
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "road_uv"))
import bake_road_uv as glb_reader
from place_objects import label_components


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def signature(item):
    return hashlib.sha256(json.dumps(item, sort_keys=True, separators=(",", ":")).encode()).hexdigest()[:16]


def array(value):
    return np.array([value[key] for key in "xyz"])


def vec(values):
    return {key: round(float(x), 6) for key, x in zip("xyz", values)}


def family(name):
    name = name.lower()
    if re.search(r"tyre|tire", name):
        return "tireBarrier"
    if re.search(r"brake.board|cone|bollard|marker", name):
        return "mobile"
    if re.search(r"armco|barr|guardrail|concrete|wall|fence|sign|board|pole|hydrant", name):
        return "rigid"
    return None


MOBILE_PROFILES = {"plot": "traffic-cone", "brake": "braking-board", "sign": "sign-panel"}
RIGID_BLOCKER = r"pole|fence|armco"


def mobile_class(name):
    """Lexical class of a mobile candidate: plot, brake (braking board), sign (free panel) or None."""
    name = name.lower()
    if re.search(r"tyre|tire", name):
        return None
    if re.search(r"brake.board", name):
        return "brake"
    if re.search(r"cone|bollard|marker", name):
        return "plot"
    if re.search(r"sign|board|panel", name):
        return "sign"
    return None


def size_verdict(kind, lo, hi, ground, blocked=False):
    """True when the bounding box [lo, hi] (m, z up) fits the size rule of its class."""
    hx, hy, hz = (np.asarray(hi) - np.asarray(lo)) / 2
    if kind == "plot":
        return bool(hz <= .6 and max(hx, hy) <= .4)
    if kind == "sign":
        return bool(hz <= .9 and max(hx, hy) <= 1.2 and min(hx, hy) <= .4 and lo[2] - ground <= .3 and not blocked)
    return kind == "brake"


def mesh_components(coords, faces):
    """Welded connected components of a mesh as (triangle ids, low corner, high corner)."""
    _, weld = np.unique(np.rint(coords / .002).astype(np.int64), axis=0, return_inverse=True)
    labels = label_components(faces, weld.reshape(-1))
    for label in np.unique(labels):
        triangles = np.flatnonzero(labels == label)
        points = coords[np.unique(faces[triangles])]
        yield triangles, points.min(0), points.max(0)


def scene_nodes(document):
    nodes = document["nodes"]
    roots = document["scenes"][document.get("scene", 0)]["nodes"]
    stack = [(index, np.eye(4)) for index in reversed(roots)]
    while stack:
        index, parent = stack.pop()
        node = nodes[index]
        world = parent @ glb_reader.node_matrix(node)
        if "mesh" in node:
            yield index, node, world
        stack.extend((child, world) for child in reversed(node.get("children", [])))


def mesh_candidates(path):
    glb = glb_reader.Glb(str(path))
    result = {}
    try:
        document = glb.gltf
        for index, node, world in scene_nodes(document):
            mesh = document["meshes"][node["mesh"]]
            for part, primitive in enumerate(mesh["primitives"]):
                material = document["materials"][primitive["material"]]["name"] if "material" in primitive else ""
                node_name = node.get("name", "")
                mesh_name = mesh.get("name", "")
                kind = family(" ".join([node_name, mesh_name, material]))
                if not kind or primitive.get("mode", 4) != 4:
                    continue
                points = glb_reader.read_accessor(glb, primitive["attributes"]["POSITION"])
                indices = (glb_reader.read_accessor(glb, primitive["indices"]).reshape(-1, 3)
                           if "indices" in primitive else np.arange(len(points)).reshape(-1, 3))
                if not len(indices):
                    continue
                used, faces = np.unique(indices, return_inverse=True)
                coords = points[used] @ world[:3, :3].T + world[:3, 3]
                coords = coords[:, [2, 0, 1]] * [-1, -1, 1]
                faces = faces.reshape(-1, 3)
                _, weld = np.unique(np.rint(coords / .002).astype(np.int64), axis=0, return_inverse=True)
                components = len(np.unique(label_components(faces, weld.reshape(-1))))
                ref = f"glb:{index}:{part}"
                lo, hi = coords.min(0), coords.max(0)
                result[ref] = ({"family": kind, "source": {"file": path.name, "node": index, "nodeName": node_name,
                                    "mesh": node["mesh"], "meshName": mesh_name, "primitive": part, "material": material},
                                "positionMeters": vec((lo + hi) / 2), "minMeters": vec(lo), "maxMeters": vec(hi),
                                "components": components, "merged": components > 1, "placements": [], "obstacles": [],
                                "reason": "classification lexicale, composantes géométriques soudées à 2 mm"},
                               coords, faces)
                del points, indices
    finally:
        glb.close()
    return result


class CollisionBoxes:
    def __init__(self, obstacles, frames):
        self.records = obstacles
        self.centers, self.axes, self.half = [], [], []
        self.route = np.array([array(frame["center"]) for frame in frames])
        self.route_tree = cKDTree(self.route[:, :2])
        self.stations = [frame["station"] for frame in frames]
        for box in obstacles:
            self.centers.append(array(box["center"]))
            self.axes.append([array(box[k]) for k in ("right", "up", "front")])
            self.half.append(array(box["halfSize"]))
        self.centers, self.axes, self.half = map(np.array, (self.centers, self.axes, self.half))
        self.tree = cKDTree(self.centers[:, :2].reshape(-1, 2))
        self.reach = max((np.linalg.norm(h) for h in self.half), default=0)

    def nearby(self, point, margin):
        ids = self.tree.query_ball_point(point[:2], self.reach + margin)
        if not ids:
            return []
        local = np.einsum("ijk,ik->ij", self.axes[ids], point - self.centers[ids])
        gap = np.linalg.norm(np.maximum(abs(local) - self.half[ids], 0), axis=1)
        return sorted(i for i, d in zip(ids, gap) if d <= margin)

    def road_frame(self, point):
        _, index = self.route_tree.query(point[:2])
        return self.route[index], self.stations[index]

    def face(self, index):
        half = self.half[index]
        across, along = (0, 2) if half[0] <= half[2] else (2, 0)
        n = self.axes[index, across].copy()
        road, _ = self.road_frame(self.centers[index])
        if np.dot(road - self.centers[index], n) < 0:
            n *= -1
        return n, self.axes[index, along], half[across], half[along]

    def blocked(self, point):
        road, _ = self.road_frame(point)
        start = road + [0, 0, .5]
        delta = point - start
        ids = self.tree.query_ball_point(((point + start) / 2)[:2], np.linalg.norm(delta) / 2 + self.reach)
        if not ids:
            return []
        pos = np.einsum("ijk,ik->ij", self.axes[ids], start - self.centers[ids])
        direction = self.axes[ids] @ delta
        parallel = abs(direction) < 1e-10
        inv = np.where(parallel, 1., direction)
        near, far = (-self.half[ids] - pos) / inv, (self.half[ids] - pos) / inv
        enter = np.maximum(0, np.where(parallel, -np.inf, np.minimum(near, far)).max(1))
        leave = np.minimum(1, np.where(parallel, np.inf, np.maximum(near, far)).min(1))
        hit = (enter <= leave) & ~np.any(parallel & (abs(pos) > self.half[ids]), axis=1)
        return sorted(i for i, yes in zip(ids, hit) if yes)


def placement_row(source, index, placement, kind, boxes):
    point = np.array([-placement["z"], -placement["x"], placement["y"]])
    return {"family": kind, "source": {"file": source + ".json", "index": index, "asset": placement["asset"]},
            "signature": signature(placement), "positionMeters": vec(point), "yawDegGodot": placement["yawDeg"],
            "scale": placement["scale"], "glb": [], "obstacles": boxes.nearby(point, 1.5)}


def load_placements(directory, boxes):
    result = {}
    for source in ("trackside", "dressing"):
        path = directory / (source + ".json")
        if not path.exists():
            continue
        for index, placement in enumerate(read(path)["instances"]):
            kind = family(placement["asset"])
            if not kind:
                continue
            key = f"{source}:{index}"
            result[key] = placement_row(source, index, placement, kind, boxes)
    return result


def associate(meshes, placements, boxes):
    groups = defaultdict(list)
    for ref, row in placements.items():
        groups[row["family"]].append(ref)
    for kind in sorted({row["family"] for row, _, _ in meshes.values()}):
        entries = [(ref, points) for ref, (row, points, _) in meshes.items() if row["family"] == kind]
        # A nearby vertex proposes a GLB mesh. More than one proposal stays ambiguous.
        for ref, points in entries:
            glb = meshes[ref][0]
            lo, hi = points.min(0), points.max(0)
            keys = groups[kind]
            if keys:
                if not isinstance(keys, tuple):
                    keys = groups[kind] = (keys, np.array([array(placements[key]["positionMeters"]) for key in keys]))
                names, coords = keys
                candidates = np.flatnonzero(((coords >= lo - .75) & (coords <= hi + .75)).all(1))
                if len(candidates):
                    distances, _ = cKDTree(points).query(coords[candidates])
                    for j in candidates[distances <= .75]:
                        placements[names[j]]["glb"].append(ref)
                        glb["placements"].append(names[j])
            # Use actual vertices and the finite oriented boxes, not the midpoint of a merged mesh.
            if len(boxes.records):
                ids = np.flatnonzero(((boxes.centers[:, :2] >= lo[:2] - boxes.reach) &
                                      (boxes.centers[:, :2] <= hi[:2] + boxes.reach)).all(1))
                tree = cKDTree(points[:, :2])
                for i in ids:
                    near = tree.query_ball_point(boxes.centers[i, :2], np.linalg.norm(boxes.half[i]) + .3)
                    if near:
                        local = (points[near] - boxes.centers[i]) @ boxes.axes[i].T
                        if np.any((np.maximum(abs(local) - boxes.half[i], 0) ** 2).sum(1) <= .3 ** 2):
                            glb["obstacles"].append(int(i))
    for row in placements.values():
        row["reason"] = ("placement seul, aucun sommet GLB de même famille à 0,75 m" if not row["glb"] else
                         "rapprochement géométrique ambigu" if len(row["glb"]) > 1 or len(row["obstacles"]) > 1 else
                         "proximité géométrique à vérifier")


def asset_bounds(directory, asset):
    library = directory.parent.parent / "trackside"
    entries = [x for x in read(library / "assets.json")["assets"] if x["id"] == asset]
    if len(entries) != 1:
        raise ValueError(f"asset ambigu ou absent : {asset}")
    path = library / entries[0]["file"]
    glb = glb_reader.Glb(str(path))
    try:
        clouds = []
        for _, node, matrix in scene_nodes(glb.gltf):
            if node.get("name") != "LOD0":
                continue
            for primitive in glb.gltf["meshes"][node["mesh"]]["primitives"]:
                v = glb_reader.read_accessor(glb, primitive["attributes"]["POSITION"])
                clouds.append(v @ matrix[:3, :3].T + matrix[:3, 3])
                del v
        if not clouds:
            raise ValueError(f"LOD0 absent : {asset}")
        points = np.concatenate(clouds)
        return points.min(0), points.max(0)
    finally:
        glb.close()


def tire_segments(directory, placements, boxes):
    keys = [key for key, row in placements.items() if row["source"]["asset"] == "tyre"]
    if not keys:
        return {}
    points = np.array([array(placements[key]["positionMeters"]) for key in keys])
    scales = np.array([placements[key]["scale"] for key in keys])
    yaws = np.radians([placements[key]["yawDegGodot"] for key in keys])
    low, high = asset_bounds(directory, "tyre")
    tree = cKDTree(points[:, :2])
    segments = {}
    for index, center in enumerate(boxes.centers):
        normal, along, thickness, half_length = boxes.face(index)
        if half_length < .7 or abs(normal[2]) > .1:
            continue
        nearby = np.array(tree.query_ball_point(center[:2], half_length + 2), dtype=int)
        offsets = points[nearby] - center
        lateral, longitudinal = offsets @ normal, offsets @ along
        inside = ((abs(longitudinal) <= half_length) & (lateral < .15) & (lateral > -1.6)
                  & (abs(offsets @ boxes.axes[index, 1]) <= boxes.half[index, 1] + .3))
        selected = np.flatnonzero(inside)
        selected = selected[np.argsort(longitudinal[selected], kind="stable")]
        for serial, run in enumerate(np.split(selected, np.flatnonzero(np.diff(longitudinal[selected]) > .95) + 1)):
            if len(run) < 3 or np.ptp(longitudinal[run]) < 1:
                continue
            refs = sorted((keys[nearby[j]] for j in run), key=lambda k: int(k.split(":")[1]))
            ids = nearby[run]
            sx, sy, sz = scales[ids].T
            angle = yaws[ids]
            ax = (np.sin(angle) * normal[0] - np.cos(angle) * normal[1]) * sx
            az = (-np.cos(angle) * normal[0] - np.sin(angle) * normal[1]) * sz
            support = [lateral[run] + x * ax + z * az for x in (low[0], high[0]) for z in (low[2], high[2])]
            rear, front = np.min(support), np.max(support)
            bottom, top = np.min(points[ids, 2] + sy * low[1]), np.max(points[ids, 2] + sy * high[1])
            covers = bool(longitudinal[run].min() < -half_length + .7 and longitudinal[run].max() > half_length - .7)
            middle = 0 if covers else (longitudinal[run].min() + longitudinal[run].max()) / 2
            extent = half_length if covers else np.ptp(longitudinal[run]) / 2
            face = center + normal * front + along * middle
            face[2] = (bottom + top) / 2
            stroke = round(float(.75 * (front - rear)), 6)
            segments[f"segment:{index}:{serial}"] = {"family": "tireBarrier", "obstacle": index, "placements": refs,
                "positionMeters": vec(face), "normal": vec(normal), "source": "trackside.json + obstacles.json",
                "strokeMeters": stroke, "backstopFaceMeters": vec(face - stroke * normal),
                "halfSizeMeters": vec([(front - rear) / 2, extent, (top - bottom) / 2]),
                "longitudinalRangeMeters": [round(float(longitudinal[run].min()), 4), round(float(longitudinal[run].max()), 4)],
                "coversBox": covers,
                "reason": "rangées côté arrière de la face routière, écart longitudinal ≤ 0,95 m, liaison à confirmer"}
    return segments


def detect(directory, tires=True):
    stage = read(directory / "stage.json")
    boxes = CollisionBoxes(read(directory / stage["obstacles"]) if stage.get("obstacles") else [],
                           read(directory / stage["route"])["frames"])
    meshes = mesh_candidates(directory / stage["visual"])
    placements = load_placements(directory, boxes)
    associate(meshes, placements, boxes)
    segments = tire_segments(directory, placements, boxes) if tires else {}
    return boxes, meshes, placements, segments
