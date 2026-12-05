"""Cuisson de TEXCOORD_1 (station, décalage de route) dans un GLB. Format : tools/content/road_uv/README.md.

python -I tools/content/road_uv/bake_road_uv.py --glb <glb> --frames <road_frames.json> --materials <road_materials.json>
Codes de retour : 0 réussite, 2 refus (TEXCOORD_1 déjà utilisé par un matériau).
"""
import argparse
import json
import mmap
import os
import re
import struct
import sys
import time

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import road_projection as rp  # noqa: E402

DTYPES = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT2": 4, "MAT3": 9, "MAT4": 16}
KERB = re.compile(r"(?i)kerb|curb|cordol|vibr|rumble")
KERB_UP_MIN = 0.6  # profil de vibreur : flancs inclinés (Imola curbs.001 : 0,756)
SENTINEL = (-1.0, 1000.0)
ON_ROAD_DZ = 1.5
CHUNK_JSON, CHUNK_BIN = 0x4E4F534A, 0x004E4942


class Refusal(Exception):
    pass


def align4(n):
    return (n + 3) & ~3


class Glb:
    """GLB ouvert en lecture (mmap) : JSON décodé, chunk BIN en place."""

    def __init__(self, path):
        self.path = path
        self.file = open(path, "rb")
        self.map = mmap.mmap(self.file.fileno(), 0, access=mmap.ACCESS_READ)
        magic, version, total = struct.unpack_from("<III", self.map, 0)
        if magic != 0x46546C67 or version != 2:
            raise ValueError("pas un GLB 2.0 : " + path)
        if total != len(self.map):
            raise ValueError("longueur d'en-tête incohérente : %d / %d" % (total, len(self.map)))
        offset = 12
        self.gltf = None
        self.bin_start = self.bin_length = 0
        while offset < total:
            length, kind = struct.unpack_from("<II", self.map, offset)
            start = offset + 8
            if length % 4:
                raise ValueError("chunk non aligné")
            if kind == CHUNK_JSON:
                self.gltf = json.loads(bytes(self.map[start:start + length]).decode("utf-8"))
            elif kind == CHUNK_BIN and self.bin_length == 0:
                self.bin_start, self.bin_length = start, length
            offset = start + length
        if offset != total or self.gltf is None:
            raise ValueError("structure GLB invalide")

    def close(self):
        self.map.close()
        self.file.close()


def read_accessor(glb, index):
    """(count, ncomp) du type natif de l'accessoire, `byteStride` respecté."""
    gltf = glb.gltf
    acc = gltf["accessors"][index]
    if "sparse" in acc:
        raise ValueError("accesseur sparse non géré")
    dtype = np.dtype(DTYPES[acc["componentType"]])
    ncomp = NCOMP[acc["type"]]
    count = acc["count"]
    if "bufferView" not in acc:
        return np.zeros((count, ncomp), dtype=dtype)
    view = gltf["bufferViews"][acc["bufferView"]]
    stride = view.get("byteStride") or dtype.itemsize * ncomp
    offset = glb.bin_start + view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    if count == 0:
        return np.zeros((0, ncomp), dtype=dtype)
    return np.ndarray((count, ncomp), dtype=dtype, buffer=glb.map, offset=offset, strides=(stride, dtype.itemsize))


def to_float(array, acc):
    if array.dtype == np.float32:
        return array.astype(np.float64)
    out = array.astype(np.float64)
    if acc.get("normalized"):
        out = np.maximum(out / float(np.iinfo(array.dtype).max), -1.0)
    return out


