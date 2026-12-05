"""Relevé d'un bâtiment d'origine d'un circuit (contrat-hotel.md) : triangles des matériaux donnés autour d'une station, emprise orientée,
hauteurs, matériaux voisins dans l'emprise. Écrit `buildings/<id>.footprint.json` (repère GLB monde = Godot, Y haut).

python -I tools/content/trackside/survey_building.py --stage content/stages/sebring --frames artifacts/road-uv/sebring/road_frames.json
    --id hotel_t7 --materials SEBRING_HOTELWALL_1 SEBRING_HOTELWINDOWS_1 --station 1992 --radius 80 [--out fichier] [--inventory]
"""
import argparse
import glob
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import glb_edit  # noqa: E402
from road_projection import RoadFrames  # noqa: E402


def project(points_iso, frames, chunk=4000):
    """(station, offset, distance) au repère le plus proche de l'axe (force brute : la grille de `road_projection` ne couvre que la piste)."""
    xy = np.asarray(points_iso, dtype=np.float64)[:, :2]
    ref = frames.frames
    st, dist = np.empty(len(xy)), np.empty(len(xy))
    for i in range(0, len(xy), chunk):
        d = np.linalg.norm(xy[i:i + chunk, None, :] - ref[None, :, 1:3], axis=2)
        k = d.argmin(axis=1)
        st[i:i + chunk], dist[i:i + chunk] = ref[k, 0], d[np.arange(len(k)), k]
    return st, np.zeros(len(xy)), dist


def collect(original, frames, names, station, radius, box=None):
    """{nom de matériau: (sommets monde des triangles [n,3,3])} retenus autour de la station (centroïde à moins de `radius` m de l'axe étendu)."""
    gltf, glb = original.gltf, original.glb
    worlds = bru.mesh_world_matrices(gltf)
    a = frames.glb_to_iso
    result = {}
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        matrices = worlds.get(mesh_index, [])
        if len(matrices) != 1:
            continue
        for prim in mesh["primitives"]:
            if "material" not in prim or prim.get("mode", 4) != 4:
                continue
            name = gltf["materials"][prim["material"]].get("name", "")
            if names is not None and name not in names:
                continue
            attrs = prim["attributes"]
            pos = bru.to_float(bru.read_accessor(glb, attrs["POSITION"]), gltf["accessors"][attrs["POSITION"]])
            world = pos @ matrices[0][:3, :3].T + matrices[0][:3, 3]
            ids = bru.read_accessor(glb, prim["indices"])[:, 0].astype(np.int64) if "indices" in prim else np.arange(len(pos))
            tri = world[ids.reshape(-1, 3)]
            c = tri.mean(axis=1)
            if box is not None:
                keep = (c[:, 0] > box[0]) & (c[:, 0] < box[1]) & (c[:, 2] > box[2]) & (c[:, 2] < box[3])
            else:
                st, _, dist = project(c @ a[:3, :3].T + a[:3, 3], frames)
                keep = (np.abs(st - station) < radius) & (dist < radius + 60)
            if keep.any():
                result.setdefault(name, []).append(tri[keep])
    return {k: np.concatenate(v) for k, v in result.items()}


# ---------------------------------------------------------------- masses (trame 0,25 m dans le repère du rectangle orienté)
RES = 0.25
LEVELS = (3.2, 6.0, 9.0, 11.6)   # hauteurs d'égout quantifiées des volumes bas
MAIN_MIN = 13.0                  # hauteur au-dessus du sol à partir de laquelle un volume est le corps principal
PYRAMID_MIN = 15.4


def raster_heights(tris, u, w, centre, material_names):
    """Trame de hauteurs (au-dessus de rien : valeur brute en Y) des faces non verticales et non tournées vers le bas ; -99 hors emprise."""
    from PIL import Image, ImageDraw
    local = tris[:, :, [0, 2]] - centre
    a, b = local @ u, local @ w
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    norm = np.linalg.norm(n, axis=1)
    keep = (n[:, 1] / np.maximum(norm, 1e-12)) > 0.2
    ox, oy = a.min() - 2.0, b.min() - 2.0
    cols, rows = int((a.max() - ox + 2.0) / RES), int((b.max() - oy + 2.0) / RES)
    image = Image.new("F", (cols, rows), -99.0)
    draw = ImageDraw.Draw(image)
    height = tris[:, :, 1].mean(axis=1)
    for i in np.argsort(height):
        if keep[i]:
            pts = [((a[i, k] - ox) / RES, (b[i, k] - oy) / RES) for k in range(3)]
            draw.polygon(pts, fill=float(height[i]), outline=float(height[i]))
    return np.array(image), ox, oy


