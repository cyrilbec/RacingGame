"""Ligne mur/sol : bandes de saleté au pied des murs (`wallfoot`) et bas de mur sali (`wallbase`) de wallfoot.json.

python -I tools/content/trackside/build_wall_foot.py --stage content/stages/sebring

Contrat : docs/plans/archives/94-pied-de-mur/contrat-geometrie.md et contrat-format.md. Réglages : dressing/<id>_wallfoot.json
(`walls` regex de matériaux de mur, `ground` regex optionnelle de ceux qui portent aussi du sol plat, `lowTolerance` m optionnel (15 cm par défaut), `reachMeters`, `widthMeters` [min, max], `opacity`, `tone`, `seed`). Déterministe.
Écrit `ribbons` et, si le réglage a une clé `objects`, `instances` (semis de petits objets wf_* au pied : contrat-objets.md) ;
sans `objects`, la clé `instances` d'un wallfoot.json existant est conservée.
"""
import argparse
import json
import math
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools" / "content"))

STEP = 0.5                      # m, pas des stations
HEIGHTS = (0.02, 0.10, 0.20, 0.35)
BACKOFF = 0.006                 # m, retrait des lignes de mur
GROUND_LIFT = 0.004
GROUND_PROBE = 0.05
MAX_IMPACTS = 3
IMPACT_GAP = 1.0
LOW_TOLERANCE = 0.15
WALL_NZ = 0.8
HEIGHT_MATCH = 1.0
CHAIN_GAP = 1.2
SIMPLIFY = 0.02
MAX_SEGMENT = 3.0
MIN_LENGTH = 1.5
PIECE_LENGTH = 25.0
NOISE_PERIOD = 4.0
OBJECT_NOISE_PERIOD = 6.0
OBJECT_THRESHOLD = 0.45
OBJECT_GAP = (0.08, 0.20)       # m, écart au mur côté route
OBJECT_YAW = 15.0               # degrés, lacet le long du mur
OBJECT_SCALE = (0.7, 1.3)
MAX_INSTANCES = 8000


def resample_axis(centres, step=STEP):
    """Axe rééchantillonné tous les `step` m : (points (M,3), tangentes (M,2), abscisses (M))."""
    centres = np.asarray(centres, dtype=np.float64)
    seg = np.hypot(*np.diff(centres[:, :2], axis=0).T)
    cum = np.concatenate([[0.0], np.cumsum(seg)])
    s = np.arange(0.0, cum[-1] + 1e-9, step)
    points = np.stack([np.interp(s, cum, centres[:, k]) for k in range(3)], axis=1)
    tangent = np.gradient(points[:, :2], axis=0)
    tangent /= np.maximum(np.hypot(*tangent.T), 1e-12)[:, None]
    return points, tangent, s


def smooth_noise(s, seed, period=NOISE_PERIOD):
    """Bruit lisse dans [0, 1], période `period` m."""
    def value(k):
        h = (k.astype(np.int64) * 73856093) ^ (int(seed) * 19349663)
        h = (h * 2654435761) % (1 << 32)
        h = ((h ^ (h >> 15)) * 2246822519) % (1 << 32)
        return (h % 1000003) / 1000003.0
    x = np.asarray(s, dtype=np.float64) / period
    k = np.floor(x)
    f = x - k
    f = f * f * (3 - 2 * f)
    return value(k) * (1 - f) + value(k + 1) * f


class TriangleCells:
    """Triangles par cellule : candidats à moins de `reach` d'une cellule, mis en cache."""
    def __init__(self, tris, reach, cell=25.0):
        self.tris, self.reach, self.cell = tris, reach, cell
        self.low = tris[:, :, :2].min(axis=1) if len(tris) else np.empty((0, 2))
        self.high = tris[:, :, :2].max(axis=1) if len(tris) else np.empty((0, 2))
        self.cache = {}

    def near(self, point):
        key = (int(np.floor(point[0] / self.cell)), int(np.floor(point[1] / self.cell)))
        if key not in self.cache:
            lo = np.array(key) * self.cell - self.reach
            hi = (np.array(key) + 1) * self.cell + self.reach
            keep = ((self.high >= lo) & (self.low <= hi)).all(axis=1)
            self.cache[key] = self.tris[keep]
        return self.cache[key]


