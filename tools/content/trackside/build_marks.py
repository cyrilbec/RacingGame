"""Traces de freinage et gomme déposée (rubans `skid` de ribbons.json, contrat-rubans.md).

python -I tools/content/trackside/build_marks.py --stage content/stages/sebring --frames artifacts/road-uv/sebring/road_frames.json

Zones de freinage déduites de la courbure de l'axe (repères de route) : virage = suite de repères dont le cap tourne vite ;
freinage = ligne droite avant le virage. Graine fixe : deux exécutions écrivent le même fichier. Remplace seulement les rubans `skid`.

Chaussée de ville : si dressing/<id>_road.json existe, l'outil écrit `skid` (sans gomme de trajectoire, déjà peinte par le circuit),
`patch`, `manhole` et `crosswalk`, hors des marquages et plaques d'origine. Repères tirés de route.json si --frames est absent.

python -I tools/content/trackside/build_marks.py --stage content/stages/long_beach
Ne touche ni `rubber.bin` ni la gomme simulée : les rubans restent plus discrets qu'elle (opacité <= 0.4, gomme <= 0.16).
"""
import argparse
import json
import re
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
for sub in ("", "road_uv", "trackside"):
    sys.path.insert(0, str(ROOT / "tools" / "content" / sub))

SEED = 20261205
WINDOW = 10               # repères (2 m chacun) pour la vitesse de rotation du cap
TURN_RATE = 0.08          # rad par fenêtre au-delà duquel on est « dans » un virage
MIN_TURN = 0.35           # rad cumulés minimum d'un virage retenu
STRAIGHT_BEFORE = 60.0    # m de quasi-droite exigés avant le virage
STRAIGHT_TURN = 0.25      # rad tolérés sur cette droite
BRAKE_LENGTH = (25.0, 70.0)
WHEEL_GAP = 0.8           # m de part et d'autre de la trajectoire
SKID_WIDTH = (0.2, 0.3)
SKID_OPACITY = (0.12, 0.4)
RUBBER_WIDTH = 1.5
RUBBER_OPACITY = (0.07, 0.16)
EDGE_MARGIN = 1.0         # m gardés entre la trace et le bord de piste
STEP = 0.9


def corners(frames):
    """Virages : liste de (station_début, station_fin, signe, cap_total). Signe + = à gauche."""
    st = frames.frames[:, 0]
    xy = frames.frames[:, 1:3]
    d = np.diff(xy, axis=0)
    heading = np.unwrap(np.arctan2(d[:, 1], d[:, 0]))
    turn = np.zeros(len(heading))
    turn[:-WINDOW] = heading[WINDOW:] - heading[:-WINDOW]
    active = np.abs(turn) > TURN_RATE
    found, i = [], 0
    while i < len(active):
        if not active[i]:
            i += 1
            continue
        j = i
        while j < len(active) and active[j] and np.sign(turn[j]) == np.sign(turn[i]):
            j += 1
        total = heading[min(j + WINDOW, len(heading) - 1)] - heading[i]
        if abs(total) >= MIN_TURN:
            found.append((float(st[i]), float(st[min(j + WINDOW, len(st) - 1)]), float(np.sign(total)), float(total)))
        i = max(j, i + 1)
    return found, st[:-1], heading


def turn_between(st, heading, a, b):
    ia, ib = np.searchsorted(st, [a, b])
    ib = min(ib, len(heading) - 1)
    return float(heading[ib] - heading[min(ia, len(heading) - 1)])


def line_points(frames, s0, s1, offset_fn, half_width):
    """Points ISO de la trajectoire entre deux stations, décalage offset_fn(t) (t dans [0,1])."""
    n = max(2, int(np.ceil((s1 - s0) / STEP)) + 1)
    s = np.linspace(s0, s1, n)
    f = frames.frames
    x, y = np.interp(s, f[:, 0], f[:, 1]), np.interp(s, f[:, 0], f[:, 2])
    dx, dy = np.gradient(x), np.gradient(y)
    norm = np.maximum(np.hypot(dx, dy), 1e-9)
    nx, ny = -dy / norm, dx / norm
    off = np.clip(np.array([offset_fn(t) for t in np.linspace(0, 1, n)]), -half_width + EDGE_MARGIN, half_width - EDGE_MARGIN)
    return np.stack([x + nx * off, y + ny * off], axis=1)