def shift(mask, dy, dx):
    out = np.zeros_like(mask)
    h, w = mask.shape
    out[max(dy, 0):h + min(dy, 0), max(dx, 0):w + min(dx, 0)] = mask[max(-dy, 0):h + min(-dy, 0), max(-dx, 0):w + min(-dx, 0)]
    return out


def dilate(mask, r):
    out = mask.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            out |= shift(mask, dy, dx)
    return out


def erode(mask, r):
    return ~dilate(~mask, r)


def components(mask):
    """Étiquettes de composantes 4-connexes (parcours en largeur)."""
    labels = np.zeros(mask.shape, np.int32)
    count = 0
    h, w = mask.shape
    for y, x in zip(*np.nonzero(mask)):
        if labels[y, x]:
            continue
        count += 1
        labels[y, x] = count
        stack = [(y, x)]
        while stack:
            cy, cx = stack.pop()
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not labels[ny, nx]:
                    labels[ny, nx] = count
                    stack.append((ny, nx))
    return labels, count


def clean(mask, open_r, min_area):
    mask = dilate(erode(mask, open_r), open_r)
    mask = erode(dilate(mask, 2), 2)
    labels, count = components(mask)
    for k in range(1, count + 1):
        if (labels == k).sum() * RES * RES < min_area:
            mask[labels == k] = False
    return mask


def trace_loops(mask):
    """Contours du masque (cellules entières) : boucles de sommets (colonne, ligne), intérieur à gauche (anti-horaire hors trame)."""
    edges = {}
    h, w = mask.shape
    padded = np.zeros((h + 2, w + 2), bool)
    padded[1:-1, 1:-1] = mask
    for y, x in zip(*np.nonzero(mask)):
        if not padded[y, x + 1]:      # voisin du haut absent : arête vers la droite
            edges.setdefault((x, y), []).append((x + 1, y))
        if not padded[y + 2, x + 1]:  # bas
            edges.setdefault((x + 1, y + 1), []).append((x, y + 1))
        if not padded[y + 1, x]:      # gauche
            edges.setdefault((x, y + 1), []).append((x, y))
        if not padded[y + 1, x + 2]:  # droite
            edges.setdefault((x + 1, y), []).append((x + 1, y + 1))
    loops = []
    while edges:
        start = next(iter(edges))
        loop, cur = [start], start
        while True:
            nxt = edges[cur].pop()
            if not edges[cur]:
                del edges[cur]
            if nxt == start:
                break
            loop.append(nxt)
            cur = nxt
            if cur not in edges:
                break
        loops.append(loop)
    return loops


def douglas_peucker(points, tol):
    """Simplification d'une boucle fermée (pas de répétition du premier point)."""
    pts = np.asarray(points, dtype=np.float64)
    ring = np.concatenate([pts, pts[:1]])

    def rec(lo, hi):
        if hi <= lo + 1:
            return [lo]
        d = ring[hi] - ring[lo]
        norm = float(np.hypot(*d))
        mid = ring[lo + 1:hi]
        if norm > 1e-9:
            dist = np.abs(d[0] * (mid[:, 1] - ring[lo, 1]) - d[1] * (mid[:, 0] - ring[lo, 0])) / norm
        else:
            dist = np.linalg.norm(mid - ring[lo], axis=1)
        k = int(dist.argmax())
        if dist[k] > tol:
            return rec(lo, lo + 1 + k) + rec(lo + 1 + k, hi)
        return [lo]
    far = int(np.linalg.norm(pts - pts[0], axis=1).argmax())
    idx = sorted(set(rec(0, far) + rec(far, len(pts))))
    return pts[idx]


def signed_area(p):
    x, y = p[:, 0], p[:, 1]
    return 0.5 * float(np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y))


def loops_to_world(mask, ox, oy, u, w, centre, tol):
    out = []
    for loop in trace_loops(mask):
        if len(loop) < 4:
            continue
        pts = np.array(loop, dtype=np.float64) * RES + np.array([ox, oy])
        pts = douglas_peucker(pts, tol)
        if len(pts) < 3 or abs(signed_area(pts)) < 1.0:
            continue
        world = centre + pts[:, :1] * u + pts[:, 1:] * w
        out.append(np.round(world, 2).tolist())
    return out


