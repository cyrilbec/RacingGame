"""Palmiers de l'entrée de l'hôtel (prompt 29) : ajoute des `washingtonia` et des `sabal` à `vegetation.json`, sans toucher aux arbres existants.

python -I tools/content/trackside/add_hotel_palms.py --stage content/stages/sebring --id hotel_t7 [--frames artifacts/road-uv/sebring/road_frames.json]
Repère de l'entrée : centre de la terrasse (`buildings/<id>.points.json`) moins 8 m vers l'intérieur = pied de façade ; t le long de la façade,
n vers la route. Positions déterministes (graine fixe), écartées du bâtiment, de la dalle et des parasols. Altitude : sol voisin (matériaux
de sol du relevé, centroïde le plus proche). Les lignes ajoutées portent `"origin":"<id>"` : une relance les remplace, les autres lignes
(et leurs fins de ligne) restent d'origine.
"""
import argparse
import glob
import json
import math
import os
import random
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import glb_edit  # noqa: E402
import survey_building  # noqa: E402
from road_projection import RoadFrames  # noqa: E402

GROUND_MATERIALS = {"ac_ml_24", "ac_ml_27"}   # sol autour de l'hôtel (relevé : -2,0 à -2,4 m)
WALL_TO_MEAN = 8.0        # pied de façade -> centre des points de terrasse, le long de n
# (espèce, t, n, hauteur) : rangées de flanc (n petit) et de front (n 15 à 17 m) ; l'axe de l'entrée (|t| < 12) reste dégagé.
LAYOUT = [("washingtonia", -27, 3, 11.5), ("washingtonia", 27, 3, 12.0), ("washingtonia", -29, 12, 10.5), ("washingtonia", 29, 12, 11.0),
          ("washingtonia", -31, 16.5, 12.5), ("washingtonia", -21, 17, 9.5), ("washingtonia", 21, 17, 10.0), ("washingtonia", 31, 16.5, 12.0),
          ("sabal", -25, 8, 7.5), ("sabal", 25, 8, 7.0), ("sabal", -17, 15.5, 6.8), ("sabal", 17, 15.5, 7.2), ("sabal", -35, 6, 8.0), ("sabal", 35, 6, 7.6)]
JITTER = 1.2
KEEP_FROM_BUILDING = 3.0   # m : couronne et tronc hors des murs
KEEP_FROM_PARASOL = 2.5
KEEP_FROM_TREE = 3.5
R_MAX = 60.0
MARKER = ', "origin": "%s"'


def point_in_polygon(p, loop):
    inside = False
    for i in range(len(loop)):
        (x0, z0), (x1, z1) = loop[i], loop[(i + 1) % len(loop)]
        if (z0 > p[1]) != (z1 > p[1]) and p[0] < (x1 - x0) * (p[1] - z0) / (z1 - z0) + x0:
            inside = not inside
    return inside


def distance_to_loop(p, loop):
    best = 1e9
    for i in range(len(loop)):
        a, b = np.asarray(loop[i]), np.asarray(loop[(i + 1) % len(loop)])
        d = b - a
        t = np.clip(((np.asarray(p) - a) @ d) / max(float(d @ d), 1e-12), 0.0, 1.0)
        best = min(best, float(np.linalg.norm(np.asarray(p) - (a + d * t))))
    return best


def entrance_frame(footprint, terrace):
    """(pied de façade, t, n) en plan (x, z) : n regarde la route."""
    pts = np.asarray(terrace)[:, [0, 2]]
    mean = pts.mean(axis=0)
    t = np.linalg.svd(pts - mean, full_matrices=False)[2][0]
    n = np.array([-t[1], t[0]])
    if (np.asarray(footprint["road"]["pointXZ"]) - mean) @ n < 0:
        n = -n
    return mean - WALL_TO_MEAN * n, t, n