def cut_plane(tris, p, t, n):
    """Coupe des triangles par le plan vertical de normale t passant par p : segments (d1, z1, d2, z2), d le long de n."""
    if not len(tris):
        return np.empty((0, 4))
    s = (tris[:, :, 0] - p[0]) * t[0] + (tris[:, :, 1] - p[1]) * t[1]
    pos = s >= 0
    points, mask = [], []
    for a, b in ((0, 1), (1, 2), (2, 0)):
        differ = pos[:, a] != pos[:, b]
        denom = np.where(differ, s[:, a] - s[:, b], 1.0)
        u = (s[:, a] / denom)[:, None]
        points.append(tris[:, a] + u * (tris[:, b] - tris[:, a]))
        mask.append(differ)
    points, mask = np.stack(points, axis=1), np.stack(mask, axis=1)
    keep = mask.sum(axis=1) == 2
    if not keep.any():
        return np.empty((0, 4))
    points, mask = points[keep], mask[keep]
    order = np.argsort(~mask, axis=1, kind="stable")[:, :2]
    q = np.take_along_axis(points, order[:, :, None], axis=1)
    d = (q[:, :, 0] - p[0]) * n[0] + (q[:, :, 1] - p[1]) * n[1]
    return np.stack([d[:, 0], q[:, 0, 2], d[:, 1], q[:, 1, 2]], axis=1)


def impacts(segments, reach):
    """Groupes de segments par impact : au plus 3, séparés d'au moins 1 m, dmin dans [0, reach]."""
    if not len(segments):
        return []
    dmin = np.minimum(segments[:, 0], segments[:, 2])
    keep = (dmin >= 0.0) & (dmin <= reach)
    segments, dmin = segments[keep], dmin[keep]
    order = np.argsort(dmin, kind="stable")
    segments, dmin = segments[order], dmin[order]
    found, start = [], 0
    while start < len(segments) and len(found) < MAX_IMPACTS:
        end = int(np.searchsorted(dmin, dmin[start] + IMPACT_GAP, side="left"))
        found.append((float(dmin[start]), segments[start:end]))
        start = end
    return found


def reach_distance(segments, z):
    """Plus petit d où le profil atteint la hauteur z, ou None."""
    lo = np.minimum(segments[:, 1], segments[:, 3])
    hi = np.maximum(segments[:, 1], segments[:, 3])
    hit = (lo <= z + 1e-9) & (hi >= z - 1e-9)
    if not hit.any():
        return None
    d1, z1, d2, z2 = segments[hit].T
    flat = np.abs(z2 - z1) < 1e-9
    d = np.where(flat, np.minimum(d1, d2), d1 + (z - z1) / np.where(flat, 1.0, z2 - z1) * (d2 - d1))
    return float(d.min())


def ground_height(surface, point, reference):
    """Hauteur du sol la plus proche de `reference`, à 1 m près, ou None."""
    _, heights = surface.hits(np.asarray(point[:2], dtype=np.float64))
    if not len(heights):
        return None
    best = heights[np.argmin(np.abs(heights - reference))]
    return float(best) if abs(best - reference) <= HEIGHT_MATCH else None


def simplify(points, tolerance=SIMPLIFY, longest=MAX_SEGMENT):
    """Indices conservés (Douglas-Peucker, pas maximal `longest`)."""
    keep = {0, len(points) - 1}
    stack = [(0, len(points) - 1)]
    while stack:
        i, j = stack.pop()
        if j - i < 2:
            continue
        a, b = points[i], points[j]
        ab = b - a
        length = float(np.linalg.norm(ab))
        mid = points[i + 1:j]
        if length > 1e-9:
            deviation = np.linalg.norm(np.cross(mid - a, ab / length), axis=1)
        else:
            deviation = np.linalg.norm(mid - a, axis=1)
        k = int(np.argmax(deviation))
        if length > longest and deviation[k] <= tolerance:
            k = (j - i) // 2 - 1
        elif length <= longest and deviation[k] <= tolerance:
            continue
        keep.add(i + 1 + k)
        stack.append((i, i + 1 + k))
        stack.append((i + 1 + k, j))
    return sorted(keep)


