"""Sous-bois et horizon de Sebring (prompt 23) : ajoute des palmiers nains, des buissons, des pins et un anneau d'arbres lointains
(imposteurs) à `vegetation.json`, sans toucher aux arbres existants.

python -I tools/content/trackside/place_undergrowth.py --stage content/stages/sebring [--frames artifacts/road-uv/sebring/road_frames.json]

Format de sortie : `content/stages/README.md#arbres-3d`. Les lignes ajoutées portent `"origin": "undergrowth"` : une relance les remplace,
les autres lignes (et leurs fins de ligne) restent d'origine. Même entrées, mêmes octets (graine fixe, aucun ordre dépendant de l'horloge).

Zones :
- sous-bois : 1 à 3 `saw_palmetto` ou `scrub` à 1,5-4,5 m d'un arbre existant (0 à 300 m de l'axe), au pied des clôtures (côté opposé à la piste)
  et en bouquets plus lâches ;
- lisière : un `slash_pine` derrière un arbre isolé (peu de voisins à 12 m), plus loin de l'axe ;
- anneau : `slash_pine` et `laurel_oak` au-delà de 820 m de l'axe, en masses (bruit de valeur) séparées de clairières, à 35 m au moins des arbres existants ;
  seule leur altitude est lue (sol voisin des arbres existants), ils ne sont vus qu'en imposteurs.
Rejets du sous-bois et de la lisière (même test que `place_dressing.py`) : à moins de `demi-largeur + 4 m` de l'axe, hors sol du GLB d'origine,
surface en dur (`road_materials.json`), sous un toit, pas derrière le premier obstacle de `obstacles.json`, couronne (`rMaxM`) à moins de
`clearanceM` de l'axe (12 m, demi-largeur de `rubber`), à moins de 1,2 m d'un autre objet (arbre, `trackside.json`, `dressing.json`, ajout).
"""
import argparse
import json
import math
import os
import random
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
for sub in ("", "road_uv", "trackside"):
    sys.path.insert(0, os.path.join(ROOT, "tools", "content", sub))

import place_dressing as pd  # noqa: E402

ORIGIN = "undergrowth"
MARKER = ', "origin": "%s"' % ORIGIN
SEED = 23
GAP = 1.2                       # m entre deux objets
CLEARANCE_MARGIN = 1.0          # m au-delà de clearanceM + rMaxM

UNDER = [("saw_palmetto", 0.6, (1.45, 1.85), 3.0), ("scrub", 0.4, (1.9, 2.5), 3.0)]   # (espèce, poids, hauteur, rMaxM)
UNDER_TREE_RANGE = (14.0, 300.0)   # m de l'axe : arbres entourés
UNDER_TREE_PROB = 0.2
UNDER_EACH = (1, 3)
UNDER_RADIUS = (1.5, 4.5)
FENCE_PROB = 0.07
FENCE_BEHIND = (1.5, 3.5)
FENCE_LATERAL = 2.5
PINE = ("slash_pine", (23.0, 27.5), 6.0)
PINE_TREE_RANGE = (60.0, 450.0)
PINE_PROB = 0.3
PINE_BEHIND = (3.5, 9.0)
PINE_MAX_NEIGHBOURS = 14        # voisins à PINE_NEIGHBOUR_RADIUS : au-delà, l'arbre n'est pas en lisière
PINE_NEIGHBOUR_RADIUS = 12.0
RING_RANGE = (820.0, 1350.0)    # m de l'axe
RING_SPACING = 35.0
RING_MASS = (0.42, 0.95)        # seuil du bruit (au-dessus : peuplé)
RING = [("slash_pine", 0.45, (22.0, 28.0), 8.0), ("laurel_oak", 0.55, (12.0, 17.0), 14.0)]
RING_CELL = 100.0               # m : maille du relevé d'altitude


