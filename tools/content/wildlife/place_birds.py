"""Perchoirs d'un circuit : écrit content/stages/<id>/wildlife.json (contrat-donnees.md).

python -I tools/content/wildlife/place_birds.py --stage sebring --recipe tools/content/wildlife/recipes/sebring.json

Lit route.json, terrain.bin, obstacles.json et vegetation.json (repère physique ISO 8855 sauf vegetation.json, repère Godot :
(x, y, z) -> (-z, -x, y)). Générique à tout circuit : la recette fixe graine, espèces, effectifs et distances.
Sortie déterministe : deux lancements, mêmes octets.
"""
import argparse
import json
import math
import random
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
STAGES = ROOT / "content" / "stages"
MATERIALS = ["asphalt", "curb", "grass", "gravel", "sand", "snow", "ice", "dirt"]
CELL = 10.0
INDEX_CELL = 8.0
CONTACT_TOLERANCE = 0.02
ROAD_MATERIALS = (0, 1)  # asphalte et vibreur : jamais sous un oiseau ni à moins de ROAD_CLEARANCE
ROAD_CLEARANCE = 1.5
MAX_Z_GAP = 8.0  # écart vertical toléré entre le sol retenu et l'axe voisin (exclut ponts et talus)
ATTEMPTS = 400


def load_route(stage):
    frames = json.loads((stage / "route.json").read_text(encoding="utf-8"))["frames"]
    xy = np.array([[f["center"]["x"], f["center"]["y"]] for f in frames], dtype=np.float64)
    z = np.array([f["center"]["z"] for f in frames], dtype=np.float64)
    station = np.array([f["station"] for f in frames], dtype=np.float64)
    fwd = np.array([[f["forward"]["x"], f["forward"]["y"]] for f in frames], dtype=np.float64)
    return station, xy, z, fwd


class Axis:
    """Distance et projection sur la polyligne de l'axe."""

    def __init__(self, station, xy, z, fwd):
        self.station, self.xy, self.z, self.fwd = station, xy, z, fwd
        a, b = xy[:-1], xy[1:]
        if np.linalg.norm(xy[-1] - xy[0]) < 20.0:  # circuit fermé
            a, b = np.vstack([a, xy[-1:]]), np.vstack([b, xy[:1]])
        self.a, self.d = a, b - a
        self.len2 = np.maximum((self.d ** 2).sum(axis=1), 1e-12)
        self.length = float(station[-1])

    def distance(self, p):
        t = np.clip(((p - self.a) * self.d).sum(axis=1) / self.len2, 0.0, 1.0)
        return float(np.linalg.norm(self.a + self.d * t[:, None] - p, axis=1).min())

    def nearest_frame(self, p):
        return int(np.argmin(((self.xy - p) ** 2).sum(axis=1)))

    def point(self, station, offset):
        """Point à `offset` mètres à droite (négatif : gauche) de l'axe à l'abscisse `station`."""
        s = station % self.length
        i = int(np.clip(np.searchsorted(self.station, s), 0, len(self.station) - 1))
        f = self.fwd[i]
        right = np.array([f[1], -f[0]])
        return self.xy[i] + right * offset


