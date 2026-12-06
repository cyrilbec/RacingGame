"""Silhouettes d'immeubles lointaines (`tower_far_*`) et relevé du monde lointain (sol, eau, bâtiments existants).
Écrit `content/stages/<id>/horizon.json` (même schéma que `trackside.json`, chargé par `TracksideField`) depuis
`tools/content/trackside/dressing/<id>_horizon.json` (clés `stage`, `output`, `world`, `towers`, `undergrowth` ; la dernière
est lue par `place_undergrowth.py`).

python -I tools/content/trackside/place_horizon.py --stage content/stages/long_beach [--frames <road_frames.json>]

Une tour est retenue si : sa distance à l'axe est dans `range` ; son emprise (centre et quatre coins) repose sur le terrain de
base hors d'eau, sans autre géométrie du GLB d'origine ; depuis le point d'axe le plus proche, moins de `maxWaterM` d'eau la
séparent de la piste (le bord de mer reste dégagé) ; depuis aucun point de l'axe elle ne se trouve devant un bâtiment existant
(plus haut que `world.tallAboveM`) ; elle est à `spacing` m au moins des autres. Même entrées, mêmes octets (graine fixe).
"""
import argparse
import math
import os
import random
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
for sub in ("", "road_uv", "trackside"):
    sys.path.insert(0, os.path.join(ROOT, "tools", "content", sub))

import place_dressing as pd  # noqa: E402
import place_undergrowth as pu  # noqa: E402

OCCUPANCY_CELL = 4.0     # m : maille de la géométrie existante
TALL_CELL = 10.0         # m : maille des bâtiments existants
SAMPLE_AREA = 6.0        # m² de triangle par point d'échantillonnage
VIEW_STEP = 40.0         # m : points de vue le long de l'axe
WATER_STEP = 20.0        # m : pas du trajet piste -> tour


def surface_samples(triangles, seed=0):
    """Points (x, y, z ISO) couvrant des triangles : sommets, centres et tirages proportionnels à l'aire (graine fixe)."""
    area = np.linalg.norm(np.cross(triangles[:, 1] - triangles[:, 0], triangles[:, 2] - triangles[:, 0]), axis=1) / 2.0
    count = np.minimum((area / SAMPLE_AREA).astype(np.int64), 4000)
    index = np.repeat(np.arange(len(triangles)), count)
    rng = np.random.default_rng(seed)
    r1, r2 = np.sqrt(rng.random(len(index))), rng.random(len(index))
    picked = triangles[index]
    inner = picked[:, 0] * (1 - r1)[:, None] + picked[:, 1] * (r1 * (1 - r2))[:, None] + picked[:, 2] * (r1 * r2)[:, None]
    return np.concatenate([triangles.reshape(-1, 3), triangles.mean(axis=1), inner])


