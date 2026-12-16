"""Contrôle automatique d'un package de circuit content/stages/<id>/ (lecture seule).

    python -I tools/content/assetto_corsa/audit_stage.py <id> [--phase contact|livraison]
        [--stages content/stages] [--recipe <recette.json>] [--json <rapport.json>]

`contact` : données de simulation (C01 à C09), utilisable sur un import --no-textures.
`livraison` : ajoute le visuel, les fichiers facultatifs et les listes du dépôt (C10 à C14).

`--locate x,y` : station et écart à l'axe d'un point du repère physique (arrêt d'un tour d'IA, relevé en jeu), puis s'arrête.

Une ligne par contrôle : PASS, AVERT, FAIL ou DEROG, puis les positions fautives (station en mètres,
décalage à l'axe, positif à gauche). Code de retour 1 s'il reste un FAIL, 2 si le package est illisible.

Une dérogation de la recette ("waivers": {"C06": {"limit": 3, "reason": "..."}}) transforme un FAIL en
DEROG tant que la mesure ne dépasse pas `limit`. Les seuils de ce fichier sont calibrés sur les circuits
livrés ; on ne les élargit pas pour faire passer un circuit.
"""
import argparse
import json
import math
import re
import struct
import sys
from collections import defaultdict
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from glb_geometry import GlbGeometry, SurfaceIndex  # noqa: E402

ROOT = HERE.parents[2]
MATERIALS = ["asphalt", "curb", "grass", "gravel", "sand", "snow", "ice", "dirt"]

# Seuils (voir portes.md du skill import-circuit pour la calibration).
SPACING_MAX_M = 2.5
HEADING_STEP_MAX_DEG = 30.0
GRADE_MAX = 0.30
CLOSURE_MAX_M = 1.0
CORE_OFFSETS = (-1.0, 0.0, 1.0)  # largeur de voiture : sans contact, FAIL
EDGE_OFFSETS = (-3.0, -2.0, 2.0, 3.0)  # la ligne IA d'AC longe parfois un mur ou le bord : AVERT
SEAM_RETRY_M = 0.05
HARD_ON_AXIS_MIN = 0.99
STEP_SAMPLE_M = 0.25
STEP_MAX_M = 0.06
STEP_COUNT_MAX = 0
OBSTACLE_HALF_CORRIDOR_M = 1.0
OBSTACLE_HEIGHTS_M = (0.35, 0.9)
OBSTACLE_INFLATE_M = 0.25
OBSTACLE_COUNT_MAX = 0
BANK_OFFSET_M = 3.0
BANK_P99_FOLLOW_SLOPE_DEG = 10.0
VISUAL_STATION_M = 5.0
VISUAL_OFFSETS = (-12.0, -8.0, -4.0, 0.0, 4.0, 8.0, 12.0)
VISUAL_TOLERANCE_M = 0.35
VISUAL_MISSING_MAX = 0.02


class Audit:
    def __init__(self, waivers):
        self.results, self.waivers = [], waivers

    def add(self, code, status, text, value=None, where=()):
        waiver = self.waivers.get(code)
        if status == "FAIL" and waiver and value is not None and value <= waiver.get("limit", -math.inf):
            status, text = "DEROG", f"{text} (dérogation : {waiver.get('reason', 'sans motif')})"
        self.results.append({"code": code, "status": status, "text": text, "value": value, "where": list(where)[:20]})
        print(f"{status:5} {code} {text}")
        for item in list(where)[:5]:
            print(f"        {item}")

    def check(self, code, ok, text, value=None, where=(), level="FAIL"):
        self.add(code, "PASS" if ok else level, text, value, () if ok else where)

    @property
    def failed(self):
        return [r for r in self.results if r["status"] == "FAIL"]


def xyz(value):
    return np.array([value["x"], value["y"], value["z"]], dtype=np.float64)


def read_terrain(path):
    raw = path.read_bytes()
    magic, vertex_count, face_count = struct.unpack_from("<5sii", raw)
    if magic != b"\x04RST1":
        raise ValueError(f"{path.name} : en-tête RST1 absent")
    vertices = np.frombuffer(raw, "<f4", vertex_count * 6, 13).reshape(-1, 6)[:, :3].astype(np.float64)
    records = np.frombuffer(raw, [("v", "<i4", 3), ("m", "u1")], face_count, 13 + vertex_count * 24)
    return vertices[records["v"]], records["m"]


