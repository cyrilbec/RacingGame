"""Contrôle de la couche `wind` des GLB d'arbres (plan 63, contrat-modele.md).

    python tools/content/check_vegetation_wind.py                       # contrôle de la couche
    python tools/content/check_vegetation_wind.py --snapshot base.json  # relève triangles et boîtes (avant régénération)
    python tools/content/check_vegetation_wind.py --baseline base.json  # contrôle + triangles et boîtes inchangés

Par GLB et par LOD : `TEXCOORD_1` présent, u et v dans [0 ; 1], max(u) > 0,9, u = 0 au pied (sommets les plus bas).
Code de sortie 1 au moindre écart.
"""
import argparse
import json
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
TYPES = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
COMPONENTS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
NORM = {5121: 255.0, 5123: 65535.0}


def read_glb(path):
    data = path.read_bytes()
    magic, version, _ = struct.unpack_from("<4sII", data, 0)
    if magic != b"glTF" or version != 2:
        raise ValueError("GLB 2.0 attendu")
    size, _ = struct.unpack_from("<I4s", data, 12)
    doc = json.loads(data[20:20 + size])
    off = 20 + size
    bsize, _ = struct.unpack_from("<I4s", data, off)
    return doc, data[off + 8:off + 8 + bsize]


def accessor(doc, blob, index):
    acc = doc["accessors"][index]
    view = doc["bufferViews"][acc["bufferView"]]
    comp, n = TYPES[acc["componentType"]], COMPONENTS[acc["type"]]
    stride = view.get("byteStride", n * np.dtype(comp).itemsize)
    start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    rows = np.empty((acc["count"], n), comp)
    item = n * np.dtype(comp).itemsize
    if stride == item:
        rows[:] = np.frombuffer(blob, comp, acc["count"] * n, start).reshape(-1, n)
    else:
        for i in range(acc["count"]):
            rows[i] = np.frombuffer(blob, comp, n, start + i * stride)
    out = rows.astype(np.float64)
    if acc.get("normalized") and acc["componentType"] in NORM:
        out /= NORM[acc["componentType"]]
    return out


def uv1_of(doc, blob, attrs):
    return accessor(doc, blob, attrs["TEXCOORD_1"]) if "TEXCOORD_1" in attrs else None


def lods(doc, blob):
    """{nom du nœud : (triangles, minimum, maximum, texcoord_1 ou None, positions)}."""
    out = {}
    for node in doc["nodes"]:
        if "mesh" not in node or not node.get("name", "").startswith("LOD"):
            continue
        tris, uv1, pos, bark = 0, [], [], None
        prims = doc["meshes"][node["mesh"]]["primitives"]
        for prim in prims:
            attrs = prim["attributes"]
            tris += doc["accessors"][prim["indices"]]["count"] // 3
            pos.append(accessor(doc, blob, attrs["POSITION"]))
            if doc["materials"][prim["material"]].get("name", "").startswith("Bark"):
                bark = [pos[-1], uv1_of(doc, blob, attrs)]
            if "TEXCOORD_1" in attrs:
                uv1.append(accessor(doc, blob, attrs["TEXCOORD_1"]))
        pos = np.vstack(pos)
        out[node["name"]] = (tris, pos.min(0), pos.max(0), np.vstack(uv1) if len(uv1) == len(prims) else None, bark)
    return out


def measure(path):
    doc, blob = read_glb(path)
    result = {}
    for name, (tris, lo, hi, uv1, pos) in lods(doc, blob).items():
        result[name] = {"tris": tris, "min": [round(float(x), 4) for x in lo], "max": [round(float(x), 4) for x in hi], "uv1": uv1, "pos": pos}
    return result


def wind_errors(m):
    uv = m["uv1"]
    if uv is None:
        return ["TEXCOORD_1 absent"]
    errs = []
    if uv.min() < -1e-4 or uv.max() > 1 + 1e-4:
        errs.append(f"u/v hors [0;1] ({uv.min():.3f} .. {uv.max():.3f})")
    if uv[:, 0].max() <= 0.9:
        errs.append(f"max(u) = {uv[:, 0].max():.3f} <= 0,9")
    if m["pos"] is None or m["pos"][1] is None:
        return errs + ["pas de primitive Bark avec TEXCOORD_1"]
    pos, buv = m["pos"]
    foot = pos[:, 1] <= pos[:, 1].min() + 0.05  # pied du tronc : bas de l'écorce, glTF Y vers le haut
    if buv[foot, 0].max() > 1e-4:
        errs.append(f"u non nul au pied ({buv[foot, 0].max():.3f})")
    return errs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--snapshot")
    ap.add_argument("--baseline")
    ap.add_argument("--dir", default=str(ROOT / "content" / "vegetation"))
    args = ap.parse_args()
    files = sorted(Path(args.dir).glob("*/*_v[0-9].glb"))
    if not files:
        print("aucun GLB trouvé")
        return 1
    measured = {f"{p.parent.name}/{p.name}": measure(p) for p in files}
    if args.snapshot:
        flat = {k: {n: {"tris": v["tris"], "min": v["min"], "max": v["max"]} for n, v in lod.items()} for k, lod in measured.items()}
        Path(args.snapshot).write_text(json.dumps(flat, indent=1), encoding="utf-8")
        print(f"{len(flat)} GLB relevés dans {args.snapshot}")
        return 0
    base = json.loads(Path(args.baseline).read_text(encoding="utf-8")) if args.baseline else None
    fails = 0
    for key, lod in measured.items():
        for name, m in lod.items():
            errs = wind_errors(m)
            if base is not None:
                ref = base.get(key, {}).get(name)
                if ref is None:
                    errs.append("absent de la référence")
                else:
                    if ref["tris"] != m["tris"]:
                        errs.append(f"triangles {ref['tris']} -> {m['tris']}")
                    if np.abs(np.array(ref["min"]) - m["min"]).max() > 1e-3 or np.abs(np.array(ref["max"]) - m["max"]).max() > 1e-3:
                        errs.append("boîte englobante changée")
            if errs:
                fails += 1
                print(f"ECHEC {key} {name} : {'; '.join(errs)}")
    print(f"{len(measured)} GLB, {sum(len(v) for v in measured.values())} LOD, {fails} échec(s)")
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
