"""Read static triangle primitives from the default scene of a glTF 2.0 GLB."""

import json
import struct
from collections import defaultdict

import numpy as np


class GlbGeometry:
    def __init__(self, path, prepare=None):
        """`prepare(document)` : transformation du JSON avant lecture (ex. retour à l'état d'origine d'un GLB modifié)."""
        with path.open("rb") as stream:
            magic, version, _ = struct.unpack("<4sII", stream.read(12))
            size, kind = struct.unpack("<I4s", stream.read(8))
            if (magic, version, kind) != (b"glTF", 2, b"JSON"):
                raise ValueError("Expected a glTF 2.0 binary scene")
            self.document = json.loads(stream.read(size))
            if prepare:
                prepare(self.document)
            size, kind = struct.unpack("<I4s", stream.read(8))
            if kind != b"BIN\0":
                raise ValueError("Expected an embedded GLB buffer")
            self.buffer = stream.read(size)

        self.mesh_nodes = {}
        self.names = defaultdict(list)
        scene = self.document["scenes"][self.document.get("scene", 0)]
        for index in scene["nodes"]:
            self.visit(index, np.eye(4))

    def visit(self, index, parent):
        node = self.document["nodes"][index]
        world = parent @ local_transform(node)
        if "mesh" in node:
            self.mesh_nodes[index] = (node, world)
            if "name" in node:
                self.names[node["name"]].append(index)
        for child in node.get("children", ()):
            self.visit(child, world)

    def node_index(self, reference):
        if reference.startswith("@") and reference[1:].isdigit():
            index = int(reference[1:])
            if index in self.mesh_nodes:
                return index
        candidates = self.names.get(reference, ())
        if len(candidates) == 1:
            return candidates[0]
        if candidates:
            raise ValueError(f"Ambiguous node {reference!r}, use one of {', '.join(f'@{i}' for i in candidates)}")
        raise ValueError(f"No mesh node named {reference!r} in the default scene")

    def accessor(self, index, kind, component_types):
        accessor = self.document["accessors"][index]
        component = accessor["componentType"]
        if (accessor["type"] != kind or component not in component_types or
                "sparse" in accessor or "bufferView" not in accessor):
            raise ValueError(f"Unsupported geometry format in accessor {index}")
        view = self.document["bufferViews"][accessor["bufferView"]]
        if view["buffer"] != 0 or "EXT_meshopt_compression" in view.get("extensions", {}):
            raise ValueError(f"Accessor {index} requires an external or compressed geometry buffer")
        dtype = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[component])
        components = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[kind]
        return np.ndarray(
            (accessor["count"], components), dtype=dtype, buffer=self.buffer,
            offset=view.get("byteOffset", 0) + accessor.get("byteOffset", 0),
            strides=(view.get("byteStride", dtype.itemsize * components), dtype.itemsize),
        )

    def parts(self, index, with_uv=False):
        node, matrix = self.mesh_nodes[index]
        mesh = self.document["meshes"][node["mesh"]]
        for primitive in mesh["primitives"]:
            if (primitive.get("mode", 4) != 4 or "skin" in node or
                    primitive.get("targets") or "KHR_draco_mesh_compression" in primitive.get("extensions", {})):
                raise ValueError(f"Node @{index} requires a static, uncompressed TRIANGLES export")
            material = "(sans matériau)"
            if "material" in primitive:
                material_id = primitive["material"]
                material = self.document["materials"][material_id].get("name", f"material@{material_id}")
            vertices = self.accessor(primitive["attributes"]["POSITION"], "VEC3", (5126,))
            world = vertices @ matrix[:3, :3].T + matrix[:3, 3]
            # glTF/Godot X right, Y up, -Z forward. Physics uses ISO 8855.
            iso = world[:, [2, 0, 1]] * [-1, -1, 1]
            ids = (self.accessor(primitive["indices"], "SCALAR", (5121, 5123, 5125))
                   if "indices" in primitive else np.arange(len(vertices)))
            faces = ids.reshape(-1, 3)
            if np.linalg.det(matrix[:3, :3]) < 0:
                faces = faces[:, [0, 2, 1]]
            if not with_uv:
                yield material, iso[faces]
                continue
            uv = self.accessor(primitive["attributes"]["TEXCOORD_0"], "VEC2", (5126,))
            yield material, iso[faces], np.asarray(uv)[faces]


def local_transform(node):
    if "matrix" in node:
        return np.array(node["matrix"]).reshape(4, 4).T
    x, y, z, w = node.get("rotation", (0, 0, 0, 1))
    rotation = np.array([
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ])
    transform = np.eye(4)
    transform[:3, :3] = rotation * node.get("scale", (1, 1, 1))
    transform[:3, 3] = node.get("translation", (0, 0, 0))
    return transform


class SurfaceIndex:
    """Bake-time height query using the same XY priority and barycentrics as the game."""
    def __init__(self, triangles, cell=12):
        self.triangles = triangles
        self.cell = cell
        self.cells = defaultdict(list)
        self.minimum = triangles[:, :, :2].min(axis=1)
        self.maximum = triangles[:, :, :2].max(axis=1)
        lower = np.floor(self.minimum / cell).astype(int)
        upper = np.floor(self.maximum / cell).astype(int)
        for i, ((x0, y0), (x1, y1)) in enumerate(zip(lower, upper)):
            for y in range(y0, y1 + 1):
                for x in range(x0, x1 + 1):
                    self.cells[x, y].append(i)
        self.cells = {key: np.array(values) for key, values in self.cells.items()}
        self.a, b, c = triangles.transpose(1, 0, 2)
        self.u, self.v = b - self.a, c - self.a
        self.den = self.u[:, 0] * self.v[:, 1] - self.u[:, 1] * self.v[:, 0]

    def hits(self, point):
        key = tuple(np.floor(point / self.cell).astype(int))
        nearby = self.cells.get(key)
        if nearby is None:
            return np.empty(0, dtype=int), np.empty(0)
        ids = nearby[((self.minimum[nearby] <= point) & (self.maximum[nearby] >= point)).all(axis=1)]
        dx, dy = (point - self.a[ids, :2]).T
        u, v, den = self.u[ids], self.v[ids], self.den[ids]
        wb = (dx * v[:, 1] - dy * v[:, 0]) / den
        wc = (u[:, 0] * dy - u[:, 1] * dx) / den
        keep = (wb >= -1e-5) & (wc >= -1e-5) & (wb + wc <= 1.00001)
        return ids[keep], self.a[ids[keep], 2] + wb[keep] * u[keep, 2] + wc[keep] * v[keep, 2]

    def height(self, point):
        _, heights = self.hits(point)
        return heights[0] if len(heights) else None


def shared_edges(a, b):
    def edges(faces):
        points = np.rint(faces * 1000).astype(int).tolist()
        return {tuple(sorted((tuple(tri[i]), tuple(tri[(i + 1) % 3]))))
                for tri in points for i in range(3)}
    return edges(a) & edges(b)