class Route:
    def __init__(self, frames):
        self.station = np.array([f["station"] for f in frames], dtype=np.float64)
        self.center = np.array([xyz(f["center"]) for f in frames])
        self.forward = np.array([[f["forward"]["x"], f["forward"]["y"]] for f in frames], dtype=np.float64)
        self.length = float(self.station[-1])

    def at(self, station, offset=0.0):
        """Point XY à une abscisse, décalé vers la gauche de `offset` mètres."""
        point = np.array([np.interp(station, self.station, self.center[:, k]) for k in range(2)])
        forward = np.array([np.interp(station, self.station, self.forward[:, k]) for k in range(2)])
        forward /= max(np.linalg.norm(forward), 1e-9)
        return point + offset * np.array([-forward[1], forward[0]])

    def height(self, station):
        return float(np.interp(station, self.station, self.center[:, 2]))


class Ground:
    def __init__(self, triangles, materials):
        self.index = SurfaceIndex(triangles)
        self.materials = materials

    def query(self, point):
        ids, heights = self.index.hits(point)
        if not len(ids):
            return None, None
        return float(heights[0]), int(self.materials[ids[0]])


def where(station, offset=0.0, extra=""):
    return f"station {station:.1f} m, décalage {offset:+.1f} m{' : ' + extra if extra else ''}"


def check_timing(audit, stage, route):
    timing = stage["timing"]
    order = [timing["spawnStationMeters"], timing["startStationMeters"], *timing["checkpointsMeters"],
             timing["finishStationMeters"]]
    ordered = all(a < b for a, b in zip(order, order[1:])) and order[-1] <= route.length + 1e-3
    audit.check("C02", ordered and timing["checkpointsMeters"] and timing["gateHalfWidthMeters"] >= 7.5,
                f"chrono : {len(timing['checkpointsMeters'])} passage(s), ordre croissant={ordered}, "
                f"demi-largeur {timing['gateHalfWidthMeters']} m")


def check_route(audit, stage, route):
    spacing = np.diff(route.station)
    audit.check("C03a", spacing.min() > 0 and spacing.max() <= SPACING_MAX_M,
                f"route : {route.length:.0f} m, écart max entre repères {spacing.max():.2f} m", float(spacing.max()))
    heading = np.degrees(np.arctan2(route.forward[:, 1], route.forward[:, 0]))
    turn = np.abs((np.diff(heading) + 180) % 360 - 180)
    worst = int(turn.argmax())
    audit.check("C03b", turn.max() <= HEADING_STEP_MAX_DEG, f"route : cassure de cap max {turn.max():.1f} deg",
                float(turn.max()), [where(route.station[worst])])
    grade = np.abs(np.diff(route.center[:, 2])) / np.maximum(spacing, .5)
    worst = int(grade.argmax())
    audit.check("C03c", grade.max() <= GRADE_MAX, f"route : pente max entre repères {grade.max() * 100:.1f} %",
                float(grade.max()), [where(route.station[worst])])
    timing = stage["timing"]
    start = route.at(timing["startStationMeters"])
    finish = route.at(timing["finishStationMeters"])
    gap = float(np.linalg.norm(start - finish))
    lap = timing["finishStationMeters"] - timing["startStationMeters"]
    loop = gap < max(25.0, lap * .005)
    if loop:
        audit.check("C03d", gap <= CLOSURE_MAX_M, f"boucle : écart départ/arrivée {gap:.2f} m", gap)
    else:
        audit.add("C03d", "PASS", f"point à point : départ et arrivée à {gap:.0f} m", gap)
    return loop


def check_corridor(audit, route, ground):
    missing, edge, soft, on_axis = [], [], [], 0
    stations = np.arange(0.0, route.length, 2.0)
    for station in stations:
        for offset in sorted(CORE_OFFSETS + EDGE_OFFSETS):
            height, material = ground.query(route.at(station, offset))
            if height is None:
                # Un point posé exactement sur une arête peut tomber entre deux triangles : second essai à côté.
                height, material = ground.query(route.at(station + SEAM_RETRY_M, offset + SEAM_RETRY_M))
            if height is None:
                (missing if offset in CORE_OFFSETS else edge).append(where(station, offset))
            elif offset == 0:
                if material in (0, 1):
                    on_axis += 1
                else:
                    soft.append(where(station, 0, MATERIALS[material]))
    audit.check("C04a", not missing, f"couloir ±1 m : {len(missing)} point(s) sans contact", len(missing), missing)
    share = on_axis / len(stations)
    audit.check("C04b", share >= HARD_ON_AXIS_MIN, f"axe : {share * 100:.1f} % sur asphalte ou vibreur",
                round(1 - share, 5), soft)
    audit.check("C04c", not edge, f"bords ±2 à ±3 m : {len(edge)} point(s) sans contact", len(edge), edge, level="AVERT")