def make_ribbon(surface, pts, width, opacity, kind="skid"):
    import build_patches as bp
    heights = np.full(len(pts), np.nan)
    for i, p in enumerate(pts):
        _, z = surface.hits(p)
        if len(z):
            heights[i] = float(z.max())
    ok = ~np.isnan(heights)
    if ok.mean() < 0.8 or not ok[0] or not ok[-1]:
        return None                                    # trop de trous (joints, autre revêtement) : pas de trace
    heights = np.interp(np.arange(len(pts)), np.flatnonzero(ok), heights[ok])
    if np.abs(np.diff(heights)).max() > 0.05:
        return None
    return {"kind": kind, "widthMeters": round(float(width), 3), "opacity": round(float(opacity), 2),
            "points": [bp.godot(p, h) for p, h in zip(pts, heights)]}


def generate(frames, surface, rng, rubber=True):
    """Rubans `skid` (traces de freinage, gomme, traces de sortie) pour des repères et un sol donnés."""
    found, st, heading = corners(frames)
    hw = frames.half_width
    out = []
    for start, end, sign, _ in found:
        if start < STRAIGHT_BEFORE or abs(turn_between(st, heading, start - STRAIGHT_BEFORE, start)) > STRAIGHT_TURN:
            continue
        outside = -sign                                    # côté extérieur au virage (+ = gauche de l'axe)
        base = outside * rng.uniform(0.15, 0.4) * hw
        # Traces de freinage : deux roues, de longueurs et d'opacités variées, terminant près de l'entrée de virage.
        for _ in range(int(rng.integers(1, 3))):
            length = rng.uniform(*BRAKE_LENGTH)
            s1 = start - rng.uniform(2.0, 12.0)
            drift = outside * rng.uniform(0.0, 0.5)
            opacity = rng.uniform(*SKID_OPACITY)
            for wheel in (-WHEEL_GAP, WHEEL_GAP):
                if rng.random() < 0.2:
                    continue
                r = make_ribbon(surface, line_points(frames, s1 - length, s1, lambda t, w=wheel: base + w + drift * t, hw),
                                rng.uniform(*SKID_WIDTH), opacity * rng.uniform(0.8, 1.0))
                if r:
                    out.append(r)
        # Gomme sur la trajectoire : extérieur à l'entrée, corde à mi-virage, extérieur à la sortie.
        s0, s1 = start - 35.0, end + 30.0
        apex = -outside * rng.uniform(0.2, 0.4) * hw
        def racing(t):
            k = np.sin(np.pi * t) ** 2
            return base + (apex - base) * k
        r = make_ribbon(surface, line_points(frames, s0, s1, racing, hw), RUBBER_WIDTH, rng.uniform(*RUBBER_OPACITY)) if rubber else None
        if r:
            out.append(r)
        # Traces de sortie : courtes, légères, côté extérieur.
        if rng.random() < 0.7:
            e0 = end - rng.uniform(0.0, 10.0)
            length = rng.uniform(10.0, 28.0)
            off = outside * rng.uniform(0.2, 0.5) * hw
            for wheel in (-WHEEL_GAP, WHEEL_GAP):
                r = make_ribbon(surface, line_points(frames, e0, e0 + length, lambda t, w=wheel: off + w, hw),
                                rng.uniform(*SKID_WIDTH), rng.uniform(0.1, 0.25))
                if r:
                    out.append(r)
    return out, len(found)


def road_triangles(glb, frames, project):
    """Triangles ISO des revêtements `ac_ml_*` sur la route, face vers le haut (béton, enrobé, hors décalques)."""
    found = []
    for index in glb.mesh_nodes:
        for material, tris, _ in glb.parts(index, with_uv=True):
            if material.startswith("ac_ml_") and len(tris):
                found.append(tris.astype(np.float64))
    tris = np.concatenate(found)
    normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    norm = np.linalg.norm(normal, axis=1)
    station, offset, _ = project(tris.mean(axis=1), frames)
    keep = (norm > 2e-6) & (normal[:, 2] > 0.7 * norm) & (np.abs(offset) <= frames.half_width + 1.0) & (station >= 0)
    return tris[keep]


