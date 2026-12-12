"""Isole les glaces des rétroviseurs quand un GLB les fond avec leurs boîtiers dans un seul maillage.

Le jeu projette le reflet sur tout le maillage déclaré dans visual.nodes.sideMirrors : la glace doit donc avoir son
propre nœud. Pour chaque partie connexe du maillage, la face arrière (+Z) dominante devient MirrorGlassLeft ou
MirrorGlassRight (gauche = X négatif), nœud frère du maillage d'origine ; le boîtier reste en place.

    python split_mirror_glass.py <model.glb> <nom du nœud>
"""
import json
import struct
import sys

import numpy as np

REAR_MIN_Z = 0.7  # la face cherchée regarde vers l'arrière
PLANE_MIN_DOT = 0.97  # écart toléré (environ 14°) à la normale dominante
DTYPES = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
SIZES = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read_glb(path):
    with open(path, "rb") as stream:
        data = stream.read()
    length = struct.unpack_from("<I", data, 12)[0]
    document = json.loads(data[20:20 + length])
    start = 20 + length
    size = struct.unpack_from("<I", data, start)[0]
    return document, bytearray(data[start + 8:start + 8 + size])


def write_glb(path, document, blob):
    blob += b"\0" * (-len(blob) % 4)
    document["buffers"][0]["byteLength"] = len(blob)
    text = json.dumps(document, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as stream:
        stream.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + 8 + len(blob)))
        stream.write(struct.pack("<I4s", len(text), b"JSON") + text)
        stream.write(struct.pack("<I4s", len(blob), b"BIN\0") + blob)


def read_accessor(document, blob, index):
    accessor = document["accessors"][index]
    view = document["bufferViews"][accessor["bufferView"]]
    dtype, width = np.dtype(DTYPES[accessor["componentType"]]), SIZES[accessor["type"]]
    offset = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
    stride = view.get("byteStride", dtype.itemsize * width)
    rows = [np.frombuffer(blob, dtype, width, offset + k * stride).copy() for k in range(accessor["count"])]
    return np.stack(rows)


def add_accessor(document, blob, values, component, kind, target, bounds=False):
    blob += b"\0" * (-len(blob) % 4)
    raw = np.ascontiguousarray(values, DTYPES[component]).tobytes()
    document["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(raw), "target": target})
    blob += raw
    accessor = {"bufferView": len(document["bufferViews"]) - 1, "componentType": component,
                "count": len(values), "type": kind}
    if bounds:
        accessor["min"], accessor["max"] = values.min(0).tolist(), values.max(0).tolist()
    document["accessors"].append(accessor)
    return len(document["accessors"]) - 1


def node_matrix(node):
    if "matrix" in node:
        return np.array(node["matrix"], float).reshape(4, 4).T
    if any(key in node for key in ("translation", "rotation", "scale")):
        raise SystemExit("nœud en TRS non géré (l'importeur n'écrit que des matrices)")
    return np.eye(4)


def world_matrix(document, index):
    parents = {c: i for i, n in enumerate(document["nodes"]) for c in n.get("children", [])}
    matrix = node_matrix(document["nodes"][index])
    while index in parents:
        index = parents[index]
        matrix = node_matrix(document["nodes"][index]) @ matrix
    return matrix, parents


def components(points, triangles):
    """Indices de triangles groupés par partie connexe (sommets soudés par position)."""
    welded = np.unique(points.round(4), axis=0, return_inverse=True)[1].reshape(-1)
    parent = list(range(int(welded.max()) + 1))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for a, b, c in welded[triangles]:
        parent[find(b)] = find(a)
        parent[find(c)] = find(a)
    groups = {}
    for t, triangle in enumerate(triangles):
        groups.setdefault(find(welded[triangle[0]]), []).append(t)
    return [np.array(g) for g in groups.values()]


def rear_face(points, triangles, group):
    a, b, c = (points[triangles[group, k]] for k in range(3))
    cross = np.cross(b - a, c - a)
    area = np.linalg.norm(cross, axis=1)
    normals = cross / np.maximum(area, 1e-12)[:, None]
    rear = (normals[:, 2] > REAR_MIN_Z) & (area > 1e-10)
    if not rear.any():
        raise SystemExit("aucune face vers l'arrière")
    scores = [area[rear & (normals @ n > PLANE_MIN_DOT)].sum() for n in normals[rear]]
    dominant = normals[rear][int(np.argmax(scores))]
    return group[rear & (normals @ dominant > PLANE_MIN_DOT)]


def split(path, name):
    document, blob = read_glb(path)
    nodes = document["nodes"]
    if any(n.get("name", "").startswith("MirrorGlass") for n in nodes):
        raise SystemExit("glaces déjà découpées")
    index = next((i for i, n in enumerate(nodes) if n.get("name") == name and "mesh" in n), None)
    if index is None:
        raise SystemExit(f"nœud maillage introuvable : {name}")
    mesh = document["meshes"][nodes[index]["mesh"]]
    if len(mesh["primitives"]) != 1:
        raise SystemExit("maillage à plusieurs primitives non géré")
    primitive = mesh["primitives"][0]
    attributes = {key: read_accessor(document, blob, a) for key, a in primitive["attributes"].items()}
    triangles = read_accessor(document, blob, primitive["indices"]).reshape(-1, 3).astype(int)
    world, parents = world_matrix(document, index)
    points = attributes["POSITION"] @ world[:3, :3].T + world[:3, 3]

    groups = components(points, triangles)
    if len(groups) != 2:
        raise SystemExit(f"{len(groups)} parties connexes au lieu de 2")
    groups.sort(key=lambda g: points[triangles[g]][..., 0].mean())
    removed = []
    for side, group in zip(("Left", "Right"), groups):
        glass = rear_face(points, triangles, group)
        removed.extend(glass)
        used, local = np.unique(triangles[glass], return_inverse=True)
        types = {"POSITION": "VEC3", "NORMAL": "VEC3", "TEXCOORD_0": "VEC2"}
        entry = {key: add_accessor(document, blob, values[used], 5126, types[key], 34962, key == "POSITION")
                 for key, values in attributes.items()}
        indices = add_accessor(document, blob, local.reshape(-1), 5123, "SCALAR", 34963)
        label = f"MirrorGlass{side}"
        document["meshes"].append({"name": label, "primitives": [
            {"attributes": entry, "material": primitive["material"], "indices": indices}]})
        node = {"name": label, "mesh": len(document["meshes"]) - 1}
        if "matrix" in nodes[index]:
            node["matrix"] = nodes[index]["matrix"]
        nodes.append(node)
        siblings = nodes[parents[index]]["children"] if index in parents else document["scenes"][0]["nodes"]
        siblings.append(len(nodes) - 1)
        print(f"{label} : {len(glass)} triangles, x {points[used][:, 0].min():.3f} à {points[used][:, 0].max():.3f}")

    kept = np.delete(triangles, removed, axis=0)
    primitive["indices"] = add_accessor(document, blob, kept.reshape(-1), 5123, "SCALAR", 34963)
    write_glb(path, document, blob)


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    split(sys.argv[1], sys.argv[2])
