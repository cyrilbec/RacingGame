"""Relit les GLB d'oiseaux : nœuds, triangles, texture, axes, envergure (2 %), segments d'aile. Sortie non nulle au moindre écart.

    python -I tools/content/wildlife/blender/check_glb.py --root content/wildlife white_ibis cattle_egret ...
"""
import argparse
import json
import os
import struct
import sys

NODES = {"ground_lod0", "fly_lod0", "ground_lod1", "fly_lod1"}
BUDGET = {0: 300, 1: 60}
FMT = {5126: ("f", 4), 5123: ("H", 2), 5125: ("I", 4)}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, _, _ = struct.unpack_from("<III", data, 0)
    if magic != 0x46546C67:
        raise ValueError("pas un GLB")
    off, js, binc = 12, None, b""
    while off < len(data):
        n, t = struct.unpack_from("<II", data, off)
        body = data[off + 8: off + 8 + n]
        if t == 0x4E4F534A:
            js = json.loads(body)
        elif t == 0x004E4942:
            binc = body
        off += 8 + n
    return js, binc


def accessor(js, binc, idx):
    a = js["accessors"][idx]
    bv = js["bufferViews"][a["bufferView"]]
    code, size = FMT[a["componentType"]]
    nc = NCOMP[a["type"]]
    stride = bv.get("byteStride") or size * nc
    base = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    out = []
    for i in range(a["count"]):
        out.append(struct.unpack_from("<" + code * nc, binc, base + i * stride))
    return out


def check(root, sid, species):
    errs = []
    d = os.path.join(root, sid)
    path = os.path.join(d, f"{sid}.glb")
    if not os.path.isfile(path):
        return [f"{sid} : {path} absent"]
    js, binc = read_glb(path)
    rig = json.load(open(os.path.join(d, "rig.json"), encoding="utf-8"))
    nodes = {n.get("name"): n for n in js["nodes"]}
    roots = js["scenes"][0]["nodes"]
    if {js["nodes"][i].get("name") for i in roots} != NODES or len(roots) != 4:
        errs.append(f"{sid} : nœuds racine {[js['nodes'][i].get('name') for i in roots]}")
        return errs
    if len(js.get("materials", [])) != 1:
        errs.append(f"{sid} : {len(js.get('materials', []))} matériaux (1 attendu)")
    imgs = js.get("images", [])
    if len(imgs) != 1 or "bufferView" not in imgs[0]:
        errs.append(f"{sid} : texture non incorporée ({len(imgs)} image)")
    else:
        bv = js["bufferViews"][imgs[0]["bufferView"]]
        head = binc[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + 24]
        w, h = struct.unpack(">II", head[16:24])
        if w > 256 or h > 256:
            errs.append(f"{sid} : texture {w}x{h} > 256")
    geo = {}
    for name in NODES:
        n = nodes[name]
        prim = js["meshes"][n["mesh"]]["primitives"]
        pos, tri = [], 0
        for pr in prim:
            pos += accessor(js, binc, pr["attributes"]["POSITION"])
            tri += (js["accessors"][pr["indices"]]["count"] if "indices" in pr else len(pos)) // 3
        lod = int(name[-1])
        if tri > BUDGET[lod]:
            errs.append(f"{sid} {name} : {tri} triangles > {BUDGET[lod]}")
        geo[name] = (pos, tri)
        if "matrix" in n or "rotation" in n or "scale" in n or "translation" in n:
            t = n.get("translation", [0, 0, 0])
            if any(abs(c) > 1e-6 for c in t) or "matrix" in n or "rotation" in n or "scale" in n:
                errs.append(f"{sid} {name} : transformation de nœud non neutre")
    wing = species["wingspanMeters"]
    length = species["lengthMeters"]
    for lod in (0, 1):
        pos = geo[f"fly_lod{lod}"][0]
        xs = [p[0] for p in pos]
        ys = [p[1] for p in pos]
        zs = [p[2] for p in pos]
        span = max(xs) - min(xs)
        if abs(span - wing) > 0.02 * wing:
            errs.append(f"{sid} fly_lod{lod} : envergure {span:.3f} m, attendu {wing} m à 2 %")
        if abs((max(xs) + min(xs)) / 2) > 0.005:
            errs.append(f"{sid} fly_lod{lod} : asymétrique en X")
        if abs((max(ys) + min(ys)) / 2) > 0.1 * length:
            errs.append(f"{sid} fly_lod{lod} : centre en Y {(max(ys) + min(ys)) / 2:.3f} (origine = centre du corps)")
        ext = max(zs) - min(zs)
        if abs(ext - length) > 0.2 * length:
            errs.append(f"{sid} fly_lod{lod} : longueur {ext:.3f} m, attendu {length} m à 20 %")
        if min(zs) > -0.25 * length or max(zs) < 0.05 * length:
            errs.append(f"{sid} fly_lod{lod} : bec pas vers -Z")
        if rig["halfSpanMeters"] * 2 < wing * 0.98 or rig["halfSpanMeters"] * 2 > wing * 1.02:
            errs.append(f"{sid} rig.json halfSpanMeters {rig['halfSpanMeters']} incohérent")
    pos0 = geo["fly_lod0"][0]
    sh = rig["shoulderHalfWidthMeters"]
    xs = sorted({round(abs(p[0]), 3) for p in pos0 if abs(p[0]) > sh + 1e-3})
    if len(xs) < 4:
        errs.append(f"{sid} fly_lod0 : {len(xs)} segments d'aile au-delà de l'épaule (4 minimum)")
    inner = [p for p in pos0 if abs(p[0]) <= sh + 1e-4]
    if not inner:
        errs.append(f"{sid} fly_lod0 : rien à l'intérieur de l'épaule")
    for lod in (0, 1):
        pos = geo[f"ground_lod{lod}"][0]
        ys = [p[1] for p in pos]
        zs = [p[2] for p in pos]
        xs_ = [p[0] for p in pos]
        if abs(min(ys)) > 0.005:
            errs.append(f"{sid} ground_lod{lod} : pieds à y = {min(ys):.4f} (0 attendu)")
        if abs((max(xs_) + min(xs_)) / 2) > 0.005:
            errs.append(f"{sid} ground_lod{lod} : asymétrique en X")
        nf, nh = rig["neckForwardMeters"], rig["neckHeightMeters"]
        head = [p for p in pos if p[1] > nh]
        if not head or min(p[2] for p in head) > -nf:
            errs.append(f"{sid} ground_lod{lod} : tête/bec pas vers -Z (avant = -Z)")
        if max(zs) <= 0 or min(zs) >= 0:
            errs.append(f"{sid} ground_lod{lod} : maillage non centré sur les pieds en Z")
    return errs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True)
    ap.add_argument("species", nargs="+")
    a = ap.parse_args()
    known = {s["id"]: s for s in json.load(open(os.path.join(a.root, "species.json"), encoding="utf-8"))["species"]}
    bad = 0
    for sid in a.species:
        errs = check(a.root, sid, known[sid])
        if errs:
            bad += 1
            for e in errs:
                print("ECHEC", e)
        else:
            print(f"[wildlife] {sid} : GLB conforme")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