def to_godot(p):
    return [round(float(-p[1]), 3), round(float(p[2]), 3), round(float(-p[0]), 3)]


def station_records(walls, ground, axis, config):
    """Par (côté, rang d'impact) : liste de relevés par station ; stations avec mur à portée."""
    points, tangent, s = axis
    reach = float(config.get("reachMeters", 25.0))
    wmin, wmax = config["widthMeters"]
    width = wmin + (wmax - wmin) * smooth_noise(s, config.get("seed", 0))
    cells = TriangleCells(walls, reach)
    surface = ground
    low_tolerance = float(config.get("lowTolerance", LOW_TOLERANCE))  # réglage `lowTolerance` : pied posé sur un rebord
    records = defaultdict(list)
    near = set()
    for i, (p, t) in enumerate(zip(points, tangent)):
        candidates = cells.near(p)
        left = np.array([-t[1], t[0]])
        for side, n in (("L", left), ("R", -left)):
            groups = impacts(cut_plane(candidates, p, t, n), reach)
            if groups:
                near.add((side, i))
            for rank, (d0, segments) in enumerate(groups):
                probe = p[:2] + n * (d0 - GROUND_PROBE)
                low = float(np.minimum(segments[:, 1], segments[:, 3]).min())
                z0 = ground_height(surface, probe, low)
                if z0 is None or low > z0 + low_tolerance:
                    continue
                base = []
                zb = max(z0, low)  # mur posé légèrement au-dessus du sol : lignes comptées depuis son point bas
                for h in HEIGHTS:
                    d = reach_distance(segments, zb + h)
                    if d is None:
                        break
                    base.append(np.array([p[0] + n[0] * (d - BACKOFF), p[1] + n[1] * (d - BACKOFF), zb + h]))
                if not base:
                    continue
                d_foot = float(np.hypot(*(base[0][:2] - p[:2])))
                foot = []
                for k, offset in enumerate((0.0, width[i] / 2, width[i])):
                    xy = p[:2] + n * (d_foot - offset)
                    z = ground_height(surface, xy, z0)
                    foot.append(np.array([xy[0], xy[1], (z0 if z is None else z) + GROUND_LIFT]))
                records[side, rank].append({"i": i, "t": t, "foot": foot, "base": base, "width": float(width[i])})
    return records, near


def chains(records):
    """Chaînes de stations consécutives (pieds à 1,2 m au plus, sans recul le long de la tangente)."""
    for (side, rank), items in sorted(records.items()):
        current = []
        for item in items:
            if current:
                last = current[-1]
                step = item["foot"][0][:2] - last["foot"][0][:2]
                if item["i"] - last["i"] > 1 or np.hypot(*step) > CHAIN_GAP:
                    yield side, rank, current
                    current = []
                elif float(step @ item["t"]) < 0:
                    continue
            current.append(item)
        if current:
            yield side, rank, current


def pieces(side, chain, config):
    """Rubans d'une chaîne (repère ISO) : simplification, découpe tous les 25 m, ordre des points selon le côté."""
    foot = np.array([r["foot"][0] for r in chain])
    keep = simplify(foot)
    cum = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(foot[keep], axis=0), axis=1))])
    if cum[-1] < MIN_LENGTH:
        return [], []
    spans, start = [], 0
    for j in range(1, len(keep)):
        if cum[j] - cum[start] >= PIECE_LENGTH:
            spans.append((start, j))
            start = j
    if start < len(keep) - 1:
        if spans and cum[-1] - cum[start] < MIN_LENGTH:
            spans[-1] = (spans[-1][0], len(keep) - 1)
        else:
            spans.append((start, len(keep) - 1))
    base_rows = min(len(r["base"]) for r in chain)
    out, used = [], []
    for a, b in spans:
        index = keep[a:b + 1]
        records = [chain[k] for k in index]
        if side == "L":
            records = records[::-1]
        rows = [[r["foot"][k].tolist() for r in records] for k in range(3)]
        width = float(np.mean([r["width"] for r in records]))
        out.append(("wallfoot", rows, width))
        if base_rows >= 2:
            rows = [[r["base"][k].tolist() for r in records] for k in range(base_rows)]
            out.append(("wallbase", rows, HEIGHTS[base_rows - 1]))
        used.extend(r["i"] for r in chain[keep[a]:keep[b] + 1])
    return out, used