class World:
    """Monde lointain en repère ISO : terrain de base et eau (requête verticale), géométrie existante et bâtiments (mailles)."""

    def __init__(self, parts, spec):
        """`parts` : itérable (nom de matériau, triangles (n, 3, 3))."""
        from glb_geometry import SurfaceIndex
        base, water, ignore = (re.compile(spec[k]) for k in ("base", "water", "ignore"))
        tall_above = float(spec.get("tallAboveM", 8.0))
        triangles, is_water, occupied, tall = [], [], [], []
        for name, tris in parts:
            if not len(tris) or ignore.search(name):
                continue
            tris = np.asarray(tris, dtype=np.float64)
            if base.search(name):
                normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
                flat = np.abs(normal[:, 2]) > 1e-6       # les faces verticales ne portent rien
                triangles.append(tris[flat])
                is_water.append(np.full(int(flat.sum()), bool(water.search(name))))
                continue
            points = surface_samples(tris)
            occupied.append(np.unique(np.floor(points[:, :2] / OCCUPANCY_CELL).astype(np.int64), axis=0))
            high = points[points[:, 2] > tall_above]
            if len(high):
                tall.append(np.unique(np.floor(high[:, :2] / TALL_CELL).astype(np.int64), axis=0))
        self.water_flags = np.concatenate(is_water)
        self.index = SurfaceIndex(np.concatenate(triangles), cell=60)
        self.occupied = set(map(tuple, np.concatenate(occupied).tolist())) if occupied else set()
        self.tall = (np.unique(np.concatenate(tall), axis=0) + 0.5) * TALL_CELL if tall else np.zeros((0, 2))

    def ground(self, xy):
        """(eau?, hauteur) de la surface de base la plus haute, ou None hors du monde."""
        ids, heights = self.index.hits(np.asarray(xy[:2], dtype=np.float64))
        if not len(ids):
            return None
        top = int(np.argmax(heights))
        return bool(self.water_flags[ids[top]]), float(heights[top])

    def clear(self, xy, radius):
        """Vrai sans géométrie existante (hors base) dans le carré de demi-côté `radius`."""
        lo = np.floor((np.asarray(xy[:2]) - radius) / OCCUPANCY_CELL).astype(int)
        hi = np.floor((np.asarray(xy[:2]) + radius) / OCCUPANCY_CELL).astype(int)
        return not any((x, y) in self.occupied for x in range(lo[0], hi[0] + 1) for y in range(lo[1], hi[1] + 1))

    def water_length(self, a, b):
        """Longueur (m) du segment au-dessus de l'eau."""
        a, b = np.asarray(a[:2], dtype=np.float64), np.asarray(b[:2], dtype=np.float64)
        length = float(np.linalg.norm(b - a))
        steps = max(1, int(length / WATER_STEP))
        wet = 0
        for i in range(steps):
            found = self.ground(a + (b - a) * ((i + 0.5) / steps))
            wet += bool(found and found[0])
        return length * wet / steps


def load_world(stage_dir, spec):
    import glb_edit
    from glb_geometry import GlbGeometry
    from pathlib import Path
    glb = GlbGeometry(next(Path(stage_dir).glob("*.glb")), prepare=glb_edit.original_state)
    return World((part for index in sorted(glb.mesh_nodes) for part in glb.parts(index)), spec)


def viewpoints(axis):
    return np.array([axis.at(s)[:2] for s in np.arange(0.0, axis.length, VIEW_STEP)])


def in_front_of_building(views, tower_xy, radius, tall):
    """Vrai si, depuis un point de vue, un bâtiment existant se trouve derrière la tour dans son secteur angulaire."""
    if not len(tall):
        return False
    for view in views:
        to_tower = np.asarray(tower_xy[:2]) - view
        reach = float(np.linalg.norm(to_tower))
        if reach <= radius:
            return True
        to_tall = tall - view
        dist = np.linalg.norm(to_tall, axis=1)
        behind = dist > reach
        if not behind.any():
            continue
        cosine = (to_tall[behind] @ to_tower) / (dist[behind] * reach)
        half = math.asin(radius / reach) + np.arctan(TALL_CELL * 0.7 / dist[behind])
        if (np.arccos(np.clip(cosine, -1.0, 1.0)) < half).any():
            return True
    return False


def footing(world, xy, radius):
    """Hauteur de pose : le plus bas du centre et des quatre coins de l'emprise ; None si l'un est hors du monde ou dans l'eau."""
    heights = []
    for dx, dy in ((0, 0), (-1, -1), (-1, 1), (1, -1), (1, 1)):
        found = world.ground((xy[0] + dx * radius * 0.7, xy[1] + dy * radius * 0.7))
        if found is None or found[0]:
            return None
        heights.append(found[1])
    return min(heights)