# --- Chaussée de ville (dressing/<id>_road.json) ---------------------------------------------------------------------------------

CITY_KINDS = ("skid", "patch", "manhole", "crosswalk")


def route_frames(stage):
    """Repères de route lus de route.json (mêmes stations et mêmes points que ceux du jeu)."""
    from road_projection import RoadFrames
    meta = json.loads((stage / "stage.json").read_text(encoding="utf-8"))
    route = json.loads((stage / meta["route"]).read_text(encoding="utf-8"))["frames"]
    return RoadFrames({"stage": stage.name, "roadLengthMeters": route[-1]["station"], "closed": True,
                       "halfWidthMeters": meta["water"]["halfWidthMeters"], "glbToIso": list(np.eye(4).ravel()), "checks": [],
                       "frames": [[f["station"], f["center"]["x"], f["center"]["y"], f["center"]["z"]] for f in route]})


def road_at(frames, station, offset):
    """(point XY ISO, tangente) à une station et un décalage (+ = gauche)."""
    f = frames.frames
    s = float(np.clip(station, f[0, 0], f[-1, 0]))
    i = int(np.clip(np.searchsorted(f[:, 0], s, side="right") - 1, 0, len(f) - 2))
    d = f[i + 1, 1:3] - f[i, 1:3]
    t = d / max(float(np.hypot(*d)), 1e-9)
    centre = np.array([np.interp(s, f[:, 0], f[:, 1]), np.interp(s, f[:, 0], f[:, 2])])
    return centre + np.array([-t[1], t[0]]) * offset, t


