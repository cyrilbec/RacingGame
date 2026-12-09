"""Découpe un nœud de GLB qui regroupe plusieurs drapeaux éloignés en un nœud par drapeau (WindSway prend un nœud pour un drapeau).

Usage : python -I tools/content/split_flag_nodes.py <source.glb> <sortie.glb> <expression sur les noms de nœuds>
Le premier drapeau garde le nom du nœud, les suivants prennent les suffixes _NNN libres. Sans rien à découper : aucune sortie.
"""
import json
import re
import shutil
import struct
import sys

import numpy as np

GAP_METERS = 3.0
TYPES = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read(document, stream, base, index):
    accessor = document["accessors"][index]
    view = document["bufferViews"][accessor["bufferView"]]
    kind, width = TYPES[accessor["componentType"]], WIDTHS[accessor["type"]]
    size = kind().itemsize * width
    stride = view.get("byteStride", size)
    stream.seek(base + view.get("byteOffset", 0) + accessor.get("byteOffset", 0))
    raw = stream.read(stride * (accessor["count"] - 1) + size)
    rows = b"".join(raw[i * stride:i * stride + size] for i in range(accessor["count"]))
    return np.frombuffer(rows, dtype=kind).reshape(accessor["count"], width)


def flag_of_vertices(positions, triangles):
    """Numéro de drapeau par sommet : sommets d'un même triangle ou à moins de GAP_METERS les uns des autres."""
    parent = list(range(len(positions)))

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for a, b, c in triangles:
        parent[root(b)] = root(a)
        parent[root(c)] = root(a)
    for i, p in enumerate(positions):
        for j in np.nonzero(np.linalg.norm(positions - p, axis=1) < GAP_METERS)[0]:
            parent[root(int(j))] = root(i)
    roots = [root(i) for i in range(len(positions))]
    order = {r: n for n, r in enumerate(dict.fromkeys(roots))}
    return np.array([order[r] for r in roots])


def append(document, added, offset, data, accessor_type, component_type, target):
    payload = data.tobytes()
    added.extend(b"\0" * (-(offset + len(added)) % 4))
    document["bufferViews"].append({"buffer": 0, "byteOffset": offset + len(added), "byteLength": len(payload), "target": target})
    added.extend(payload)
    accessor = {"bufferView": len(document["bufferViews"]) - 1, "componentType": component_type, "count": len(data), "type": accessor_type}
    document["accessors"].append(accessor)
    return accessor


def main(source, output, pattern):
    with open(source, "rb") as stream:
        magic, version, _ = struct.unpack("<4sII", stream.read(12))
        json_size, _ = struct.unpack("<I4s", stream.read(8))
        if (magic, version) != (b"glTF", 2):
            raise ValueError("GLB glTF 2.0 attendu")
        document = json.loads(stream.read(json_size))
        binary_size, _ = struct.unpack("<I4s", stream.read(8))
        base = stream.tell()
        added = bytearray()
        taken = {node.get("name") for node in document["nodes"]}
        split = 0
        for index, node in enumerate(list(document["nodes"])):
            name = node.get("name", "")
            if "mesh" not in node or not re.search(pattern, name):
                continue
            mesh = document["meshes"][node["mesh"]]
            if len(mesh["primitives"]) != 1 or "targets" in mesh["primitives"][0] or "children" in node:
                raise ValueError(f"{name} : une seule primitive, sans cible ni enfant, attendue")
            primitive = mesh["primitives"][0]
            attributes = {key: read(document, stream, base, a) for key, a in primitive["attributes"].items()}
            triangles = read(document, stream, base, primitive["indices"]).reshape(-1, 3)
            flags = flag_of_vertices(attributes["POSITION"], triangles)
            if flags.max() == 0:
                continue
            suffix = 0
            for flag in range(flags.max() + 1):
                kept = np.nonzero(flags == flag)[0]
                remap = np.zeros(len(flags), dtype=np.uint32)
                remap[kept] = np.arange(len(kept))
                part = {**primitive, "attributes": {}}
                for key, values in attributes.items():
                    original = document["accessors"][primitive["attributes"][key]]
                    accessor = append(document, added, binary_size, values[kept], original["type"], original["componentType"], 34962)
                    if "normalized" in original:
                        accessor["normalized"] = original["normalized"]
                    if key == "POSITION":
                        accessor["min"] = values[kept].min(axis=0).tolist()
                        accessor["max"] = values[kept].max(axis=0).tolist()
                    part["attributes"][key] = len(document["accessors"]) - 1
                indices = remap[triangles[flags[triangles[:, 0]] == flag]].reshape(-1, 1)
                append(document, added, binary_size, indices, "SCALAR", 5125, 34963)
                part["indices"] = len(document["accessors"]) - 1
                if flag == 0:
                    mesh["primitives"] = [part]
                    continue
                stem = re.sub(r"_\d{3}$", "", name)
                while f"{stem}_{suffix:03}" in taken or suffix == 0:
                    suffix += 1
                new_name = f"{stem}_{suffix:03}"
                taken.add(new_name)
                document["meshes"].append({**mesh, "name": new_name, "primitives": [part]})
                document["nodes"].append({**node, "name": new_name, "mesh": len(document["meshes"]) - 1})
                new_index = len(document["nodes"]) - 1
                for holder in document["scenes"] + document["nodes"][:new_index]:
                    for key in ("nodes", "children"):
                        if isinstance(holder.get(key), list) and index in holder[key]:
                            holder[key].append(new_index)
            print(f"{name} : {flags.max() + 1} drapeaux")
            split += 1
        if not split:
            print("rien à découper")
            return
        added.extend(b"\0" * (-(binary_size + len(added)) % 4))
        document["buffers"][0]["byteLength"] = binary_size + len(added)
        text = json.dumps(document, separators=(",", ":"), ensure_ascii=False).encode()
        text += b" " * (-len(text) % 4)
        with open(output, "wb") as target:
            total = 12 + 8 + len(text) + 8 + binary_size + len(added)
            target.write(struct.pack("<4sII", b"glTF", 2, total) + struct.pack("<I4s", len(text), b"JSON") + text)
            target.write(struct.pack("<I4s", binary_size + len(added), b"BIN\0"))
            stream.seek(base)
            remaining = binary_size
            while remaining:
                chunk = stream.read(min(remaining, 1 << 24))
                target.write(chunk)
                remaining -= len(chunk)
            target.write(added)


if __name__ == "__main__":
    main(*sys.argv[1:4])