def reference_boundary(hm, ox, oy, u, w, centre, ground, step=2):
    """Points (repère monde x, z) du contour de la matière au-dessus de 3 m, tirés de la trame brute (sans simplification) : mesure d'écart d'emprise."""
    rel = hm - ground
    mask = clean((rel >= 3.0) & (rel > -90), 1, 10.0)
    edge = mask & ~(shift(mask, 1, 0) & shift(mask, -1, 0) & shift(mask, 0, 1) & shift(mask, 0, -1))
    ys, xs = np.nonzero(edge)
    keep = ((xs + 2 * ys) % step) == 0
    pts = np.stack([xs[keep] + 0.5, ys[keep] + 0.5], axis=1) * RES + np.array([ox, oy])
    world = centre + pts[:, :1] * u + pts[:, 1:] * w
    return np.round(world, 2).tolist()


def masses_from_raster(hm, ox, oy, u, w, centre, ground):
    """Volumes (corps principal, volumes bas) et toitures en pyramide relevés dans la trame de hauteurs."""
    rel = hm - ground
    present = rel > -90
    main = clean((rel >= MAIN_MIN) & present, 3, 8.0)
    low_raw = present & ~main & (rel >= 1.0)
    labels, count = components(clean(low_raw, 3, 6.0))
    volumes = []
    if main.any():
        volumes.append({"kind": "main", "heightMeters": float(np.median(rel[main & (rel < PYRAMID_MIN)])),
                        "loops": loops_to_world(main, ox, oy, u, w, centre, 0.5)})
    for k in range(1, count + 1):
        region = labels == k
        top = float(np.percentile(rel[region], 85))
        level = min(LEVELS, key=lambda v: abs(v - top))
        volumes.append({"kind": "low", "heightMeters": level, "rawTopMeters": top, "loops": loops_to_world(region, ox, oy, u, w, centre, 0.5)})
    pyr_mask = clean((rel >= PYRAMID_MIN) & present, 2, 3.0)
    labels, count = components(pyr_mask)
    pyramids = []
    for k in range(1, count + 1):
        ys, xs = np.nonzero(labels == k)
        pts = np.stack([xs + 0.5, ys + 0.5], axis=1) * RES + np.array([ox, oy])
        mean = pts.mean(axis=0)
        cov = np.cov((pts - mean).T)
        vals, vecs = np.linalg.eigh(cov)
        axis = vecs[:, 1]
        along, across = (pts - mean) @ axis, (pts - mean) @ np.array([-axis[1], axis[0]])
        c_local = mean + axis * (along.max() + along.min()) / 2 + np.array([-axis[1], axis[0]]) * (across.max() + across.min()) / 2
        pyramids.append({"centerXZ": [float(v) for v in (centre + c_local[0] * u + c_local[1] * w)],
                         "axisXZ": [float(v) for v in (axis[0] * u + axis[1] * w)],
                         "sizeAlong": float(along.max() - along.min()), "sizeAcross": float(across.max() - across.min()),
                         "apexMeters": float(rel[labels == k].max())})
    return volumes, pyramids


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", required=True)
    ap.add_argument("--frames", required=True)
    ap.add_argument("--id", required=True)
    ap.add_argument("--materials", nargs="+", required=True)
    ap.add_argument("--station", type=float, required=True)
    ap.add_argument("--radius", type=float, default=80.0)
    ap.add_argument("--out")
    ap.add_argument("--inventory", action="store_true", help="liste les autres matériaux dans l'emprise sans écrire")
    args = ap.parse_args()
    frames = RoadFrames.load(args.frames)
    original = glb_edit.OriginalGlb(sorted(glob.glob(os.path.join(args.stage, "*.glb")))[0])
    main_tris = collect(original, frames, set(args.materials), args.station, args.radius)
    allv = np.concatenate([t.reshape(-1, 3) for t in main_tris.values()])
    # Composante principale : sommets les plus proches de la station (grappe de 120 m autour du centre le plus dense).
    xz = allv[:, [0, 2]]
    centre = np.median(xz, axis=0)
    for _ in range(5):
        near = np.linalg.norm(xz - centre, axis=1) < 90
        centre = np.median(xz[near], axis=0)
    sel = {}
    for k, t in main_tris.items():
        c = t.mean(axis=1)[:, [0, 2]]
        sel[k] = t[np.linalg.norm(c - centre, axis=1) < 90]
    pts = np.concatenate([t.reshape(-1, 3) for t in sel.values()])
    xz = pts[:, [0, 2]]
    # Axes principaux (rectangle orienté minimal parmi 180 angles).
    best = None
    for deg in np.arange(0, 180, 0.5):
        r = np.radians(deg)
        u = np.array([np.cos(r), -np.sin(r)])
        w = np.array([np.sin(r), np.cos(r)])
        pu, pw = xz @ u, xz @ w
        area = (np.percentile(pu, 99.5) - np.percentile(pu, 0.5)) * (np.percentile(pw, 99.5) - np.percentile(pw, 0.5))
        if best is None or area < best[0]:
            best = (area, deg, u, w)
    _, deg, u, w = best
    pu, pw = xz @ u, xz @ w
    lo_u, hi_u, lo_w, hi_w = pu.min(), pu.max(), pw.min(), pw.max()
    centre_local = np.array([(lo_u + hi_u) / 2, (lo_w + hi_w) / 2])
    centre_xz = u * centre_local[0] + w * centre_local[1]
    ground = float(np.percentile(pts[:, 1], 1))
    top = float(pts[:, 1].max())
    # Histogramme des hauteurs de sommets : étages et toits.
    hist, edges = np.histogram(pts[:, 1] - ground, bins=np.arange(-1, (top - ground) + 1.5, 0.5))
    # Contour : enveloppe convexe des sommets au sol (pour l'écart p95).
    from math import atan2
    p = sorted(set(map(tuple, np.round(xz, 2))))

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lower, upper = [], []
    for q in p:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], q) <= 0:
            lower.pop()
        lower.append(q)
    for q in reversed(p):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], q) <= 0:
            upper.pop()
        upper.append(q)
    hull = lower[:-1] + upper[:-1]
    # Matériaux voisins dans l'emprise (rectangle élargi de 3 m).
    neighbours = {}
    if True:
        every = collect(original, frames, None, args.station, args.radius, (xz[:, 0].min() - 10, xz[:, 0].max() + 10, xz[:, 1].min() - 10, xz[:, 1].max() + 10))
        for k, t in every.items():
            if k in args.materials:
                continue
            c = t.mean(axis=1)
            cu, cw = c[:, [0, 2]] @ u, c[:, [0, 2]] @ w
            inside = (cu > lo_u - 3) & (cu < hi_u + 3) & (cw > lo_w - 3) & (cw < hi_w + 3) & (c[:, 1] > ground + 0.3)
            if inside.any():
                neighbours[k] = int(inside.sum())
    hm, ox, oy = raster_heights(np.concatenate(list(sel.values())), u, w, centre_xz, None)
    volumes, pyramids = masses_from_raster(hm, ox, oy, u, w, centre_xz, ground)
    inv = np.linalg.inv(frames.glb_to_iso)
    near_frames = frames.frames[np.abs(frames.frames[:, 0] - args.station) <= 200.0]
    glb_axis = near_frames[:, 1:4] @ inv[:3, :3].T + inv[:3, 3]
    hull_xz = np.array(hull)
    dists = np.linalg.norm(glb_axis[:, None, [0, 2]] - hull_xz[None, :, :], axis=2).min(axis=1)
    k = int(dists.argmin())
    tangent = glb_axis[min(k + 1, len(glb_axis) - 1)] - glb_axis[max(k - 1, 0)]
    road = {"stationNearest": float(near_frames[k, 0]), "pointXZ": [round(float(glb_axis[k, 0]), 2), round(float(glb_axis[k, 2]), 2)],
            "tangentXZ": [round(float(tangent[0] / np.linalg.norm(tangent[[0, 2]])), 3), round(float(tangent[2] / np.linalg.norm(tangent[[0, 2]])), 3)],
            "distanceMeters": round(float(dists[k]), 1)}
    reference = reference_boundary(hm, ox, oy, u, w, centre_xz, ground)
    summary = {
        "id": args.id, "stage": os.path.basename(os.path.normpath(args.stage)), "station": args.station,
        "materials": {k: int(len(v)) for k, v in sel.items()},
        "triangles": int(sum(len(v) for v in sel.values())),
        "yawDeg": float(deg), "axisU": [float(x) for x in u], "axisW": [float(x) for x in w],
        "centerXZ": [float(x) for x in centre_xz], "sizeU": float(hi_u - lo_u), "sizeW": float(hi_w - lo_w),
        "extentU": [float(lo_u), float(hi_u)], "extentW": [float(lo_w), float(hi_w)],
        "groundY": ground, "topY": top, "heightMeters": top - ground,
        "heightHistogram": {"binMeters": 0.5, "counts": [int(c) for c in hist]},
        "hullXZ": [[float(a), float(b)] for a, b in hull],
        "neighbourMaterials": neighbours,
        "volumes": volumes, "pyramids": pyramids, "road": road, "referenceBoundaryXZ": reference,
    }
    if args.inventory:
        print(json.dumps(summary, indent=1)[:6000])
        return 0
    out = args.out or os.path.join(HERE, "buildings", args.id + ".footprint.json")
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(summary, f, indent=1)
        f.write("\n")
    print("relevé :", out)
    print({k: summary[k] for k in ("triangles", "materials", "yawDeg", "sizeU", "sizeW", "groundY", "topY", "heightMeters", "neighbourMaterials")})
    original.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