def pick(rng, table):
    """Espèce tirée selon les poids : (espèce, hauteur, rMaxM)."""
    x, acc = rng.random() * sum(t[1] for t in table), 0.0
    for species, weight, height, r_max in table:
        acc += weight
        if x <= acc:
            return species, rng.uniform(*height), r_max
    species, _, height, r_max = table[-1]
    return species, rng.uniform(*height), r_max


def hash01(ix, iz, seed):
    """Bruit entier -> [0, 1), indépendant de l'ordre d'appel."""
    h = (ix * 374761393 + iz * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFFFF) / float(0x1000000)


def value_noise(x, z, scale, seed):
    gx, gz = x / scale, z / scale
    ix, iz = math.floor(gx), math.floor(gz)
    fx, fz = gx - ix, gz - iz
    ux, uz = fx * fx * (3 - 2 * fx), fz * fz * (3 - 2 * fz)
    a, b = hash01(ix, iz, seed), hash01(ix + 1, iz, seed)
    c, d = hash01(ix, iz + 1, seed), hash01(ix + 1, iz + 1, seed)
    return a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz


class Neighbours:
    """Grille de points (x, z Godot) : voisins dans un rayon."""

    def __init__(self, points, cell):
        self.cell, self.grid = cell, {}
        for x, z in points:
            self.grid.setdefault((math.floor(x / cell), math.floor(z / cell)), []).append((x, z))

    def count(self, x, z, radius):
        kx, kz, reach = math.floor(x / self.cell), math.floor(z / self.cell), int(math.ceil(radius / self.cell))
        total = 0
        for dx in range(-reach, reach + 1):
            for dz in range(-reach, reach + 1):
                total += sum(1 for ox, oz in self.grid.get((kx + dx, kz + dz), ()) if (ox - x) ** 2 + (oz - z) ** 2 < radius * radius)
        return total


def godot_dist_to_axis(axis, x, z):
    """(distance à l'axe, station, pied de l'axe ISO) d'un point Godot (x, z)."""
    station, foot, dist = axis.nearest(np.array([-z, -x]))
    return dist, station, foot


class Planner:
    def __init__(self, axis, ground, obstacles, trees, others, clearance):
        self.axis, self.clearance = axis, clearance
        self.ctx = pd.Context(axis, ground, obstacles, [(t["x"], t["z"]) for t in trees] + list(others))
        self.out = []

    def place(self, rng, species, height, r_max, x, z, gap=GAP):
        """Ajoute la plante en (x, z) Godot si elle passe tous les rejets."""
        iso = np.array([-z, -x])
        dist, _, _ = godot_dist_to_axis(self.axis, x, z)
        if dist < self.clearance + r_max + CLEARANCE_MARGIN:
            return False
        found = self.ctx.valid(species, iso, gap)
        if found is None:
            return False
        _, _, ground_y = found
        self.ctx._add_grid(x, z)
        self.out.append({"species": species, "variant": rng.randrange(3), "x": round(x, 2), "y": round(float(ground_y), 2), "z": round(z, 2),
                         "yawDeg": round(rng.uniform(0, 360), 1), "heightM": round(height, 2), "rMaxM": r_max})
        return True


def around_trees(planner, rng, trees):
    placed = 0
    for tree in trees:
        dist, _, _ = godot_dist_to_axis(planner.axis, tree["x"], tree["z"])
        if not (UNDER_TREE_RANGE[0] <= dist <= UNDER_TREE_RANGE[1]) or rng.random() > UNDER_TREE_PROB:
            continue
        for _ in range(rng.randint(*UNDER_EACH)):
            angle, radius = rng.uniform(0, 2 * math.pi), rng.uniform(*UNDER_RADIUS)
            species, height, r_max = pick(rng, UNDER)
            placed += planner.place(rng, species, height, r_max, tree["x"] + radius * math.cos(angle), tree["z"] + radius * math.sin(angle))
    return placed