class Terrain:
    """Triangles de terrain à moins de `reach` mètres de l'axe, avec matériau ; relevé du sol sous un point."""

    def __init__(self, path, axis, reach):
        data = path.read_bytes()
        if data[0] != 4 or struct.unpack_from("<I", data, 1)[0] != 0x31545352:
            raise ValueError("terrain.bin : en-tête RST1 attendu")
        vc, fc = struct.unpack_from("<ii", data, 5)
        v = np.frombuffer(data, dtype="<f4", count=vc * 6, offset=13).reshape(vc, 6)[:, :3].astype(np.float64)
        faces = np.frombuffer(data, dtype=np.dtype([("i", "<i4", 3), ("m", "u1")]), count=fc, offset=13 + 24 * vc)
        tris = v[faces["i"]]
        mat = faces["m"].astype(np.int64)
        hi = tris[:, :, :2].max(axis=1)
        lo = tris[:, :, :2].min(axis=1)
        origin = axis.xy.min(axis=0) - reach - CELL
        size = np.ceil((axis.xy.max(axis=0) + reach + CELL - origin) / CELL).astype(int) + 1
        grid = np.zeros(size, dtype=np.int64)
        span = int(math.ceil(reach / CELL))
        cells = np.floor((axis.xy - origin) / CELL).astype(int)
        for dx in range(-span, span + 1):
            for dy in range(-span, span + 1):
                c = cells + [dx, dy]
                ok = (c >= 0).all(axis=1) & (c[:, 0] < size[0]) & (c[:, 1] < size[1])
                grid[c[ok, 0], c[ok, 1]] = 1
        pre = np.zeros((size[0] + 1, size[1] + 1), dtype=np.int64)
        pre[1:, 1:] = grid.cumsum(axis=0).cumsum(axis=1)
        c0 = np.clip(np.floor((lo - origin) / CELL).astype(int), 0, size - 1)
        c1 = np.clip(np.floor((hi - origin) / CELL).astype(int), 0, size - 1)
        inside = ((hi >= origin) & (lo <= origin + size * CELL)).all(axis=1)
        count = (pre[c1[:, 0] + 1, c1[:, 1] + 1] - pre[c0[:, 0], c1[:, 1] + 1]
                 - pre[c1[:, 0] + 1, c0[:, 1]] + pre[c0[:, 0], c0[:, 1]])
        keep = inside & (count > 0)
        self.tris, self.mat, self.lo, self.hi = tris[keep], mat[keep], lo[keep], hi[keep]
        a, b, c = self.tris[:, 0], self.tris[:, 1], self.tris[:, 2]
        n = np.cross(b - a, c - a)
        norm = np.maximum(np.linalg.norm(n, axis=1), 1e-12)
        self.slope = np.degrees(np.arccos(np.clip(np.abs(n[:, 2]) / norm, 0, 1)))
        self.axis = axis
        self._index()

    def _index(self):
        """Index par mailles de INDEX_CELL mètres : triangles de 4x4 mailles au plus ; les plus grands restent à part."""
        self.o = self.lo.min(axis=0)
        c0 = np.floor((self.lo - self.o) / INDEX_CELL).astype(np.int64)
        c1 = np.floor((self.hi - self.o) / INDEX_CELL).astype(np.int64)
        self.stride = int(c1[:, 1].max()) + 2
        wide = ((c1 - c0) >= 4).any(axis=1)
        self.big = np.nonzero(wide)[0]
        keys, ids = [], []
        for dx in range(4):
            for dy in range(4):
                ok = ~wide & (c0[:, 0] + dx <= c1[:, 0]) & (c0[:, 1] + dy <= c1[:, 1])
                idx = np.nonzero(ok)[0]
                keys.append((c0[idx, 0] + dx) * self.stride + c0[idx, 1] + dy)
                ids.append(idx)
        keys, ids = np.concatenate(keys), np.concatenate(ids)
        order = np.argsort(keys, kind="stable")
        self.keys, self.ids = keys[order], ids[order]

    def candidates(self, x, y):
        cx, cy = int(math.floor((x - self.o[0]) / INDEX_CELL)), int(math.floor((y - self.o[1]) / INDEX_CELL))
        if cx < 0 or cy < 0:
            return self.big
        key = cx * self.stride + cy
        a, b = np.searchsorted(self.keys, [key, key + 1])
        return np.concatenate([self.ids[a:b], self.big])

    def sample(self, p, z_ref=None):
        """(z, matériau, pente en degrés) du triangle sous p le plus proche de z_ref, ou None."""
        x, y = float(p[0]), float(p[1])
        cand = self.candidates(x, y)
        near = cand[(self.lo[cand, 0] <= x) & (self.hi[cand, 0] >= x) & (self.lo[cand, 1] <= y) & (self.hi[cand, 1] >= y)]
        if len(near) == 0:
            return None
        t = self.tris[near]
        a, b, c = t[:, 0], t[:, 1], t[:, 2]
        d = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1])
        d = np.where(np.abs(d) < 1e-12, 1e-12, d)
        w0 = ((b[:, 1] - c[:, 1]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (y - c[:, 1])) / d
        w1 = ((c[:, 1] - a[:, 1]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (y - c[:, 1])) / d
        w2 = 1.0 - w0 - w1
        eps = -1e-9
        hit = (w0 >= eps) & (w1 >= eps) & (w2 >= eps)
        if not hit.any():
            return None
        idx = near[hit]
        zs = w0[hit] * a[hit, 2] + w1[hit] * b[hit, 2] + w2[hit] * c[hit, 2]
        if z_ref is None:
            z_ref = float(self.axis.z[self.axis.nearest_frame(np.array([x, y]))])
        k = int(np.argmin(np.abs(zs - z_ref)))
        if abs(zs[k] - z_ref) > MAX_Z_GAP:
            return None
        return float(zs[k]), int(self.mat[idx[k]]), float(self.slope[idx[k]])


class Obstacles:
    """Emprise au sol des boîtes (axes right et front, demi-étendue large : la plus grande de Y et Z pour front)."""

    def __init__(self, path):
        boxes = json.loads(path.read_text(encoding="utf-8")) if path.exists() else []
        n = len(boxes)
        self.c = np.zeros((n, 2))
        self.r = np.zeros((n, 2))
        self.f = np.zeros((n, 2))
        self.hr = np.zeros(n)
        self.hf = np.zeros(n)
        for i, b in enumerate(boxes):
            self.c[i] = (b["center"]["x"], b["center"]["y"])
            r = np.array([b["right"]["x"], b["right"]["y"]])
            f = np.array([b["front"]["x"], b["front"]["y"]])
            self.r[i] = r / max(np.linalg.norm(r), 1e-9) if np.linalg.norm(r) > 1e-9 else (1.0, 0.0)
            self.f[i] = f / max(np.linalg.norm(f), 1e-9) if np.linalg.norm(f) > 1e-9 else (0.0, 1.0)
            h = b["halfSize"]
            self.hr[i] = h["x"]
            self.hf[i] = max(h["y"], h["z"])
        self.reach = self.hr + self.hf

    def hits(self, p, margin):
        if len(self.c) == 0:
            return False
        rel = p - self.c
        near = (np.abs(rel) <= (self.reach + margin)[:, None]).all(axis=1)
        if not near.any():
            return False
        rel = rel[near]
        lr = np.abs((rel * self.r[near]).sum(axis=1))
        lf = np.abs((rel * self.f[near]).sum(axis=1))
        return bool(((lr <= self.hr[near] + margin) & (lf <= self.hf[near] + margin)).any())


class Placer:
    def __init__(self, stage, recipe):
        self.stage, self.recipe = stage, recipe
        self.rng = random.Random(recipe["seed"])
        self.axis = Axis(*load_route(stage))
        self.dmin, self.dmax = recipe.get("distanceM", [8.0, 30.0])
        self.near_m = recipe.get("nearM", 20.0)
        self.max_slope = recipe.get("maxSlopeDeg", 20.0)
        self.allowed = set(MATERIALS.index(m) for m in recipe.get("groundMaterials", ["grass"]))
        self.margin = recipe.get("obstacleMarginM", 0.5)
        self.min_spacing = recipe.get("minSpacingM", 0.3)
        self.terrain = Terrain(stage / "terrain.bin", self.axis, self.dmax + 20.0)
        self.obstacles = Obstacles(stage / "obstacles.json")
        self.all_spots = []  # (x, y, z) de tous les points déjà retenus

    # ---- points au sol

    def ground_spot(self, p):
        """Point au sol valide en p (x, y arrondis au mm) ou None."""
        p = np.round(np.asarray(p, dtype=np.float64), 3)
        dist = self.axis.distance(p)
        if not self.dmin <= dist <= self.dmax:
            return None
        s = self.terrain.sample(p)
        if s is None or s[1] not in self.allowed or s[2] > self.max_slope:
            return None
        for k in range(8):  # ni chaussée ni voie des stands à ROAD_CLEARANCE
            a = k * math.pi / 4
            q = self.terrain.sample(p + ROAD_CLEARANCE * np.array([math.cos(a), math.sin(a)]), s[0])
            if q is not None and q[1] in ROAD_MATERIALS:
                return None
        if self.obstacles.hits(p, self.margin):
            return None
        return float(p[0]), float(p[1]), round(s[0], 3)

    def spaced(self, spot, taken):
        pts = np.array(self.all_spots + taken)
        if len(pts) == 0:
            return True
        return bool((np.linalg.norm(pts - np.array(spot), axis=1) >= self.min_spacing).all())

    def ground_cluster(self, center, n, spread):
        return self.ground_cluster_with(center, n, spread, [])

    def ground_cluster_with(self, center, n, spread, others):
        if self.ground_spot(center) is None:
            return None
        taken = list(others)
        for _ in range(n * 40):
            r, a = spread * math.sqrt(self.rng.random()), self.rng.uniform(0, 2 * math.pi)
            spot = self.ground_spot(center + r * np.array([math.cos(a), math.sin(a)]))
            if spot is None or not self.spaced(spot, taken):
                continue
            taken.append(spot)
            if len(taken) == len(others) + n:
                return taken[len(others):]
        return None

    def station_center(self, station, near, spread):
        for k in range(ATTEMPTS):
            if near:
                off = self.rng.uniform(self.dmin + spread, self.near_m - 1.0)
            else:
                off = self.rng.uniform(self.near_m + 1.0, self.dmax - spread)
            side = self.rng.choice([-1.0, 1.0])
            wander = 60.0 + k  # l'abscisse s'écarte de la cible si le secteur n'offre rien
            st = station + self.rng.uniform(-wander, wander)
            yield self.axis.point(st, side * off), st

    def spots_json(self, spots, yaws):
        return {"spots": [{"x": x, "y": y, "z": z, "yaw": yaw} for (x, y, z), yaw in zip(spots, yaws)]}

    def yaws(self, n):
        return [round(self.rng.uniform(-math.pi, math.pi), 3) for _ in range(n)]

    def place_ground(self, entry, index, station, near, with_alt):
        n = self.rng.randint(entry["min"], entry["max"])
        spread = entry.get("spreadM", 3.0)
        for center, st in self.station_center(station, near, spread):
            home = self.ground_cluster(center, n, spread)
            if home is None:
                continue
            alt = None
            if with_alt:
                alt = self.alternate(center, st, n, spread, home, near)
                if alt is None:
                    continue
            group = {"id": f"{entry['species']}_{index:02d}", "species": entry["species"], "home": self.spots_json(home, self.yaws(n))}
            self.all_spots += home
            if alt:
                group["alternate"] = self.spots_json(alt, self.yaws(n))
                self.all_spots += alt
            return group, home
        raise SystemExit(f"{entry['species']} : aucun emplacement trouvé (groupe {index})")

    def alternate(self, center, station, n, spread, home, near):
        lo, hi = self.recipe.get("alternateM", [40.0, 120.0])
        for _ in range(ATTEMPTS):
            side = self.rng.choice([-1.0, 1.0])
            off = self.rng.uniform(self.dmin + spread, self.dmax - spread)
            st = station + self.rng.choice([-1.0, 1.0]) * self.rng.uniform(lo, hi)
            c = self.axis.point(st, side * off)
            gap = float(np.linalg.norm(c - np.array(center)))
            if not lo <= gap <= hi + 30.0:
                continue
            alt = self.ground_cluster_with(c, n, spread, home)
            if alt is not None:
                return alt
        return None

    # ---- perchoirs (cimes d'arbres)

    def trees(self, entry):
        data = json.loads((self.stage / "vegetation.json").read_text(encoding="utf-8"))["trees"]
        species = set(entry.get("treeSpecies", []))
        out = []
        for t in data:
            if species and t["species"] not in species or t["heightM"] < entry.get("minTreeHeightM", 6.0):
                continue
            p = np.array([-t["z"], -t["x"]])
            d = self.axis.distance(p)
            if self.dmin <= d <= entry.get("treeMaxDistM", 40.0):
                out.append((p, t["y"] + 0.95 * t["heightM"], d))
        return out

    def place_perch(self, entry, index, station, trees, used, near):
        n = self.rng.randint(entry["min"], entry["max"])
        radius = entry.get("crownRadiusM", 1.2)
        trees = [t if (t[2] < self.near_m) == near else None for t in trees]  # le groupe proche prend un arbre à moins de nearM
        order = sorted((i for i, t in enumerate(trees) if t is not None), key=lambda i: abs(self.axis.station[self.axis.nearest_frame(trees[i][0])] - station))
        for i in order[:40]:
            if i in used:
                continue
            p, top, _ = trees[i]
            taken = []
            for _ in range(n * 80):
                r, a = radius * math.sqrt(self.rng.random()), self.rng.uniform(0, 2 * math.pi)
                spot = (round(float(p[0]) + r * math.cos(a), 3), round(float(p[1]) + r * math.sin(a), 3),
                        round(top - self.rng.uniform(0.0, 1.2), 3))
                if self.spaced(spot, taken):
                    taken.append(spot)
                    if len(taken) == n:
                        break
            if len(taken) < n:
                continue
            used.add(i)
            self.all_spots += taken
            return {"id": f"{entry['species']}_{index:02d}", "species": entry["species"], "home": self.spots_json(taken, self.yaws(n))}, taken
        raise SystemExit(f"{entry['species']} : aucun arbre perchoir libre (groupe {index})")

    # ---- survols

    def place_soar(self, entry, station):
        lo, hi = entry.get("offsetM", [25.0, 40.0])
        for _ in range(ATTEMPTS):
            side = self.rng.choice([-1.0, 1.0])
            p = np.round(self.axis.point(station + self.rng.uniform(-80, 80), side * self.rng.uniform(lo, hi)), 3)
            s = self.terrain.sample(p)
            if s is None:
                continue
            return {"species": entry["species"], "x": float(p[0]), "y": float(p[1]), "z": round(s[0], 3),
                    "radiusMeters": entry.get("radiusMeters", 150.0), "count": entry["count"]}
        raise SystemExit(f"{entry['species']} : aucun point de survol")

    # ---- ensemble

    def run(self):
        rec = self.recipe
        jobs = []  # (genre, entrée, numéro dans l'espèce)
        for kind in ("ground", "perch"):
            for entry in rec.get(kind, []):
                for i in range(entry["groups"]):
                    jobs.append((kind, entry, i + 1))
        n = len(jobs)
        stations = [self.axis.length * (i + self.rng.uniform(0.2, 0.8)) / n for i in range(n)]
        self.rng.shuffle(stations)
        near_flags = [i < round(rec.get("nearFraction", 0.75) * n) for i in range(n)]
        self.rng.shuffle(near_flags)
        ground_jobs = [i for i, j in enumerate(jobs) if j[0] == "ground"]
        alt_flags = {i: k % 2 == 0 for k, i in enumerate(ground_jobs)}  # une moitié des groupes au sol
        trees = {id(e): self.trees(e) for e in rec.get("perch", [])}
        used = set()
        groups = []
        for i, (kind, entry, num) in enumerate(jobs):
            if kind == "ground":
                group, _ = self.place_ground(entry, num, stations[i], near_flags[i], alt_flags[i])
            else:
                group, _ = self.place_perch(entry, num, stations[i], trees[id(entry)], used, near_flags[i])
            groups.append(group)
        soar = []
        for entry in rec.get("soar", []):
            for _ in range(entry["entries"]):
                soar.append(self.place_soar(entry, self.rng.uniform(0, self.axis.length)))
        return {"schemaVersion": 1, "seed": rec["seed"], "groups": groups, "soar": soar}


def dump(doc):
    lines = ["{", f'"schemaVersion":{doc["schemaVersion"]},', f'"seed":{doc["seed"]},', '"groups":[']
    lines += [json.dumps(g, separators=(",", ":")) + ("," if i < len(doc["groups"]) - 1 else "") for i, g in enumerate(doc["groups"])]
    lines += ["],", '"soar":[']
    lines += [json.dumps(s, separators=(",", ":")) + ("," if i < len(doc["soar"]) - 1 else "") for i, s in enumerate(doc["soar"])]
    lines += ["]", "}"]
    return ("\n".join(lines) + "\n").encode("utf-8")


def generate(stage, recipe):
    return dump(Placer(stage, recipe).run())


def check(stage, recipe, doc):
    """Contrôles de sortie : contact au sol à 2 cm, hors obstacles, jamais sur la chaussée, espacement."""
    placer = Placer(stage, recipe)
    bad = []
    spots = []
    for g in doc["groups"]:
        perch = any(e["species"] == g["species"] for e in recipe.get("perch", []))
        for part in ("home", "alternate"):
            for s in g.get(part, {}).get("spots", []):
                spots.append((s["x"], s["y"], s["z"]))
                if perch:
                    continue
                p = np.array([s["x"], s["y"]])
                t = placer.terrain.sample(p, s["z"])
                if t is None or abs(t[0] - s["z"]) > CONTACT_TOLERANCE:
                    bad.append(f"{g['id']} : pas de contact au sol en ({s['x']}, {s['y']})")
                elif t[1] in ROAD_MATERIALS or t[1] not in placer.allowed:
                    bad.append(f"{g['id']} : matériau {MATERIALS[t[1]]} en ({s['x']}, {s['y']})")
                elif placer.obstacles.hits(p, 0.0):
                    bad.append(f"{g['id']} : dans un obstacle en ({s['x']}, {s['y']})")
    pts = np.array(spots)
    for i in range(len(pts)):
        d = np.linalg.norm(pts[i + 1:] - pts[i], axis=1)
        if len(d) and d.min() < placer.min_spacing - 1e-9:
            bad.append(f"espacement {d.min():.3f} m en ({pts[i][0]}, {pts[i][1]})")
    return bad


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True, help="identifiant (content/stages/<id>) ou chemin du dossier")
    parser.add_argument("--recipe", required=True, type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    stage = Path(args.stage)
    if not (stage.is_dir() and (stage / "route.json").exists()):
        stage = STAGES / args.stage
    recipe = json.loads(args.recipe.read_text(encoding="utf-8"))
    data = generate(stage, recipe)
    problems = check(stage, recipe, json.loads(data))
    if problems:
        sys.exit("\n".join(problems[:20]))
    out = args.out or stage / "wildlife.json"
    out.write_bytes(data)
    doc = json.loads(data)
    birds = sum(len(g["home"]["spots"]) for g in doc["groups"]) + sum(s["count"] for s in doc["soar"])
    print(f"{out} : {len(doc['groups'])} groupes, {birds} oiseaux, {len(doc['soar'])} survols")


if __name__ == "__main__":
    main()