def check_steps(audit, route, ground):
    """Marches : dérivée seconde de la hauteur le long de trois lignes parallèles à l'axe."""
    stations = np.arange(0.0, route.length, STEP_SAMPLE_M)
    found, worst = [], 0.0
    for offset in (-1.0, 0.0, 1.0):
        heights = np.array([np.nan if h is None else h for h, _ in
                            (ground.query(route.at(s, offset)) for s in stations)])
        second = np.abs(heights[2:] - 2 * heights[1:-1] + heights[:-2])
        second = np.nan_to_num(second)
        worst = max(worst, float(second.max(initial=0)))
        last = -10.0
        for i in np.flatnonzero(second > STEP_MAX_M):
            if stations[i + 1] - last > 2.0:
                found.append(where(stations[i + 1], offset, f"{second[i] * 100:.1f} cm"))
            last = stations[i + 1]
    audit.check("C05", len(found) <= STEP_COUNT_MAX,
                f"marches de plus de {STEP_MAX_M * 100:.0f} cm : {len(found)} (max {worst * 100:.1f} cm)",
                len(found), found)


def check_obstacles(audit, route, ground, obstacles, loop):
    if not obstacles:
        audit.add("C06", "AVERT" if loop else "PASS", "aucun obstacle dans le package", 0)
        return
    center = np.array([xyz(o["center"]) for o in obstacles])
    axes = np.array([[xyz(o["right"]), xyz(o["up"]), xyz(o["front"])] for o in obstacles])
    half = np.array([xyz(o["halfSize"]) for o in obstacles])
    radius = np.linalg.norm(half, axis=1) + OBSTACLE_INFLATE_M
    cells = defaultdict(list)
    for i, (c, r) in enumerate(zip(center, radius)):
        low, high = np.floor((c[:2] - r) / 10).astype(int), np.floor((c[:2] + r) / 10).astype(int)
        for x in range(low[0], high[0] + 1):
            for y in range(low[1], high[1] + 1):
                cells[x, y].append(i)
    offsets = np.arange(-OBSTACLE_HALF_CORRIDOR_M, OBSTACLE_HALF_CORRIDOR_M + .01, .5)
    hit, found, last = set(), [], -10.0
    inflate = np.array([OBSTACLE_INFLATE_M, 0.0, OBSTACLE_INFLATE_M])
    for station in np.arange(0.0, route.length, .5):
        for offset in offsets:
            point = route.at(station, offset)
            near = cells.get(tuple(np.floor(point / 10).astype(int)))
            if not near:
                continue
            near = np.array(near)
            height, _ = ground.query(point)
            base = route.height(station) if height is None else height
            for lift in OBSTACLE_HEIGHTS_M:
                local = np.einsum("ikj,ij->ik", axes[near], np.array([*point, base + lift]) - center[near])
                inside = near[(np.abs(local) <= half[near] + inflate).all(axis=1)]
                if len(inside):
                    hit.update(inside.tolist())
                    if station - last > 2.0:
                        found.append(where(station, offset, f"obstacle {int(inside[0])}"))
                    last = station
                    break
    audit.check("C06", len(hit) <= OBSTACLE_COUNT_MAX,
                f"obstacles dans le couloir ±{OBSTACLE_HALF_CORRIDOR_M} m : {len(hit)} sur {len(obstacles)}",
                len(hit), found)


def check_bank(audit, stage, route, ground):
    angles, at = [], []
    for station in np.arange(0.0, route.length, 4.0):
        left, _ = ground.query(route.at(station, BANK_OFFSET_M))
        right, _ = ground.query(route.at(station, -BANK_OFFSET_M))
        if left is not None and right is not None:
            angles.append(math.degrees(math.atan(abs(left - right) / (2 * BANK_OFFSET_M))))
            at.append(station)
    if not angles:
        audit.add("C08", "FAIL", "dévers : aucune mesure")
        return
    p99 = float(np.percentile(angles, 99))
    follows = bool(stage.get("tirePatchFollowsSlope"))
    audit.check("C08", p99 <= BANK_P99_FOLLOW_SLOPE_DEG or follows,
                f"dévers p99 {p99:.1f} deg, tirePatchFollowsSlope={follows} (exigé au-delà de "
                f"{BANK_P99_FOLLOW_SLOPE_DEG:.0f} deg : recette followSlope)", p99,
                [where(at[int(np.argmax(angles))])])