def compute(walls, ground, axis_points, config):
    """walls, ground : triangles ISO (K,3,3) ; ground : SurfaceIndex. Retourne (rubans ISO, statistiques)."""
    axis = resample_axis(axis_points)
    records, near = station_records(walls, ground, axis, config)
    ribbons, covered, metres = [], set(), 0.0
    opacity, tone = config.get("opacity", 0.5), config.get("tone", 0.0)
    for side, rank, chain in chains(records):
        built, used = pieces(side, chain, config)
        covered.update((side, i) for i in used)
        for kind, rows, width in built:
            if kind == "wallfoot":
                metres += float(np.linalg.norm(np.diff(np.array(rows[0]), axis=0), axis=1).sum())
            ribbons.append({"kind": kind, "rows": rows, "widthMeters": round(width, 3), "opacity": opacity, "tone": tone})
    return ribbons, {"metres": metres, "near": len(near), "covered": len(covered & near)}


def sow(ribbons, objects, seed):
    """Petits objets au pied des murs (repère Godot, une instance par dict) ; espacement agrandi au-delà de 8 000 instances."""
    spacing = float(objects.get("spacingMeters", 0.7))
    names = sorted(objects["mix"])
    weights = np.array([objects["mix"][n] for n in names], dtype=np.float64)
    cumulative = np.cumsum(weights / weights.sum())
    feet = [np.asarray(r["rows"][0], dtype=np.float64) for r in ribbons if r["kind"] == "wallfoot"]
    while True:
        rng = np.random.default_rng(int(seed))
        out, base = [], 0.0
        for foot in feet:
            seg = np.diff(foot, axis=0)
            length = np.hypot(seg[:, 0], seg[:, 1])
            cum = np.concatenate([[0.0], np.cumsum(length)])
            for s in np.arange(0.0, cum[-1], spacing):
                draws = rng.random(6)  # tirés à chaque pas : le semis reste stable quand le bruit change
                if float(smooth_noise(np.array([base + s]), seed, OBJECT_NOISE_PERIOD)[0]) <= OBJECT_THRESHOLD:
                    continue
                k = min(int(np.searchsorted(cum, s, side="right")) - 1, len(seg) - 1)
                u = (s - cum[k]) / max(length[k], 1e-9)
                direction = seg[k, :2] / max(length[k], 1e-9)
                left = np.array([-direction[1], direction[0]])  # côté route
                point = foot[k] + u * seg[k]
                xy = point[:2] + left * (OBJECT_GAP[0] + (OBJECT_GAP[1] - OBJECT_GAP[0]) * draws[1])
                yaw = math.degrees(math.atan2(direction[0], -direction[1])) + (draws[2] * 2 - 1) * OBJECT_YAW
                scale = OBJECT_SCALE[0] + (OBJECT_SCALE[1] - OBJECT_SCALE[0]) * draws[3]
                x, y, z = to_godot([xy[0], xy[1], point[2] - GROUND_LIFT])
                out.append({"asset": names[min(int(np.searchsorted(cumulative, draws[0])), len(names) - 1)],
                            "x": x, "y": y, "z": z, "yawDeg": round(yaw % 360.0, 2),
                            "scale": [round(scale, 3)] * 3, "tint": [1.0, 1.0, 1.0]})
            base += cum[-1] + 7.0
        if len(out) <= MAX_INSTANCES:
            return out
        spacing *= 1.05 * len(out) / MAX_INSTANCES