def along_fences(planner, rng, posts):
    placed = 0
    for post in posts:
        if rng.random() > FENCE_PROB:
            continue
        dist, _, foot = godot_dist_to_axis(planner.axis, post[0], post[1])
        away = np.array([post[0], post[1]]) - np.array([-foot[1], -foot[0]])
        norm = np.linalg.norm(away)
        if norm < 1e-6:
            continue
        away /= norm
        side = np.array([-away[1], away[0]])
        for _ in range(rng.randint(1, 2)):
            at = np.array(post) + away * rng.uniform(*FENCE_BEHIND) + side * rng.uniform(-FENCE_LATERAL, FENCE_LATERAL)
            species, height, r_max = pick(rng, UNDER)
            placed += planner.place(rng, species, height, r_max, float(at[0]), float(at[1]))
    return placed


def pines(planner, rng, trees, neighbours):
    placed = 0
    species, height_range, r_max = PINE
    for tree in trees:
        dist, _, foot = godot_dist_to_axis(planner.axis, tree["x"], tree["z"])
        if not (PINE_TREE_RANGE[0] <= dist <= PINE_TREE_RANGE[1]) or rng.random() > PINE_PROB:
            continue
        if neighbours.count(tree["x"], tree["z"], PINE_NEIGHBOUR_RADIUS) > PINE_MAX_NEIGHBOURS:
            continue
        away = np.array([tree["x"], tree["z"]]) - np.array([-foot[1], -foot[0]])
        away /= max(np.linalg.norm(away), 1e-6)
        side = np.array([-away[1], away[0]])
        at = np.array([tree["x"], tree["z"]]) + away * rng.uniform(*PINE_BEHIND) + side * rng.uniform(-3.0, 3.0)
        placed += planner.place(rng, species, rng.uniform(*height_range), r_max, float(at[0]), float(at[1]), gap=4.0)
    return placed


def ring(axis, trees, rng, existing):
    """Anneau lointain : maille décalée, masses de bruit, altitude du sol voisin des arbres existants."""
    cells = {}
    for t in trees:
        cells.setdefault((math.floor(t["x"] / RING_CELL), math.floor(t["z"] / RING_CELL)), []).append(t["y"])
    mean = {k: sum(v) / len(v) for k, v in cells.items()}

    def altitude(x, z):
        kx, kz = math.floor(x / RING_CELL), math.floor(z / RING_CELL)
        for reach in range(0, 12):
            found = [mean[(kx + dx, kz + dz)] for dx in range(-reach, reach + 1) for dz in range(-reach, reach + 1)
                     if max(abs(dx), abs(dz)) == reach and (kx + dx, kz + dz) in mean]
            if found:
                return sum(found) / len(found)
        return -1.4

    near = Neighbours([(t["x"], t["z"]) for t in trees], 40.0)
    xs, zs = [t["x"] for t in trees], [t["z"] for t in trees]
    lo_x, hi_x = min(xs) - RING_RANGE[1], max(xs) + RING_RANGE[1]
    lo_z, hi_z = min(zs) - RING_RANGE[1], max(zs) + RING_RANGE[1]
    out = []
    ix = 0
    x = lo_x
    while x < hi_x:
        z = lo_z
        while z < hi_z:
            px, pz = x + rng.uniform(-0.4, 0.4) * RING_SPACING, z + rng.uniform(-0.4, 0.4) * RING_SPACING
            dist, _, _ = godot_dist_to_axis(axis, px, pz)
            mass = value_noise(px, pz, 160.0, SEED) * 0.65 + value_noise(px, pz, 45.0, SEED + 1) * 0.35
            if RING_RANGE[0] <= dist <= RING_RANGE[1] and RING_MASS[0] <= mass <= RING_MASS[1] and near.count(px, pz, 35.0) == 0:
                species, height, r_max = pick(rng, RING)
                out.append({"species": species, "variant": rng.randrange(3), "x": round(px, 2), "y": round(altitude(px, pz), 2), "z": round(pz, 2),
                            "yawDeg": round(rng.uniform(0, 360), 1), "heightM": round(height, 2), "rMaxM": r_max})
            z += RING_SPACING
        x += RING_SPACING
    return out