def check_contact_materials(audit, materials):
    counts = {MATERIALS[m]: int((materials == m).sum()) for m in sorted(set(materials.tolist()))}
    audit.check("C09", counts.get("asphalt", 0) > 0 and len(counts) >= 2,
                "faces de contact : " + ", ".join(f"{k} {v}" for k, v in counts.items()), len(counts), level="AVERT")


def look_pattern(look, key):
    return re.compile(look[key]) if look.get(key) else None


def visual_triangles(glb, hidden, cells, cell):
    """Triangles non verticaux du GLB dont l'emprise XY touche une cellule échantillonnée."""
    low = cells.min(axis=0)
    occupancy = np.zeros(cells.max(axis=0) - low + 1, dtype=np.int64)
    occupancy[tuple((cells - low).T)] = 1
    table = np.zeros(np.array(occupancy.shape) + 1, dtype=np.int64)
    table[1:, 1:] = occupancy.cumsum(0).cumsum(1)
    kept = []
    for index, (node, _) in glb.mesh_nodes.items():
        if hidden and hidden.search(node.get("name", "")):
            continue
        for _, faces in glb.parts(index):
            normal = np.cross(faces[:, 1] - faces[:, 0], faces[:, 2] - faces[:, 0])
            flat = np.abs(normal[:, 2]) > .5 * np.maximum(np.linalg.norm(normal, axis=1), 1e-12)
            faces = faces[flat]
            a = np.floor(faces[:, :, :2].min(axis=1) / cell).astype(np.int64) - low
            b = np.floor(faces[:, :, :2].max(axis=1) / cell).astype(np.int64) - low + 1
            a = np.clip(a, 0, occupancy.shape)
            b = np.clip(b, 0, occupancy.shape)
            count = table[b[:, 0], b[:, 1]] - table[a[:, 0], b[:, 1]] - table[b[:, 0], a[:, 1]] + table[a[:, 0], a[:, 1]]
            if (count > 0).any():
                kept.append(faces[count > 0])
    return np.concatenate(kept) if kept else np.empty((0, 3, 3))


def check_visual(audit, directory, stage, route, ground, look):
    path = directory / stage["visual"]
    if not path.is_file() or path.suffix.lower() != ".glb":
        audit.add("C10", "FAIL", f"visuel GLB absent : {stage['visual']}")
        return
    glb = GlbGeometry(path)
    samples = []
    for station in np.arange(0.0, route.length, VISUAL_STATION_M):
        for offset in VISUAL_OFFSETS:
            point = route.at(station, offset)
            height, material = ground.query(point)
            if height is not None:
                samples.append((station, offset, point, height, material))
    cell = 4.0
    cells = np.unique(np.floor(np.array([s[2] for s in samples]) / cell).astype(np.int64), axis=0)
    faces = visual_triangles(glb, look_pattern(look, "hiddenNodes"), cells, cell)
    den = np.cross(faces[:, 1] - faces[:, 0], faces[:, 2] - faces[:, 0])[:, 2]
    faces = faces[np.abs(den) > 1e-9]
    index = SurfaceIndex(faces, cell)
    missing, total = defaultdict(list), defaultdict(int)
    for station, offset, point, height, material in samples:
        _, heights = index.hits(point)
        total[material] += 1
        if not (np.abs(heights - height) <= VISUAL_TOLERANCE_M).any():
            missing[material].append(where(station, offset, MATERIALS[material]))
    count = sum(len(v) for v in missing.values())
    for material in sorted(total):
        share = len(missing[material]) / total[material]
        audit.check(f"C10-{MATERIALS[material]}", share <= VISUAL_MISSING_MAX or total[material] < 50,
                    f"sol visible sous le contact {MATERIALS[material]} : {share * 100:.1f} % sans décor "
                    f"({total[material]} points)", round(share, 4), missing[material])
    audit.add("C10", "PASS", f"visuel : {count} point(s) sans décor sur {len(samples)}", count)

    document = glb.document
    blended = sorted(m.get("name", "?") for m in document.get("materials", []) if m.get("alphaMode") == "BLEND")
    decided = any(entry.get("alphaMode") == "Opaque" for entry in look.get("materials", []))
    audit.check("C11", not blended or decided,
                f"matériaux en transparence mélangée : {len(blended)}, entrée alphaMode Opaque de materials_look.json "
                f"{'présente' if decided else 'absente'}", len(blended), blended, level="AVERT")