def write_file(path, ribbons, instances=None):
    previous = {}
    if os.path.isfile(path):
        with open(path, encoding="utf-8") as handle:
            previous = json.load(handle)
    lines = [json.dumps({"kind": r["kind"], "rows": [[to_godot(p) for p in row] for row in r["rows"]],
                         "widthMeters": r["widthMeters"], "opacity": r["opacity"], "tone": r["tone"]}, separators=(",", ":"))
             for r in ribbons]
    text = '{"schemaVersion":1,"ribbons":[\n' + ",\n".join(lines) + "\n]"
    if instances is not None:
        text += ',"instances":[\n' + ",\n".join(json.dumps(i, separators=(",", ":")) for i in instances) + "\n]"
    elif previous.get("instances") is not None:
        text += ',"instances":' + json.dumps(previous["instances"], separators=(",", ":"))
    text += "}\n"
    if os.path.isfile(path):
        with open(path, encoding="utf-8", newline="") as handle:
            if handle.read() == text:
                return False
    with open(str(path) + ".tmp", "w", encoding="utf-8", newline="") as handle:
        handle.write(text)
    os.replace(str(path) + ".tmp", path)
    return True


def read_triangles(stage, config):
    from glb_geometry import GlbGeometry, SurfaceIndex
    glb = GlbGeometry(next(stage.glob("*.glb")))
    pattern = re.compile(config["walls"])
    alpha = {m.get("name"): m.get("alphaMode", "OPAQUE") for m in glb.document.get("materials", [])}
    ground = re.compile(config["ground"]) if "ground" in config else None
    walls, floor, skipped = [], [], 0
    for index in glb.mesh_nodes:
        try:
            parts = list(glb.parts(index))
        except (ValueError, KeyError):
            skipped += 1
            continue
        for material, tris in parts:
            tris = tris.astype(np.float64)
            normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
            norm = np.linalg.norm(normal, axis=1)
            good = norm > 2e-6
            nz = np.abs(normal[:, 2]) / np.where(good, norm, 1.0)
            if pattern.search(material):
                walls.append(tris[good & (nz < WALL_NZ)])
                # réglage `ground` : un matériau de mur qui porte aussi du sol plat (Daytona : béton de piste) reste sol
                if not (ground and ground.search(material)):
                    continue
            if alpha.get(material, "OPAQUE") == "OPAQUE":
                floor.append(tris[good & (nz >= WALL_NZ)])
    join = lambda parts: np.concatenate(parts) if parts else np.empty((0, 3, 3))
    return join(walls), SurfaceIndex(join(floor)), skipped


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True, type=Path)
    args = parser.parse_args()
    stage = args.stage if args.stage.is_absolute() else ROOT / args.stage
    config = json.loads((ROOT / "tools/content/trackside/dressing" / f"{stage.name}_wallfoot.json").read_text(encoding="utf-8"))
    meta = json.loads((stage / "stage.json").read_text(encoding="utf-8"))
    route = json.loads((stage / meta["route"]).read_text(encoding="utf-8"))["frames"]
    centres = [[f["center"]["x"], f["center"]["y"], f["center"]["z"]] for f in route]
    walls, ground, skipped = read_triangles(stage, config)
    ribbons, stats = compute(walls, ground, centres, config)
    instances = sow(ribbons, config["objects"], config.get("seed", 0)) if "objects" in config else None
    changed = write_file(stage / "wallfoot.json", ribbons, instances)
    rate = stats["covered"] / stats["near"] if stats["near"] else 0.0
    print(f"wallfoot.json : {sum(r['kind'] == 'wallfoot' for r in ribbons)} bandes, {stats['metres']:.0f} m, "
          f"couverture {rate:.1%} ({stats['covered']}/{stats['near']}), nœuds sautés {skipped}, {'écrit' if changed else 'inchangé'}"
          + (f", objets {len(instances)}" if instances is not None else ""))


if __name__ == "__main__":
    main()