class Walls:
    """Largeur libre par tranche de station, d'après les centres des obstacles."""
    BIN = 4.0

    def __init__(self, frames, obstacles, maximum, minimum=2.5):
        from road_projection import project
        count = int(frames.length // self.BIN) + 1
        self.left, self.right = np.full(count, maximum), np.full(count, -maximum)
        if len(obstacles):
            station, offset, _ = project(obstacles, frames)
            for s, o in zip(station, offset):
                if s < 0 or abs(o) < minimum:
                    continue
                k = int(s // self.BIN)
                for j in range(max(k - 1, 0), min(k + 2, count)):
                    if o > 0:
                        self.left[j] = min(self.left[j], o)
                    else:
                        self.right[j] = max(self.right[j], o)

    def bounds(self, station, margin):
        k = int(np.clip(station // self.BIN, 0, len(self.left) - 1))
        return self.right[k] + margin, self.left[k] - margin


class Ground:
    """Sol visible : plus haut triangle opaque près de la route ; accepté seulement s'il est un revêtement."""

    def __init__(self, frames, opaque, is_surface, avoid, marks):
        from glb_geometry import SurfaceIndex
        self.frames = frames
        self.index = SurfaceIndex(opaque, cell=4) if len(opaque) else None
        self.is_surface = is_surface
        self.avoid = SurfaceIndex(avoid, cell=4) if len(avoid) else None
        self.marks = SurfaceIndex(marks, cell=4) if len(marks) else None

    def hits(self, point):
        from road_projection import project, road_height
        station, _, _ = project(point[None], self.frames)
        if self.index is None or station[0] < 0:
            return np.empty(0, dtype=int), np.empty(0)
        ids, z = self.index.hits(point)
        near = np.abs(z - road_height(station[0], self.frames)) < 0.8      # ni pont au-dessus, ni sol en dessous
        ids, z = ids[near], z[near]
        if not len(z) or not self.is_surface[ids[np.argmax(z)]]:
            return np.empty(0, dtype=int), np.empty(0)
        return ids, z

    @staticmethod
    def covered(index, point, near_z):
        if index is None:
            return False
        _, z = index.hits(point)
        return bool(len(z) and (np.abs(z - near_z) < 0.3).any())


def footprint(ribbon, margin):
    """Points ISO couvrant l'emprise d'un ruban élargie de `margin` (maille de 0,25 m environ)."""
    import build_patches as bp
    axis = np.array([bp.to_iso(p) for p in ribbon["points"]])
    heights = np.array([p[1] for p in ribbon["points"]])
    first, last = axis[0] - axis[1], axis[-1] - axis[-2]
    axis = np.vstack([axis[0] + first / np.hypot(*first) * margin, axis, axis[-1] + last / np.hypot(*last) * margin])
    heights = np.concatenate([heights[:1], heights, heights[-1:]])
    along = np.concatenate([[0.0], np.cumsum(np.hypot(*np.diff(axis, axis=0).T))])
    s = np.linspace(0, along[-1], int(np.ceil(along[-1] / 0.25)) + 1)
    x, y, z = np.interp(s, along, axis[:, 0]), np.interp(s, along, axis[:, 1]), np.interp(s, along, heights)
    dx, dy = np.gradient(x), np.gradient(y)
    norm = np.maximum(np.hypot(dx, dy), 1e-9)
    half = ribbon["widthMeters"] / 2 + margin
    across = np.linspace(-half, half, int(np.ceil(2 * half / 0.25)) + 1)
    points = np.stack([x[:, None] - dy[:, None] / norm[:, None] * across, y[:, None] + dx[:, None] / norm[:, None] * across], axis=2)
    return points.reshape(-1, 2), np.repeat(z, len(across))


class City:
    def __init__(self, frames, ground, walls, config):
        self.frames, self.ground, self.walls, self.config = frames, ground, walls, config
        self.taken = []                                          # centres et rayons des rubans posés (hors traces)

    def inside(self, points, margin):
        from road_projection import project
        station, offset, _ = project(points, self.frames)
        for s, o in zip(station, offset):
            lo, hi = self.walls.bounds(s, margin)
            if s < 0 or not lo <= o <= hi:
                return False
        return True

    def place(self, kind, a, b, width, opacity, flatness=0.012, clearance=0.15):
        """Ruban droit de `a` à `b` (XY ISO) posé à plat, hors marquages d'origine et autres rubans ; None s'il ne tient pas."""
        n = max(2, int(np.ceil(np.hypot(*(b - a)) / STEP)) + 1)
        pts = [a + (b - a) * t for t in np.linspace(0, 1, n)]
        ribbon = make_ribbon(self.ground, pts, width, opacity, kind)
        if ribbon is None:
            return None
        centre, radius = (a + b) / 2, float(np.hypot(*(b - a)) + width) / 2
        if any(np.hypot(*(centre - c)) < radius + r + clearance for c, r in self.taken):
            return None
        if not self.inside(np.array(pts), 0.3 + width / 2):
            return None
        points, heights = footprint(ribbon, clearance)
        for p, h in zip(points, heights):
            if self.ground.covered(self.ground.avoid, p, h):
                return None
        points, heights = footprint(ribbon, 0.0)
        for p, h in zip(points, heights):
            _, z = self.ground.hits(p)
            if not len(z) or abs(float(z.max()) - h) > flatness:
                return None
        return ribbon

    def keep(self, ribbon, a, b):
        self.taken.append(((a + b) / 2, float(np.hypot(*(b - a)) + ribbon["widthMeters"]) / 2))

    def crosswalks(self, rng):
        """Passages piétons aux rues croisées : bandes dans le sens de la marche et ligne d'arrêt usée en amont."""
        c, out = self.config["crosswalks"], []
        shifts = [0.0] + [sign * k for k in range(2, int(c["searchMeters"]) + 1, 2) for sign in (1.0, -1.0)]
        for wanted in c["stations"]:
            best = []
            for shift in shifts:
                station = wanted + shift
                lo, hi = self.walls.bounds(station, 0.8)
                lo, hi = max(lo, -c["halfSpanMeters"]), min(hi, c["halfSpanMeters"])
                stripes = []
                offsets = np.arange(lo, hi, c["pitchMeters"])
                opacity = rng.uniform(*c["opacity"])
                for o in offsets:
                    a, _ = road_at(self.frames, station - c["depthMeters"] / 2, o)
                    b, _ = road_at(self.frames, station + c["depthMeters"] / 2, o)
                    r = self.place("crosswalk", a, b, c["stripeWidthMeters"], round(float(opacity * rng.uniform(0.8, 1.0)), 2),
                                   flatness=0.02, clearance=0.05)
                    if r:
                        stripes.append((r, a, b))
                if len(stripes) > len(best):
                    best, best_station = stripes, station
                if len(stripes) >= 0.8 * len(offsets):
                    break
            if len(best) < c["minStripes"]:
                continue
            for r, a, b in best:
                self.keep(r, a, b)
                out.append(r)
            # Ligne d'arrêt en amont, d'un seul tenant sur la moitié de la chaussée.
            station = best_station - c["depthMeters"] / 2 - c["stopLineGapMeters"]
            lo, hi = self.walls.bounds(station, 0.9)
            a, _ = road_at(self.frames, station, max(lo, -c["halfSpanMeters"]))
            b, _ = road_at(self.frames, station, min(0.0, hi))
            if np.hypot(*(b - a)) >= 2.5:
                r = self.place("crosswalk", a, b, c["stopLineWidthMeters"], round(float(rng.uniform(*c["opacity"])), 2),
                               flatness=0.02, clearance=0.05)
                if r:
                    self.keep(r, a, b)
                    out.append(r)
        return out

    def scatter(self, kind, spec, rng):
        """Rubans alignés sur la route, un tous les `everyMeters` en moyenne ; `edge` : collés au bord (grilles)."""
        out, side = [], 1.0
        for start in np.arange(spec["everyMeters"] / 2, self.frames.length - spec["everyMeters"] / 2, spec["everyMeters"]):
            for _ in range(12):
                station = start + rng.uniform(-0.45, 0.45) * spec["everyMeters"]
                length = rng.uniform(*spec["lengthMeters"])
                width = length if spec.get("round") else rng.uniform(*spec["widthMeters"])
                lo, hi = self.walls.bounds(station, 0.4 + width / 2)
                lo, hi = max(lo, -spec["maxOffsetMeters"]), min(hi, spec["maxOffsetMeters"])
                if hi <= lo:
                    continue
                if "edge" in spec:
                    offset = (hi - rng.uniform(*spec["edge"])) if side > 0 else (lo + rng.uniform(*spec["edge"]))
                else:
                    offset = rng.uniform(lo, hi)
                a, _ = road_at(self.frames, station - length / 2, offset)
                b, _ = road_at(self.frames, station + length / 2, offset)
                r = self.place(kind, a, b, width, round(float(rng.uniform(*spec["opacity"])), 2))
                if r:
                    self.keep(r, a, b)
                    out.append(r)
                    side = -side
                    break
        return out

    def skids(self, rng):
        """Traces de freinage et de sortie : celles du générateur commun, sans gomme de trajectoire, hors traces d'origine."""
        from road_projection import RoadFrames
        f = self.frames
        narrow = RoadFrames({"stage": f.stage, "roadLengthMeters": f.length, "closed": f.closed, "checks": [],
                             "halfWidthMeters": self.config["skid"]["halfWidthMeters"], "glbToIso": list(f.glb_to_iso.ravel()),
                             "frames": f.frames.tolist()})
        found, count = generate(narrow, self.ground, rng, rubber=False)
        out = []
        for r in found:
            axis = np.array([[-p[2], -p[0]] for p in r["points"]])
            if np.hypot(*np.diff(axis, axis=0).T).min() < 0.05:      # trace butant sur le bout de la route
                continue
            points, heights = footprint(r, 0.0)
            over = np.mean([self.ground.covered(self.ground.marks, p, h) for p, h in zip(points, heights)])
            if over <= self.config["skid"]["maxOverlap"] and self.inside(axis, 0.3):
                out.append(r)
        return out, count

    def generate(self):
        seed = self.config["seed"]
        rng = lambda n: np.random.default_rng([seed, n])
        out = self.crosswalks(rng(0))
        out += self.scatter("manhole", self.config["manholes"], rng(1))
        out += self.scatter("manhole", self.config["drains"], rng(2))
        out += self.scatter("patch", self.config["patches"], rng(3))
        skids, count = self.skids(rng(4))
        return out + skids, count


def city_ground(glb, frames, config):
    """Sol, marquages à éviter et traces d'origine lus dans le GLB d'origine."""
    from road_projection import project
    surfaces, avoid, marks = (re.compile(config[k]) for k in ("surfaces", "avoid", "existingSkid"))
    alpha = {m.get("name"): m.get("alphaMode", "OPAQUE") for m in glb.document["materials"]}
    opaque, flags, paint, tyre = [], [], [], []
    for index in glb.mesh_nodes:
        for material, tris, _ in glb.parts(index, with_uv=True):
            if not len(tris):
                continue
            tris = tris.astype(np.float64)
            normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
            norm = np.linalg.norm(normal, axis=1)
            tris = tris[(norm > 2e-6) & (np.abs(normal[:, 2]) > 0.7 * norm) & (np.abs(normal[:, 2]) > 1e-6)]
            if not len(tris):
                continue
            station, offset, _ = project(tris.mean(axis=1), frames)
            tris = tris[(station >= 0) & (np.abs(offset) <= frames.half_width + 4.0)]
            if avoid.search(material):
                paint.append(tris)
            elif marks.search(material):
                tyre.append(tris)
            elif alpha.get(material, "OPAQUE") == "OPAQUE":
                opaque.append(tris)
                flags.append(np.full(len(tris), bool(surfaces.search(material))))
    join = lambda parts: np.concatenate(parts) if parts else np.empty((0, 3, 3))
    return Ground(frames, join(opaque), np.concatenate(flags), join(paint), join(tyre))


def obstacle_centres(stage):
    meta = json.loads((stage / "stage.json").read_text(encoding="utf-8"))
    boxes = json.loads((stage / meta["obstacles"]).read_text(encoding="utf-8"))
    return np.array([[b["center"]["x"], b["center"]["y"]] for b in boxes]).reshape(-1, 2)


def write_ribbons(path, frames, replaced, new):
    """Remplace les rubans des types `replaced` et pose le champ `road` sur les nouveaux."""
    import build_patches as bp
    from road_projection import project
    for r in new:
        iso = np.array([bp.to_iso(p) for p in r["points"]])
        s, o, _ = project(iso, frames)
        r["road"] = [[round(float(a), 2), round(float(b), 2)] for a, b in zip(s, o)]
    existing = json.loads(path.read_text(encoding="utf-8"))["ribbons"] if path.exists() else []
    ribbons = [r for r in existing if r.get("kind") not in replaced] + new
    path.write_text(json.dumps({"schemaVersion": 1, "ribbons": ribbons}, separators=(",", ":")) + "\n", encoding="utf-8", newline="\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True, type=Path)
    parser.add_argument("--frames", type=Path)
    args = parser.parse_args()
    import build_patches as bp
    import glb_edit
    from glb_geometry import GlbGeometry, SurfaceIndex
    from road_projection import RoadFrames, project
    stage = args.stage if args.stage.is_absolute() else ROOT / args.stage
    config_path = ROOT / "tools" / "content" / "trackside" / "dressing" / f"{stage.name}_road.json"
    config = json.loads(config_path.read_text(encoding="utf-8")) if config_path.exists() else None
    frames_path = args.frames or ROOT / "artifacts" / "road-uv" / stage.name / "road_frames.json"
    if config and not args.frames:
        frames = route_frames(stage)
    elif frames_path.exists():
        frames = RoadFrames.load(frames_path)
    else:
        sys.exit(f"Repères absents : {frames_path}")
    glb = GlbGeometry(next(stage.glob("*.glb")), prepare=glb_edit.original_state)
    if config:
        walls = Walls(frames, obstacle_centres(stage), frames.half_width)
        new, corner_count = City(frames, city_ground(glb, frames, config), walls, config).generate()
        replaced, seed = CITY_KINDS, config["seed"]
    else:
        surface = SurfaceIndex(road_triangles(glb, frames, project))
        new, corner_count = generate(frames, surface, np.random.default_rng(SEED))
        replaced, seed = ("skid",), SEED
    write_ribbons(stage / "ribbons.json", frames, replaced, new)
    kinds = {k: sum(r["kind"] == k for r in new) for k in replaced}
    print(f"ribbons.json : {kinds} pour {corner_count} virages (graine {seed})")


if __name__ == "__main__":
    main()