def node_matrix(node):
    if "matrix" in node:
        return np.array(node["matrix"], dtype=np.float64).reshape(4, 4).T
    t = node.get("translation", [0, 0, 0])
    x, y, z, w = node.get("rotation", [0, 0, 0, 1])
    s = node.get("scale", [1, 1, 1])
    rot = np.array([
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    m = np.eye(4)
    m[:3, :3] = rot * np.array(s)[None, :]
    m[:3, 3] = t
    return m


def mesh_world_matrices(gltf):
    """{mesh: [matrices monde]} (une entrée par nœud qui référence le maillage)."""
    nodes = gltf.get("nodes", [])
    children = {c for node in nodes for c in node.get("children", [])}
    scenes = gltf.get("scenes", [])
    roots = scenes[gltf.get("scene", 0)].get("nodes", []) if scenes else [i for i in range(len(nodes)) if i not in children]
    result = {}
    stack = [(r, np.eye(4)) for r in roots]
    while stack:
        index, parent = stack.pop()
        world = parent @ node_matrix(nodes[index])
        if "mesh" in nodes[index]:
            result.setdefault(nodes[index]["mesh"], []).append(world)
        for child in nodes[index].get("children", []):
            stack.append((child, world))
    return result


class Writer:
    """Données ajoutées à la fin du BIN, alignées sur 4 octets, avec leurs bufferViews et accessoires."""

    def __init__(self, gltf, base):
        self.gltf, self.base, self.blobs, self.size = gltf, base, [], 0

    def add(self, array, acc_type, component, target, normalized=False, minmax=None):
        array = np.ascontiguousarray(array)
        ncomp = array.shape[1] if array.ndim == 2 else 1
        row = ncomp * array.dtype.itemsize
        stride = align4(row)
        data = array.reshape(len(array), ncomp)
        if stride != row:
            padded = np.zeros((len(array), stride), dtype=np.uint8)
            padded[:, :row] = data.view(np.uint8).reshape(len(array), row)
            raw = padded.tobytes()
        else:
            raw = data.tobytes()
        pad = align4(len(raw)) - len(raw)
        offset = self.base + self.size
        self.blobs.append(raw + b"\0" * pad)
        self.size += len(raw) + pad
        view = {"buffer": 0, "byteOffset": offset, "byteLength": len(raw)}
        if stride != row:
            view["byteStride"] = stride
        if target:
            view["target"] = target
        self.gltf["bufferViews"].append(view)
        acc = {"bufferView": len(self.gltf["bufferViews"]) - 1, "componentType": component, "count": len(array), "type": acc_type}
        if normalized:
            acc["normalized"] = True
        if minmax:
            acc["min"], acc["max"] = minmax
        self.gltf["accessors"].append(acc)
        return len(self.gltf["accessors"]) - 1


def restore(gltf, extras):
    """Remet le glTF dans son état d'avant cuisson (accessoires, vues et primitives)."""
    del gltf["accessors"][extras["accessors"]:]
    del gltf["bufferViews"][extras["bufferViews"]:]
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            original = prim.get("extras", {}).pop("roadUvOrig", None)
            if original is None:
                continue
            prim["attributes"] = original["attributes"]
            if original["indices"] is None:
                prim.pop("indices", None)
            else:
                prim["indices"] = original["indices"]
            if not prim["extras"]:
                del prim["extras"]
    del gltf["asset"]["extras"]["roadUvBake"]
    if not gltf["asset"]["extras"]:
        del gltf["asset"]["extras"]


def texcoord1_user(gltf, material_index):
    """Nom du matériau s'il lit déjà TEXCOORD_1 (texCoord: 1), sinon None."""
    material = gltf["materials"][material_index]
    pbr = material.get("pbrMetallicRoughness", {})
    normal = material.get("normalTexture")
    if isinstance(normal, dict) and normal.get("scale", 1.0) == 0:
        normal = None  # normale d'échelle 0 (export Sketchfab d'Imola) : emplacement inerte, TEXCOORD_1 remplaçable
    infos = [pbr.get("baseColorTexture"), pbr.get("metallicRoughnessTexture"), normal,
             material.get("occlusionTexture"), material.get("emissiveTexture")]
    if any(isinstance(info, dict) and info.get("texCoord", 0) == 1 for info in infos):
        return material.get("name", "material_%d" % material_index)
    return None


def bake(glb_path, frames_path, materials_path, log=print):
    started = time.time()
    frames = rp.RoadFrames.load(frames_path)
    glb = Glb(glb_path)
    gltf = glb.gltf
    warnings = []
    try:
        extras = gltf.get("asset", {}).get("extras", {}).get("roadUvBake")
        bin_base = glb.bin_length
        if extras:
            restore(gltf, extras)
            bin_base = extras["binBase"]
        stats_base = {"accessors": len(gltf.setdefault("accessors", [])), "bufferViews": len(gltf.setdefault("bufferViews", []))}
        writer = Writer(gltf, bin_base)
        worlds = mesh_world_matrices(gltf)
        half, length = frames.half_width, frames.length
        stats = {}
        seams = 0
        received = 0

        for mesh_index, mesh in enumerate(gltf.get("meshes", [])):
            matrices = worlds.get(mesh_index, [])
            if len(matrices) != 1:
                if len(matrices) > 1:
                    warnings.append("maillage %d (%s) référencé par %d nœuds : ignoré" % (mesh_index, mesh.get("name", ""), len(matrices)))
                continue
            world = frames.glb_to_iso @ matrices[0]
            linear = world[:3, :3]
            normal_matrix = np.linalg.inv(linear).T
            cache = {}
            for prim in mesh["primitives"]:
                attrs = prim.get("attributes", {})
                if "POSITION" not in attrs:
                    continue
                pos_index = attrs["POSITION"]
                if pos_index not in cache:
                    raw = read_accessor(glb, pos_index)
                    iso = to_float(raw, gltf["accessors"][pos_index]) @ linear.T + world[:3, 3]
                    s, o, d = rp.project(iso, frames)
                    on = (d <= half + 1.0) & (np.abs(iso[:, 2] - rp.road_height(s, frames)) <= ON_ROAD_DZ)
                    cache[pos_index] = (iso, s, o, on)
                iso, s, o, on = cache[pos_index]
                n = len(iso)
                indices = None
                if "indices" in prim:
                    indices = read_accessor(glb, prim["indices"])[:, 0].astype(np.int64)
                if "NORMAL" in attrs:
                    normals = to_float(read_accessor(glb, attrs["NORMAL"]), gltf["accessors"][attrs["NORMAL"]]) @ normal_matrix.T
                    norm = np.linalg.norm(normals, axis=1)
                    up_vertex = normals[:, 2] >= 0.7 * np.maximum(norm, 1e-12)
                else:
                    up_vertex = np.zeros(n, dtype=bool)
                    if prim.get("mode", 4) == 4:
                        tri = (indices if indices is not None else np.arange(n)).reshape(-1, 3)
                        face = np.cross(iso[tri[:, 1]] - iso[tri[:, 0]], iso[tri[:, 2]] - iso[tri[:, 0]])
                        acc = np.zeros((n, 3))
                        for c in range(3):
                            np.add.at(acc, tri[:, c], face)
                        up_vertex = acc[:, 2] >= 0.7 * np.maximum(np.linalg.norm(acc, axis=1), 1e-12)
                if "material" in prim and not prim.get("extras", {}).get("trackside"):  # primitives ajoutées par glb_edit : hors classement
                    name = gltf["materials"][prim["material"]].get("name", "material_%d" % prim["material"])
                    entry = stats.setdefault(name, [0, 0, 0])
                    entry[0] += n
                    entry[1] += int(on.sum())
                    entry[2] += int((on & up_vertex).sum())
                if not on.any():
                    continue

                if "material" in prim:
                    user = texcoord1_user(gltf, prim["material"])
                    if user:
                        raise Refusal("TEXCOORD_1 déjà utilisé par " + user)
                received += 1
                uv = np.empty((n, 2), dtype=np.float32)
                uv[:] = SENTINEL
                uv[on, 0] = s[on]
                uv[on, 1] = o[on]
                new_attrs = dict(attrs)
                original = {"attributes": dict(attrs), "indices": prim.get("indices")}
                new_indices = None
                src_rows = None
                if frames.closed and prim.get("mode", 4) == 4:
                    tri = (indices if indices is not None else np.arange(n, dtype=np.int64)).reshape(-1, 3)
                    ts = s[tri]
                    seam = on[tri].all(axis=1) & ((ts.max(axis=1) - ts.min(axis=1)) > length / 2)
                    if seam.any():
                        seam_ids = np.nonzero(seam)[0]
                        seams += len(seam_ids)
                        src_rows = tri[seam_ids].reshape(-1)
                        extra = np.arange(n, n + len(src_rows), dtype=np.int64)
                        tri = tri.copy()
                        tri[seam_ids] = extra.reshape(-1, 3)
                        new_indices = tri.reshape(-1)
                        dup_uv = uv[src_rows].copy()
                        dup_uv[dup_uv[:, 0] < length / 2, 0] += np.float32(length)
                        uv = np.concatenate([uv, dup_uv])
                        for key, accessor_index in attrs.items():
                            acc = gltf["accessors"][accessor_index]
                            data = read_accessor(glb, accessor_index)
                            data = np.concatenate([data, data[src_rows]])
                            minmax = (acc["min"], acc["max"]) if "min" in acc and "max" in acc else None
                            new_attrs[key] = writer.add(data, acc["type"], acc["componentType"], 34962, acc.get("normalized", False), minmax)
                new_attrs["TEXCOORD_1"] = writer.add(uv, "VEC2", 5126, 34962)
                prim["attributes"] = new_attrs
                if new_indices is not None:
                    prim["indices"] = writer.add(new_indices.astype(np.uint32), "SCALAR", 5125, 34963)
                prim.setdefault("extras", {})["roadUvOrig"] = original

        gltf["asset"].setdefault("extras", {})["roadUvBake"] = {"version": 1, "binBase": bin_base, **stats_base}
        total = bin_base + writer.size
        gltf["buffers"][0]["byteLength"] = total
        write_glb(glb, gltf, bin_base, writer.blobs, total, glb_path + ".tmp")
    finally:
        glb.close()
    os.replace(glb_path + ".tmp", glb_path)

    materials = []
    for name in sorted(stats):
        n, on_road, up = stats[name]
        if n == 0 or on_road == 0:
            continue
        on_share, up_share = on_road / n, up / on_road
        is_kerb = bool(KERB.search(name))
        if on_share >= 0.5 and up_share >= (KERB_UP_MIN if is_kerb else 0.8):
            materials.append({"name": name, "kind": "kerb" if is_kerb else "road",
                              "vertices": n, "onRoad": round(on_share, 4), "up": round(up_share, 4)})
    document = {"version": 1, "glb": os.path.basename(glb_path), "roadLengthMeters": length, "materials": materials}
    with open(materials_path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(document, handle, ensure_ascii=False, indent=2)
        handle.write("\n")
    result = {"stats": stats, "materials": materials, "primitives": received, "seams": seams, "warnings": warnings, "seconds": time.time() - started}
    for w in warnings:
        log("AVERTISSEMENT " + w)
    return result


def write_glb(glb, gltf, bin_base, blobs, total, out_path):
    text = json.dumps(gltf, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    text += b" " * (align4(len(text)) - len(text))
    length = 12 + 8 + len(text) + 8 + total
    with open(out_path, "wb") as out:
        out.write(struct.pack("<III", 0x46546C67, 2, length))
        out.write(struct.pack("<II", len(text), CHUNK_JSON))
        out.write(text)
        out.write(struct.pack("<II", total, CHUNK_BIN))
        step = 64 << 20
        for start in range(0, bin_base, step):
            out.write(glb.map[glb.bin_start + start:glb.bin_start + min(bin_base, start + step)])
        for blob in blobs:
            out.write(blob)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--glb", required=True)
    parser.add_argument("--frames", required=True)
    parser.add_argument("--materials", required=True)
    args = parser.parse_args()
    try:
        result = bake(args.glb, args.frames, args.materials)
    except Refusal as error:
        print(str(error))
        return 2
    names = lambda kind: ", ".join(m["name"] for m in result["materials"] if m["kind"] == kind) or "(aucun)"
    print("cuisson : %d primitives, %d triangles de couture, %.1f s" % (result["primitives"], result["seams"], result["seconds"]))
    print("road : " + names("road"))
    print("kerb : " + names("kerb"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