def ground_samples(stage_dir, frames, footprint):
    hull = np.asarray(footprint["hullXZ"])
    box = (hull[:, 0].min() - 25, hull[:, 0].max() + 45, hull[:, 1].min() - 25, hull[:, 1].max() + 25)
    original = glb_edit.OriginalGlb(sorted(glob.glob(os.path.join(stage_dir, "*.glb")))[0])
    try:
        found = survey_building.collect(original, frames, GROUND_MATERIALS, 0, 0, box)
    finally:
        original.close()
    tri = np.concatenate(list(found.values()))
    return tri.mean(axis=1)


def palms(footprint, terrace, ground, trees, id):
    rng = random.Random(29)
    wall, t, n = entrance_frame(footprint, terrace)
    loops = [loop for volume in footprint["volumes"] for loop in volume["loops"]]
    parasols = np.asarray(terrace)[:, [0, 2]]
    existing = np.asarray([[tree["x"], tree["z"]] for tree in trees])
    out = []
    for species, lt, ln, height in LAYOUT:
        for _ in range(20):
            point = wall + t * (lt + rng.uniform(-JITTER, JITTER)) + n * (ln + rng.uniform(-JITTER, JITTER))
            if any(point_in_polygon(point, loop) or distance_to_loop(point, loop) < KEEP_FROM_BUILDING for loop in loops):
                continue
            if np.linalg.norm(parasols - point, axis=1).min() < KEEP_FROM_PARASOL:
                continue
            if len(existing) and np.linalg.norm(existing - point, axis=1).min() < KEEP_FROM_TREE:
                continue
            nearest = ground[np.argmin(np.linalg.norm(ground[:, [0, 2]] - point, axis=1))]
            out.append({"species": species, "variant": rng.randrange(3), "x": round(float(point[0]), 2), "y": round(float(nearest[1]), 2),
                        "z": round(float(point[1]), 2), "yawDeg": round(rng.uniform(0, 360), 1), "heightM": round(height * rng.uniform(0.95, 1.05), 2),
                        "rMaxM": R_MAX})
            existing = np.vstack([existing, point[None, :]]) if len(existing) else point[None, :]
            break
    return out


def line(tree, id):
    return ('    {"species": "%s", "variant": %d, "x": %s, "y": %s, "z": %s, "yawDeg": %s, "heightM": %s, "rMaxM": %s%s}' %
            (tree["species"], tree["variant"], tree["x"], tree["y"], tree["z"], tree["yawDeg"], tree["heightM"], tree["rMaxM"], MARKER % id))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", required=True)
    ap.add_argument("--id", default="hotel_t7")
    ap.add_argument("--frames", default=os.path.join("artifacts", "road-uv", "sebring", "road_frames.json"))
    args = ap.parse_args()
    buildings = os.path.join(HERE, "buildings")
    with open(os.path.join(buildings, args.id + ".footprint.json"), encoding="utf-8") as handle:
        footprint = json.load(handle)
    with open(os.path.join(buildings, args.id + ".points.json"), encoding="utf-8") as handle:
        terrace = json.load(handle)["terrace"]
    path = os.path.join(args.stage, "vegetation.json")
    with open(path, "rb") as handle:
        text = handle.read().decode("utf-8")
    eol = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(eol)
    marker = MARKER % args.id
    first = next(i for i, l in enumerate(lines) if l.strip() == '"trees": [')
    close = next(i for i in range(len(lines) - 1, first, -1) if lines[i].strip() == "]")
    kept = [l.rstrip(",") for l in lines[first + 1:close] if marker not in l]
    existing = [json.loads(l.rstrip(",")) for l in kept]
    ground = ground_samples(args.stage, RoadFrames.load(args.frames), footprint)
    added = palms(footprint, terrace, ground, existing, args.id)
    body = kept + [line(tree, args.id) for tree in added]
    new = lines[:first + 1] + [l + "," for l in body[:-1]] + [body[-1]] + lines[close:]
    with open(path, "wb") as handle:
        handle.write(eol.join(new).encode("utf-8"))
    print("palmiers %s : %d ajoutés (%s), %d arbres d'origine inchangés" %
          (args.id, len(added), ", ".join("%s %d" % (s, sum(1 for t in added if t["species"] == s)) for s in sorted({t["species"] for t in added})), len(existing)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