def towers(axis, world, spec, log=print):
    """Instances de tours (repère Godot), triées, déterministes."""
    rng = random.Random(spec["seed"])
    views = viewpoints(axis)
    low, high = spec["range"]
    lo, hi = axis.p[:, :2].min(axis=0) - high, axis.p[:, :2].max(axis=0) + high
    variants = spec["variants"]
    placed, out, rejects = [], [], {}

    def reject(reason):
        rejects[reason] = rejects.get(reason, 0) + 1

    for _ in range(spec["attempts"]):
        if len(out) >= spec["count"]:
            break
        xy = np.array([rng.uniform(lo[0], hi[0]), rng.uniform(lo[1], hi[1])])
        pick, acc, chosen = rng.random() * sum(v["weight"] for v in variants), 0.0, variants[-1]
        for variant in variants:
            acc += variant["weight"]
            if pick <= acc:
                chosen = variant
                break
        scale = round(rng.uniform(*spec["scale"]), 3)
        yaw = spec["gridYawDeg"] + 90.0 * rng.randrange(4)
        tint = list(spec["tints"][rng.randrange(len(spec["tints"]))])
        radius = chosen["radius"] * scale
        if pu.value_noise(xy[0], xy[1], spec["clusterM"], spec["seed"]) < spec["clusterMin"]:
            reject("clairière")
            continue
        _, foot, dist = axis.nearest(xy)
        if not low <= dist <= high:
            reject("distance")
            continue
        if any((xy[0] - x) ** 2 + (xy[1] - y) ** 2 < (spec["spacing"] + radius + r) ** 2 for x, y, r in placed):
            reject("voisine")
            continue
        base = footing(world, xy, radius)
        if base is None:
            reject("eau ou vide")
            continue
        if not world.clear(xy, radius + spec["marginM"]):
            reject("géométrie")
            continue
        if world.water_length(foot, xy) > spec["maxWaterM"]:
            reject("au-delà de l'eau")
            continue
        if in_front_of_building(views, xy, radius, world.tall):
            reject("devant un bâtiment")
            continue
        placed.append((xy[0], xy[1], radius))
        x, y, z = pd.iso_to_godot((xy[0], xy[1], base - spec["sinkM"]))
        out.append({"asset": chosen["asset"], "x": x, "y": y, "z": z, "yawDeg": yaw % 360.0, "scale": [scale] * 3, "tint": tint})
    log("tours : %d placées sur %d demandées ; rejets %s" %
        (len(out), spec["count"], ", ".join("%s %d" % kv for kv in sorted(rejects.items()))))
    out.sort(key=lambda i: (i["asset"], round(i["x"], 3), round(i["z"], 3)))
    return out


def config_path(stage_id):
    return os.path.join(HERE, "dressing", stage_id + "_horizon.json")


def main():
    import place_objects as po
    from road_projection import RoadFrames
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True)
    parser.add_argument("--config")
    parser.add_argument("--frames")
    args = parser.parse_args()
    stage = args.stage if os.path.isabs(args.stage) else os.path.join(ROOT, args.stage)
    stage_id = os.path.basename(stage.rstrip("/\\"))
    config = pd.read_json(args.config or config_path(stage_id))
    frames_path = args.frames or os.path.join(ROOT, "artifacts", "road-uv", stage_id, "road_frames.json")
    if not os.path.isfile(frames_path):
        sys.exit("Repères absents : %s" % frames_path)
    library = {a["id"] for a in pd.read_json(os.path.join(ROOT, "content", "trackside", "assets.json"))["assets"]}
    missing = sorted(v["asset"] for v in config["towers"]["variants"] if v["asset"] not in library)
    if missing:
        sys.exit("Objets absents de assets.json : %s" % ", ".join(missing))
    axis = pd.Axis(RoadFrames.load(frames_path))
    instances = towers(axis, load_world(stage, config["world"]), config["towers"])
    changed = po.write_instances(os.path.join(stage, config.get("output", "horizon.json")), instances)
    counts = {}
    for item in instances:
        counts[item["asset"]] = counts.get(item["asset"], 0) + 1
    print("%s : %d instances %s, %s" % (config.get("output", "horizon.json"), len(instances), counts, "écrit" if changed else "inchangé"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