def line(tree):
    return ('    {"species": "%s", "variant": %d, "x": %s, "y": %s, "z": %s, "yawDeg": %s, "heightM": %s, "rMaxM": %s%s}' %
            (tree["species"], tree["variant"], tree["x"], tree["y"], tree["z"], tree["yawDeg"], tree["heightM"], tree["rMaxM"], MARKER))


def read_json(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def main():
    from road_projection import RoadFrames
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", required=True)
    ap.add_argument("--frames")
    args = ap.parse_args()
    stage = args.stage if os.path.isabs(args.stage) else os.path.join(ROOT, args.stage)
    stage_id = os.path.basename(stage.rstrip("/\\"))
    frames_path = args.frames or os.path.join(ROOT, "artifacts", "road-uv", stage_id, "road_frames.json")
    if not os.path.isfile(frames_path):
        sys.exit("Repères absents : %s" % frames_path)
    path = os.path.join(stage, "vegetation.json")
    with open(path, "rb") as handle:
        text = handle.read().decode("utf-8")
    eol = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(eol)
    first = next(i for i, l in enumerate(lines) if l.strip() == '"trees": [')
    close = next(i for i in range(len(lines) - 1, first, -1) if lines[i].strip() == "]")
    kept = [l.rstrip(",") for l in lines[first + 1:close] if MARKER not in l]
    trees = [json.loads(l) for l in kept]
    data = json.loads(text)
    clearance = float(data.get("clearanceM", read_json(os.path.join(stage, "stage.json"))["rubber"]["halfWidthMeters"]))

    frames = RoadFrames.load(frames_path)
    axis = pd.Axis(frames)
    hard = {m["name"] for m in read_json(os.path.join(stage, "road_materials.json"))["materials"] if m["kind"] in ("road", "kerb")}
    ground = pd.load_ground(stage, frames, hard)
    obstacles = pd.Obstacles(read_json(os.path.join(stage, "obstacles.json")))

    # Clôtures : seulement les objets de `trackside.json` du circuit ; leurs positions et celles de l'habillage restent à 1,2 m.
    objects = read_json(os.path.join(stage, "trackside.json"))["instances"] if os.path.isfile(os.path.join(stage, "trackside.json")) else []
    dressing = read_json(os.path.join(stage, "dressing.json"))["instances"] if os.path.isfile(os.path.join(stage, "dressing.json")) else []
    others = [(i["x"], i["z"]) for i in objects + dressing]
    posts = sorted((i["x"], i["z"]) for i in objects if i["asset"] == "fence_post")

    planner = Planner(axis, ground, obstacles, trees, others, clearance)
    rng = random.Random(SEED)
    counts = {"sous-bois": around_trees(planner, rng, trees), "clôtures": along_fences(planner, rng, posts)}
    counts["lisière"] = pines(planner, rng, trees, Neighbours([(t["x"], t["z"]) for t in trees], 20.0))
    far = ring(axis, trees, rng, others)
    added = planner.out + far
    body = kept + [line(tree) for tree in added]
    new = lines[:first + 1] + [l + "," for l in body[:-1]] + [body[-1]] + lines[close:]
    with open(path, "wb") as handle:
        handle.write(eol.join(new).encode("utf-8"))
    per_species = {}
    for tree in added:
        per_species[tree["species"]] = per_species.get(tree["species"], 0) + 1
    print("sous-bois %s : %d ajoutés (%s ; anneau %d), %d arbres d'origine inchangés ; essences %s" %
          (stage_id, len(added), ", ".join("%s %d" % kv for kv in counts.items()), len(far), len(trees), json.dumps(per_species, sort_keys=True)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
