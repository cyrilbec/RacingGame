"""Budgets de triangles et écart d'emprise d'un bâtiment généré (contrat-hotel.md).

python -I tools/content/trackside/check_building_footprint.py hotel_t7 [--max-p95 0.5]
Lit content/trackside/<id>/<id>.glb et buildings/<id>.footprint.json ; code de sortie 1 si un budget ou le seuil p95 n'est pas tenu.
Écart : pour chaque point du contour relevé de l'original (`referenceBoundaryXZ`), distance au plus proche pan de mur du niveau 0
(triangles verticaux dont le pied est à moins de 1 m du sol, matériaux mur, vitre, bandeau) ; p95 et maximum.
"""
import argparse
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(HERE, ".."))
from glb_geometry import GlbGeometry  # noqa: E402

BUDGETS = {"hotel_t7": (120000, 25000, 3000)}
FACADE = ("wall", "glass", "trim")


def lod_triangles(path):
    """{niveau: [(matériau, triangles [n,3,3] en repère GLB x, y, z)]} (nœuds LOD0, LOD1, LOD2)."""
    geo = GlbGeometry(__import__("pathlib").Path(path))
    result = {}
    for lod in range(3):
        parts = []
        for index in geo.names[f"LOD{lod}"]:
            for material, iso in geo.parts(index):
                glb = np.stack([-iso[..., 1], iso[..., 2], -iso[..., 0]], axis=-1)
                parts.append((material, glb))
        result[lod] = parts
    return result


def triangle_counts(levels):
    return [sum(len(t) for _, t in levels[lod]) for lod in range(3)]


def wall_segments(levels, centre):
    """Segments (x0, z0, x1, z1) en repère monde des pans de mur verticaux du niveau 0 de LOD0."""
    segs = []
    for material, tris in levels[0]:
        if not any(material.endswith("_" + k) for k in FACADE):
            continue
        n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
        n = n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
        keep = (np.abs(n[:, 1]) < 0.2) & (tris[:, :, 1].min(axis=1) < 1.0)
        for t in tris[keep]:
            xz = t[:, [0, 2]]
            a = xz[np.argmin(xz @ [1, 0.37])]
            b = xz[np.argmax(xz @ [1, 0.37])]
            segs.append((a[0], a[1], b[0], b[1]))
    segs = np.array(segs)
    segs[:, [0, 2]] += centre[0]
    segs[:, [1, 3]] += centre[1]
    return segs


def boundary_gap(points, segs, chunk=400):
    p = np.asarray(points)
    out = np.empty(len(p))
    a, b = segs[:, :2], segs[:, 2:]
    d = b - a
    ll = np.maximum((d * d).sum(axis=1), 1e-12)
    for i in range(0, len(p), chunk):
        q = p[i:i + chunk, None, :] - a[None]
        t = np.clip((q * d[None]).sum(axis=2) / ll[None], 0, 1)
        e = q - d[None] * t[..., None]
        out[i:i + chunk] = np.sqrt((e * e).sum(axis=2)).min(axis=1)
    return out


def measure(asset_id):
    with open(os.path.join(HERE, "buildings", asset_id + ".footprint.json"), encoding="utf-8") as handle:
        foot = json.load(handle)
    levels = lod_triangles(os.path.join(ROOT, "content", "trackside", asset_id, asset_id + ".glb"))
    gap = boundary_gap(foot["referenceBoundaryXZ"], wall_segments(levels, foot["centerXZ"]))
    return triangle_counts(levels), float(np.percentile(gap, 95)), float(gap.max()), float(np.median(gap))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("asset")
    parser.add_argument("--max-p95", type=float, default=0.5)
    args = parser.parse_args()
    counts, p95, worst, median = measure(args.asset)
    budgets = BUDGETS[args.asset]
    ok = all(c <= b for c, b in zip(counts, budgets)) and p95 < args.max_p95
    print(f"{args.asset} : triangles {counts} budgets {list(budgets)} ; écart d'emprise médian {median:.2f} m p95 {p95:.2f} m max {worst:.2f} m -> {'OK' if ok else 'ECHEC'}")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