def check_delivery(audit, directory, stage, look):
    expected = ["attribution.json", "materials_look.json", "road_materials.json", "far_height.bin"]
    for block in ("rubber", "water"):
        expected.append(stage.get(block, {}).get("map", f"{block}.bin"))
    absent = [name for name in expected if not (directory / name).is_file()]
    blocks = [block for block in ("rubber", "water") if block not in stage]
    audit.check("C12", not absent and not blocks,
                f"fichiers de livraison : {len(absent)} absent(s), blocs manquants {blocks or 'aucun'}",
                len(absent) + len(blocks), absent)
    imported = (directory / (stage["visual"] + ".import")).is_file()
    audit.check("C13", imported, f"import Godot du visuel ({stage['visual']}.import) présent={imported}")
    if look:
        audit.add("C13b", "PASS", "materials_look.json : " + ", ".join(sorted(k for k in look if k != "version")))


def check_registration(audit, root, stage_id):
    places = {
        "src/RacingGame.Physics.Headless/FrontiereRejeuScenarios.cs": stage_id,
        "tests/RacingGame.Frontend.Tests/Donnees/JsonContextScenarios.cs": f'"stage:{stage_id}"',
        "content/stages/README.md": f"{stage_id}/",
    }
    absent = [name for name, token in places.items()
              if (root / name).is_file() and token not in (root / name).read_text("utf-8-sig", errors="replace")]
    audit.check("C14", not absent, f"circuit inscrit dans les listes du dépôt : {len(absent)} oubli(s)",
                len(absent), absent)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("stage", help="identifiant du circuit")
    parser.add_argument("--stages", type=Path, default=ROOT / "content/stages")
    parser.add_argument("--phase", choices=("contact", "livraison"), default="livraison")
    parser.add_argument("--recipe", type=Path, help="recette JSON (dérogations)")
    parser.add_argument("--json", type=Path, help="rapport JSON")
    parser.add_argument("--locate", metavar="X,Y", help="point physique à situer sur la route")
    args = parser.parse_args(argv)
    if args.locate:
        directory = args.stages / args.stage
        stage = json.loads((directory / "stage.json").read_text("utf-8-sig"))
        route = Route(json.loads((directory / stage["route"]).read_text("utf-8-sig"))["frames"])
        point = np.array([float(v) for v in args.locate.split(",")[:2]])
        distance = np.linalg.norm(route.center[:, :2] - point, axis=1)
        nearest = int(distance.argmin())
        print(f"station {route.station[nearest]:.1f} m sur {route.length:.1f} m, à {distance[nearest]:.1f} m de l'axe")
        return 0
    recipe_path = args.recipe or HERE / "recipes" / f"{args.stage}.json"
    recipe = json.loads(recipe_path.read_text("utf-8-sig")) if recipe_path.is_file() else {}
    audit = Audit(recipe.get("waivers", {}))
    directory = args.stages / args.stage
    try:
        stage = json.loads((directory / "stage.json").read_text("utf-8-sig"))
        route = Route(json.loads((directory / stage["route"]).read_text("utf-8-sig"))["frames"])
        triangles, materials = read_terrain(directory / stage["terrain"])
        obstacle_path = directory / stage["obstacles"] if stage.get("obstacles") else None
        obstacles = json.loads(obstacle_path.read_text("utf-8-sig")) if obstacle_path else []
        look_path = directory / "materials_look.json"
        look = json.loads(look_path.read_text("utf-8-sig")) if look_path.is_file() else {}
    except (OSError, ValueError, KeyError, struct.error) as error:
        print(f"FAIL  C01 package illisible : {error}")
        return 2
    audit.add("C01", "PASS", f"package lu : {stage['displayName']}, {len(triangles)} triangles, {len(obstacles)} obstacles")
    ground = Ground(triangles, materials)
    check_timing(audit, stage, route)
    loop = check_route(audit, stage, route)
    check_corridor(audit, route, ground)
    check_steps(audit, route, ground)
    check_obstacles(audit, route, ground, obstacles, loop)
    check_bank(audit, stage, route, ground)
    check_contact_materials(audit, materials)
    if args.phase == "livraison":
        check_visual(audit, directory, stage, route, ground, look)
        check_delivery(audit, directory, stage, look)
        check_registration(audit, ROOT, args.stage)
    tally = defaultdict(int)
    for result in audit.results:
        tally[result["status"]] += 1
    print(f"AUDIT {args.stage} phase={args.phase} " + " ".join(f"{k}={v}" for k, v in sorted(tally.items())))
    if args.json:
        args.json.parent.mkdir(parents=True, exist_ok=True)
        args.json.write_text(json.dumps({"stage": args.stage, "phase": args.phase, "results": audit.results},
                                        indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    return 1 if audit.failed else 0


if __name__ == "__main__":
    sys.exit(main())
