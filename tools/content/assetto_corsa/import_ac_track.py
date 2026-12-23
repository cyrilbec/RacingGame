"""Convertit un circuit Assetto Corsa (dossier du mod) en package de spéciale RacingGame.

    python tools/content/assetto_corsa/import_ac_track.py <dossier_circuit_AC> [--layout trackday] [--id sebring]

Entrées AC utilisées :
  * les maillages physiques des .kn5 listés par models[_layout].ini : noms `1ROAD_x`, `1GRASS`,
    `1KERB`, `1WALL`... (la clé après le préfixe numérique se retrouve dans data/surfaces.ini) ;
  * les nœuds `AC_TIME_n_L/R` (lignes de chrono), `AC_START_0`, `AC_HOTLAP_START_0` ;
  * `ai/fast_lane.ai` (ou data/ideal_line.ai) : axe de la route et sens du tour ;
  * ui/<layout>/ui_track.json : nom, auteur, pays.

Sorties dans content/stages/<id>/ : stage.json, route.json, terrain.bin,
obstacles.json, un GLB visuel texturé (décor des .kn5, voir ac_visual.py), attribution.json.
`--no-textures` remplace le décor par le maillage physique coloré par surface ; `--visual-glb`
fournit un GLB exporté ailleurs, dans le repère du jeu.

Repère : AC est Y vers le haut ; le jeu est ISO 8855 (Z vers le haut) avec iso = (x, -z, y).
"""
import argparse
import configparser
import json
import math
import re
import shutil
import struct
import sys
import time
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent))  # tools/content/ : glb_geometry
from glb_geometry import SurfaceIndex  # noqa: E402
from ac_visual import export_textured_glb  # noqa: E402
from kn5 import Kn5  # noqa: E402

ROOT = HERE.parents[2]
STAGES = ROOT / "content/stages"
ASPHALT, CURB, GRASS, GRAVEL, SAND, SNOW, ICE, DIRT = range(8)
MATERIAL_NAMES = ["Asphalt", "Curb", "Grass", "Gravel", "Sand", "Snow", "Ice", "Dirt"]
# Couleurs sRGB ; le GLB les reçoit en linéaire (baseColorFactor).
MATERIAL_COLORS = [(.16, .16, .18), (.7, .12, .12), (.16, .36, .12), (.5, .45, .38),
                   (.75, .66, .42), (.9, .92, .95), (.6, .78, .9), (.32, .24, .16)]

# Clé AC (surfaces.ini) -> (matériau du jeu, priorité). La plus petite priorité gagne en cas de
# recouvrement en plan (preferEarlierTerrainTriangles) : le paysage passe en dernier.
SURFACES = {
    "KERB": (CURB, 0), "CURB": (CURB, 0),
    "PITLANE": (ASPHALT, 1), "ROAD": (ASPHALT, 2), "LINES": (ASPHALT, 2), "EDGE": (ASPHALT, 3),
    "SAND": (SAND, 4), "CUT": (ASPHALT, 5), "GRAVEL": (GRAVEL, 5), "DIRT": (DIRT, 5),
    "SNOW": (DIRT, 5), "ICE": (DIRT, 5), "GRASS": (GRASS, 6),
    # Rallye et pistes tout-terrain : boue, roche, anciens noms du bitume.
    "MUD": (DIRT, 5), "ROCK": (GRAVEL, 5), "ASPHALT": (ASPHALT, 2), "TARMAC": (ASPHALT, 2),
    "CONCRETE": (ASPHALT, 2),
}
# Seuils de la conversion : voir README.md des spéciales.
LEAD_IN = 35.0
SPACING = 2.0
WALL_HALF_THICKNESS = 0.1
PHYSICAL_NAME = re.compile(r"^\d+[_]?([A-Za-z]+)")


def to_iso(points):
    return np.stack((points[..., 0], -points[..., 2], points[..., 1]), axis=-1)


def read_ini(path):
    parser = configparser.RawConfigParser(strict=False, interpolation=None)
    parser.optionxform = str
    # Lignes décoratives (suite de tirets) : tolérées par AC, refusées par configparser.
    text = Path(path).read_text(encoding="utf-8-sig")
    parser.read_string("\n".join(line for line in text.splitlines() if not re.fullmatch(r"\s*-+\s*", line)))
    return parser


class Report:
    def __init__(self):
        self.lines, self.warnings = [], []

    def info(self, text):
        print(text)
        self.lines.append(text)

    def warn(self, text):
        print(f"AVERTISSEMENT : {text}")
        self.warnings.append(text)


def list_layouts(track_dir):
    return sorted(p.name for p in track_dir.iterdir() if p.is_dir() and (p / "data").is_dir())


def find_layout(track_dir, layout, report):
    """Retourne (dossier data, dossier ai, fichier models.ini, dossier ui, layout retenu)."""
    layouts = list_layouts(track_dir)
    if not layout and not (track_dir / "data").is_dir():
        if len(layouts) == 1:
            layout = layouts[0]
            report.info(f"Layout unique détecté : {layout}")
        else:
            raise SystemExit(f"Layout à choisir avec --layout parmi : {layouts or 'aucun dossier data/ trouvé'}")
    base = track_dir / layout if layout else track_dir
    data = base / "data"
    if not data.is_dir():
        raise SystemExit(f"Dossier data introuvable : {data}. Layouts disponibles : {layouts}")
    models = track_dir / (f"models_{layout}.ini" if layout else "models.ini")
    if not models.exists():
        models = track_dir / "models.ini"
    return data, base / "ai", models, track_dir / "ui" / layout if layout else track_dir / "ui", layout


def model_files(track_dir, models_ini, report, exclude=None):
    entries = []
    if models_ini.exists():
        ini = read_ini(models_ini)
        for section in ini.sections():
            if section.startswith("MODEL") and ini.has_option(section, "FILE"):
                position = [float(v) for v in ini.get(section, "POSITION", fallback="0,0,0").split(",")]
                file = ini.get(section, "FILE")
                rotation = ini.get(section, "ROTATION", fallback="0,0,0")
                if any(float(v) for v in rotation.split(",")):
                    report.warn(f"{file} : ROTATION={rotation} ignorée (seule POSITION est appliquée).")
                entries.append((track_dir / file, position))
    else:
        entries = [(p, [0, 0, 0]) for p in sorted(track_dir.glob("*.kn5"))]
    if exclude:
        kept = []
        for path, position in entries:
            if re.search(exclude, path.name, re.IGNORECASE):
                report.info(f"{path.name} : écarté (--exclude)")
            else:
                kept.append((path, position))
        entries = kept
    present = []
    for path, position in entries:
        if path.exists():
            present.append((path, position))
        else:
            report.info(f"{path.name} : absent du mod, ignoré")
    return present


def load_surfaces(data_dir, overrides, report):
    table = {}
    path = data_dir / "surfaces.ini"
    if path.exists():
        ini = read_ini(path)
        for section in ini.sections():
            key = ini.get(section, "KEY", fallback="").upper()
            table[key] = {"friction": float(ini.get(section, "FRICTION", fallback="1")),
                          "valid": ini.get(section, "IS_VALID_TRACK", fallback="1") == "1",
                          # Relief sinusoïdal de la surface côté AC : hauteur (m) et longueur d'onde (m).
                          "sinHeight": float(ini.get(section, "SIN_HEIGHT", fallback="0")),
                          "sinLength": float(ini.get(section, "SIN_LENGTH", fallback="0"))}
    else:
        report.warn("surfaces.ini absent : correspondance par nom uniquement.")
    mapping = {key: list(value) for key, value in SURFACES.items()}
    for key, value in (overrides or {}).items():
        mapping[key.upper()] = [MATERIAL_NAMES.index(value[0]) if isinstance(value[0], str) else value[0], value[1]]
    for key, value in mapping.items():
        if value[0] in (SNOW, ICE):
            value[0] = DIRT
            report.warn(f"Surface {key} : neige/glace remplacée par DIRT.")
        elif key in ("SNOW", "ICE") and key in table and value[0] == DIRT:
            report.warn(f"Surface {key} remplacée par DIRT.")
    return table, mapping


# Bandes de longueur d'onde de road_profile.json (m) : voir content/stages/README.md.
PROFILE_BANDS = ((0.2, 1.0), (1.0, 3.0), (3.0, 10.0), (10.0, 30.0))


def road_profile(pieces, table, mapping, route, triangles, materials, report):
    """road_profile.json d'après SIN_HEIGHT et SIN_LENGTH (surfaces.ini) de la surface d'asphalte dominante ; None si absent.

    La hauteur AC est prise pour une amplitude de crête : l'amplitude efficace de la bande est SIN_HEIGHT / racine de 2. Les vibreurs
    gardent leur relief (kerbs.json) ; le sol meuble garde le catalogue partagé. Une longueur d'onde hors de 0,2-30 m n'est pas écrite."""
    area = {}
    for key, _, tri in pieces:
        if mapping.get(key, (0, 0))[0] != ASPHALT or table.get(key, {}).get("sinHeight", 0.0) <= 0.0:
            continue
        cross = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        area[key] = area.get(key, 0.0) + float(np.linalg.norm(cross, axis=1).sum() / 2.0)
    if not area:
        return None
    key = max(area, key=area.get)
    height, length = table[key]["sinHeight"], table[key]["sinLength"]
    band = next((i for i, (lo, hi) in enumerate(PROFILE_BANDS) if lo <= length < hi), None)
    if band is None:
        report.warn(f"surfaces.ini {key} : SIN_LENGTH={length} m hors de 0,2-30 m, relief fin ignoré.")
        return None
    amplitudes = [0.0] * len(PROFILE_BANDS)
    amplitudes[band] = round(height / math.sqrt(2.0), 6)
    road = triangles[materials == ASPHALT]
    sys.path.insert(0, str(HERE.parent))
    from road_spectrum import Mesh, asphalt_extents, smooth  # noqa: E402
    frames = route["frames"]
    axis = (np.array([f["station"] for f in frames]), np.array([[f["center"]["x"], f["center"]["y"]] for f in frames]),
            np.array([[f["forward"]["x"], f["forward"]["y"]] for f in frames]))
    mesh = Mesh(road.reshape(-1, 3), np.arange(len(road) * 3).reshape(-1, 3), np.zeros(len(road), dtype=np.int64))
    stations, left, right = asphalt_extents(mesh, axis)
    left, right = smooth(left), smooth(right)
    length_m = float(frames[-1]["station"])
    report.info(f"Relief fin : {key} SIN_HEIGHT={height} m, SIN_LENGTH={length} m -> bande {PROFILE_BANDS[band]} m, {amplitudes[band]} m efficaces.")
    return {"schemaVersion": 1, "estimation": True,
            "source": f"import_ac_track.py : surfaces.ini {key} (SIN_HEIGHT={height} m, SIN_LENGTH={length} m)",
            "seed": sum(ord(c) for c in key) * 7919, "fadeMeters": 1.0, "transitionMeters": 60.0,
            "lateral": {"stationsMeters": [round(float(x), 1) for x in stations[::2]],
                        "minOffsetMeters": [round(float(-x + 0.3), 2) for x in right[::2]],
                        "maxOffsetMeters": [round(float(x - 0.3), 2) for x in left[::2]]},
            "sections": [{"fromStationMeters": 0.0, "toStationMeters": round(length_m, 3), "amplitudesMeters": amplitudes}]}


def classify(key, table, mapping, unknown):
    key = key.upper()
    if key in mapping:
        return mapping[key]
    # Clé inconnue : le frottement décide (route si >= 0,85), sinon herbe. À corriger via --surface-map.
    friction = table.get(key, {}).get("friction", 1.0)
    unknown[key] = friction
    return [ASPHALT, 2] if friction >= 0.85 else [GRASS, 6]


def physical_key(name, table, mapping):
    """Clé de surface d'un maillage physique (None s'il n'en est pas un)."""
    match = PHYSICAL_NAME.match(name)
    if not match:
        return None
    key = match.group(1).upper()
    # Comme AC, un suffixe collé reste un mur (`1wallbarr_x`, `1WALLmp-x`), sauf clé déclarée.
    return "WALL" if key.startswith("WALL") and key not in table and key not in mapping else key


def keep_physical(name, table, mapping):
    key = physical_key(name, table, mapping)
    return key is not None and (key == "WALL" or key in table or key in mapping)


def collect_geometry(models, table, mapping, report):
    """Maillages physiques (par matériau et priorité), murs, marqueurs AC_*, clés inconnues et écartées."""
    unknown, dropped = {}, set()
    pieces, walls, markers = [], [], {}

    def keep(name):
        kept = keep_physical(name, table, mapping)
        key = physical_key(name, table, mapping)
        if not kept and key:
            dropped.add(key)
        return kept

    for path, offset in models:
        try:
            with Kn5(path, keep) as model:
                nodes = list(model.walk())
        except ValueError as error:
            report.warn(f"{Path(path).name} ignoré : {error}")
            continue
        for node, world in nodes:
            if node.kind == 1 and node.name.startswith("AC_"):
                markers[node.name.upper()] = to_iso(world[:3, 3] + np.array(offset))
            elif node.kind == 2 and node.positions is not None:
                key = physical_key(node.name, table, mapping)
                points = node.positions[node.indices].astype(np.float64) @ world[:3, :3].T + world[:3, 3] + offset
                triangles = to_iso(points)
                (walls if key == "WALL" else pieces).append((key, node.name, triangles))
        report.info(f"{path.name} : lu")
    for key, _, _ in pieces:
        classify(key, table, mapping, unknown)
    if unknown:
        report.warn("Clés de surface inconnues, classées d'après le frottement : " +
                    ", ".join(f"{k} (mu={v})" for k, v in sorted(unknown.items())) + ". Utiliser --surface-map.")
    if dropped:
        report.warn("Maillages physiques ignorés, clé absente de surfaces.ini et de la table : " +
                    ", ".join(sorted(dropped)) + ". Utiliser --surface-map.")
    for key in sorted({key for key, _, _ in pieces} & {"SNOW", "ICE"} - table.keys()):
        if mapping[key][0] == DIRT:
            report.warn(f"Surface {key} remplacée par DIRT.")
    return pieces, walls, markers, unknown, sorted(dropped)


def orient(reference):
    """Même orientation pour tout : la chaussée doit regarder vers le haut."""
    def up_fraction(tri):
        normal = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        return float((normal[:, 2] > 0).mean())
    flip = up_fraction(reference) < .5
    return flip, (lambda tri: tri[:, ::-1] if flip else tri)


def ai_line(ai_dir, data_dir, report, axis_file=None):
    """Axe de la route en repère ISO : fichier --axis, sinon ligne idéale de l'IA."""
    if axis_file:
        rows = [line.split(",")[:3] for line in axis_file.read_text("utf-8-sig").splitlines() if line.strip()]
        points = to_iso(np.array(rows, dtype=np.float64))
        report.info(f"Axe : {axis_file.name} ({len(points)} points)")
        return points, "ai"
    for path in (ai_dir / "fast_lane.ai", data_dir / "ideal_line.ai"):
        if path.exists():
            raw = path.read_bytes()
            version, count = struct.unpack("<ii", raw[:8])
            stride = 20
            if version < 2 or count < 20 or 16 + stride * count > len(raw):
                continue
            points = np.frombuffer(raw[16:16 + stride * count],
                                   dtype=[("p", "<f4", 3), ("d", "<f4"), ("i", "<i4")])["p"].astype(np.float64)
            report.info(f"Axe : {path.name} ({count} points)")
            return to_iso(points), "ai"
    raise SystemExit("Aucun fast_lane.ai / ideal_line.ai : impossible de construire la route. "
                     "Fournir l'axe avec --axis axe.csv (une ligne `x,y,z` par point, coordonnées AC, "
                     "dans le sens de course).")


def polyline_station(path, point):
    """Abscisse curviligne du point le plus proche sur la polyligne fermée `path`."""
    segment = np.diff(path[:, :2], axis=0)
    length = np.linalg.norm(segment, axis=1)
    cumulative = np.r_[0., np.cumsum(length)]
    relative = point[:2] - path[:-1, :2]
    t = np.clip(np.einsum("ij,ij->i", relative, segment) / np.maximum(length ** 2, 1e-12), 0, 1)
    distance = np.linalg.norm(relative - t[:, None] * segment, axis=1)
    i = int(np.argmin(distance))
    return cumulative[i] + t[i] * length[i], float(distance[i]), cumulative


def vec(values):
    return dict(zip("xyz", [round(float(v), 6) for v in values]))


def build_route(line, markers, ground, report, mode="auto"):
    path = np.asarray(line, dtype=np.float64)
    path = path[np.r_[True, np.linalg.norm(np.diff(path[:, :2], axis=0), axis=1) > 1e-3]]
    spacing = float(np.median(np.linalg.norm(np.diff(path[:, :2], axis=0), axis=1)))
    gap = float(np.linalg.norm(path[0, :2] - path[-1, :2]))
    closed = mode == "loop" or (mode == "auto" and gap < max(25.0, 5 * spacing))
    if closed and gap > 1e-3:
        path = np.vstack((path, path[:1]))
    report.info(f"Type de piste : {'circuit fermé' if closed else 'spéciale point à point'} "
                f"(écart début/fin de l'axe : {gap:.0f} m)")

    def gate(index, side):
        return markers.get(f"AC_TIME_{index}_{side}")

    def gate_center(index):
        left, right = gate(index, "L"), gate(index, "R")
        return None if left is None or right is None else (left + right) / 2

    start_center = gate_center(0)
    line_width = 15.0
    if start_center is not None:
        line_width = float(np.linalg.norm((gate(0, "L") - gate(0, "R"))[:2]))
    else:
        start_center = markers.get("AC_HOTLAP_START_0")
        if start_center is None:
            start_center = markers.get("AC_START_0")
        if start_center is None:
            start_center = path[0]
            report.warn("Aucun AC_TIME_0 ni AC_START : départ posé sur le premier point de l'axe.")
        else:
            report.warn("Ligne AC_TIME_0 absente : départ placé sur AC_START.")

    lead_in = LEAD_IN
    if not closed:
        # Il faut `lead_in` mètres de route avant la porte de départ : prolonge l'axe en ligne droite.
        start_station = polyline_station(path, start_center)[0]
        if start_station < lead_in:
            direction = path[1] - path[0]
            direction /= np.linalg.norm(direction[:2])
            extension = lead_in - start_station + 2.0
            path = np.vstack((path[0] - direction * extension, path))
            report.warn(f"Axe prolongé de {extension:.0f} m avant le départ (route avant la ligne absente).")
    _, _, cumulative = polyline_station(path, path[0])
    length = float(cumulative[-1])

    def point_at(distance):
        if closed:
            distance %= length
        return np.array([np.interp(distance, cumulative, path[:, k]) for k in range(3)])

    start_distance, off_axis, _ = polyline_station(path, start_center)
    if off_axis > max(line_width, 10):
        report.warn(f"La ligne de départ est à {off_axis:.1f} m de l'axe AI : vérifier visuellement.")

    gate_stations = {}
    for index in range(1, 32):
        center = gate_center(index)
        if center is None:
            continue
        station = polyline_station(path, center)[0]
        gate_stations[index] = lead_in + ((station - start_distance) % length if closed else station - start_distance)
    if closed:
        finish = round(lead_in + length, 4)
        checkpoints = sorted({round(c, 4) for c in gate_stations.values() if lead_in + 10 < c < finish - 10})
        fallback = [round(lead_in + length * f, 4) for f in (.2, .4, .6, .8)]
    else:
        ahead = {i: v for i, v in gate_stations.items() if v > lead_in + 10}
        if ahead:
            last = max(ahead, key=ahead.get)
            finish = round(ahead[last], 4)
            checkpoints = sorted({round(v, 4) for i, v in ahead.items() if i != last and v < finish - 10})
        else:
            finish = round(lead_in + (length - start_distance) - 1.0, 4)
            report.warn("Aucune porte d'arrivée AC_TIME_n : arrivée placée à la fin de l'axe AI.")
            checkpoints = []
        total = finish - lead_in
        # Porte d'arrivée présente sans porte intermédiaire : aucun passage.
        fallback = [] if ahead else [round(lead_in + total * f, 4) for f in (1 / 3, 2 / 3)]
    if not checkpoints and fallback:
        report.warn("Aucun AC_TIME_n intermédiaire : passages répartis également.")
        checkpoints = fallback
    widths = [np.linalg.norm((gate(i, "L") - gate(i, "R"))[:2]) for i in range(32)
              if gate(i, "L") is not None and gate(i, "R") is not None]
    half_width = max(7.5, math.ceil(float(np.median(widths)) / 2) if widths else 7.5)

    stations = sorted({0., 5., lead_in, *checkpoints, finish, *np.arange(SPACING, finish, SPACING)})

    def at(station):
        return point_at(start_distance + station - lead_in)

    frames, missing = [], 0
    for station in stations:
        point = at(station)
        height = ground.height(point[:2])
        if height is None:
            height, missing = float(point[2]), missing + 1
        delta = at(station + 4) - at(station - 4)
        forward = delta[:2] / max(np.linalg.norm(delta[:2]), 1e-9)
        frames.append({"station": round(float(station), 4), "center": vec((*point[:2], height)),
                       "forward": dict(zip("xy", np.round(forward, 6).tolist()))})
    if missing:
        report.warn(f"{missing} repères de route sans surface de contact (hauteur AI utilisée).")
    timing = {"spawnStationMeters": 5, "startStationMeters": lead_in, "checkpointsMeters": checkpoints,
              "finishStationMeters": finish, "gateHalfWidthMeters": half_width, "gateHalfHeightMeters": 4}
    report.info(f"{'Tour' if closed else 'Spéciale'} : {finish - lead_in:.1f} m, {len(checkpoints)} passages "
                f"intermédiaires, demi-largeur des portes {half_width} m")
    return {"frames": frames}, timing, closed


def build_obstacles(walls, orient_fn, report):
    panels = {}
    for _, _, triangles in walls:
        triangles = orient_fn(triangles)
        normal = np.cross(triangles[:, 1] - triangles[:, 0], triangles[:, 2] - triangles[:, 0])
        vertical = np.abs(normal[:, 2]) < .45 * np.maximum(np.linalg.norm(normal, axis=1), 1e-12)
        for face in triangles[vertical & (np.ptp(triangles[:, :, 2], axis=1) > .16)]:
            xy = np.rint(face[:, :2] * 100).astype(int)
            a, b = max(((0, 1), (1, 2), (0, 2)), key=lambda p: math.dist(xy[p[0]], xy[p[1]]))
            span = math.dist(xy[a], xy[b]) / 100
            if span < .28:
                continue
            low, high = face[:, 2].min(), face[:, 2].max()
            key = tuple(sorted((tuple(xy[a]), tuple(xy[b])))), round((low + high) / .8)
            prior = panels.get(key, (low, high))
            panels[key] = (min(low, prior[0]), max(high, prior[1]))
    obstacles = []
    for (endpoints, _), (low, high) in panels.items():
        a, b = np.array(endpoints, dtype=float) / 100
        span = np.linalg.norm(b - a)
        forward = (b - a) / span
        obstacles.append({"center": vec((*((a + b) / 2), (low + high) / 2)),
                          "right": vec((forward[1], -forward[0], 0)), "up": vec((0, 0, 1)),
                          "front": vec((*forward, 0)),
                          "halfSize": vec((WALL_HALF_THICKNESS, (high - low) / 2, span / 2 + .025))})
    report.info(f"Obstacles : {len(obstacles)} panneaux de mur")
    return obstacles


def write_terrain(path, triangles, materials, report):
    positions = triangles.reshape(-1, 3)
    _, first, inverse = np.unique(np.rint(positions * 1000).astype(int), axis=0,
                                  return_index=True, return_inverse=True)
    vertices = positions[first].astype("<f4")
    indices = inverse.reshape(-1, 3)
    a, b, c = vertices[indices].transpose(1, 0, 2)
    normal = np.cross(b - a, c - a)
    keep = (normal[:, 2] > 1e-7) & (np.einsum("ij,ij->i", normal, normal) >= 1e-14)
    records = np.empty(int(keep.sum()), dtype=[("vertices", "<i4", 3), ("material", "u1")])
    records["vertices"], records["material"] = indices[keep], materials[keep]
    data = np.zeros((len(vertices), 6), dtype="<f4")
    data[:, :3] = vertices
    with path.open("wb") as stream:
        stream.write(struct.pack("<5sii", b"\x04RST1", len(vertices), len(records)))
        stream.write(data.tobytes())
        stream.write(records.tobytes())
    report.info(f"Terrain : {len(vertices)} sommets soudés, {len(records)} faces")


def write_visual_glb(path, groups):
    """GLB (repère Godot) : un matériau uni par groupe. groups = [(couleur, triangles ISO)]."""
    chunks, views, accessors, primitives, materials = [], [], [], [], []

    def add_view(blob, target):
        offset = sum(len(c) for c in chunks)
        pad = (-len(blob)) % 4
        chunks.append(blob + b"\0" * pad)
        views.append({"buffer": 0, "byteOffset": offset, "byteLength": len(blob), "target": target})
        return len(views) - 1

    for color, triangles in groups:
        if not len(triangles):
            continue
        points = triangles.reshape(-1, 3)
        godot = np.stack((-points[:, 1], points[:, 2], -points[:, 0]), axis=-1)
        _, first, inverse = np.unique(np.rint(godot * 1000).astype(int), axis=0,
                                      return_index=True, return_inverse=True)
        vertices = godot[first].astype("<f4")
        indices = inverse.reshape(-1, 3).astype("<u4")
        # Les axes ISO -> Godot ont un déterminant +1 : l'orientation des faces est conservée.
        accessors.append({"bufferView": add_view(vertices.tobytes(), 34962), "componentType": 5126,
                          "count": len(vertices), "type": "VEC3",
                          "min": vertices.min(0).tolist(), "max": vertices.max(0).tolist()})
        # Normales lissées pondérées par l'aire : sans elles, Godot éclaire mal le maillage.
        face = np.cross(vertices[indices[:, 1]] - vertices[indices[:, 0]],
                        vertices[indices[:, 2]] - vertices[indices[:, 0]])
        normals = np.zeros((len(vertices), 3))
        for corner in range(3):
            np.add.at(normals, indices[:, corner], face)
        normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
        accessors.append({"bufferView": add_view(indices.tobytes(), 34963), "componentType": 5125,
                          "count": indices.size, "type": "SCALAR"})
        accessors.append({"bufferView": add_view(normals.astype("<f4").tobytes(), 34962), "componentType": 5126,
                          "count": len(normals), "type": "VEC3"})
        linear = [((c + .055) / 1.055) ** 2.4 for c in color]
        materials.append({"pbrMetallicRoughness": {"baseColorFactor": [*linear, 1], "metallicFactor": 0,
                                                   "roughnessFactor": .9}, "doubleSided": True})
        primitives.append({"attributes": {"POSITION": len(accessors) - 3, "NORMAL": len(accessors) - 1},
                           "indices": len(accessors) - 2,
                           "material": len(materials) - 1})
    blob = b"".join(chunks)
    document = {"asset": {"version": "2.0", "generator": "RacingGame import_ac_track.py"},
                "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0, "name": "stage"}],
                "meshes": [{"primitives": primitives}], "materials": materials, "accessors": accessors,
                "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}
    text = json.dumps(document, separators=(",", ":")).encode()
    text += b" " * ((-len(text)) % 4)
    with path.open("wb") as stream:
        stream.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + 8 + len(blob)))
        stream.write(struct.pack("<I4s", len(text), b"JSON") + text)
        stream.write(struct.pack("<I4s", len(blob), b"BIN\0") + blob)


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False, allow_nan=False) + "\n",
                    encoding="utf-8", newline="\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("track", type=Path, help="dossier du circuit AC (contient les .kn5)")
    parser.add_argument("--layout", default="", help="sous-dossier du layout (ex. trackday) ; vide = défaut")
    parser.add_argument("--list-layouts", action="store_true", help="liste les layouts du mod et s'arrête")
    parser.add_argument("--mode", choices=("auto", "loop", "point-to-point"), default="auto",
                        help="circuit fermé ou spéciale point à point (défaut : détecté d'après l'axe AI)")
    parser.add_argument("--axis", type=Path,
                        help="CSV x,y,z (coordonnées AC, sens de course) de l'axe de la route, "
                             "à défaut de fast_lane.ai")
    parser.add_argument("--id", help="identifiant du package (minuscules, chiffres, - _)")
    parser.add_argument("--name", help="nom affiché (défaut : ui_track.json)")
    parser.add_argument("--output", type=Path, help=f"dossier de sortie (défaut : {STAGES}/<id>)")
    parser.add_argument("--surface-map", type=Path,
                        help='JSON {"CLE": ["Asphalt"|"Grass"|..., priorité]} pour surcharger la table')
    parser.add_argument("--visual-glb", type=Path, help="GLB visuel déjà exporté (repère Godot) : remplace l'export automatique")
    parser.add_argument("--no-textures", action="store_true",
                        help="n'exporte pas le décor KN5 : visuel = maillage physique coloré par surface")
    parser.add_argument("--max-texture", type=int, default=0,
                        help="côté maximal des textures exportées, en pixels (défaut 0 : taille d'origine)")
    parser.add_argument("--report", type=Path,
                        help="écrit un rapport JSON (mode, avertissements, comptes, durées) après un import réussi")
    parser.add_argument("--exclude", default="",
                        help="regex sur le nom de fichier des .kn5 à écarter (contact et visuel), insensible à la casse")
    parser.add_argument("--visual-keep-physical", default="", metavar="REGEX",
                        help="regex sur le nom des maillages physiques à garder dans le GLB visuel "
                             "(visibles, matériau autre que NULL), insensible à la casse ; défaut : tous écartés")
    parser.add_argument("--tire-follows-slope", action="store_true",
                        help='écrit "tirePatchFollowsSlope": true dans stage.json (pneu suit la pente)')
    args = parser.parse_args()
    started = time.perf_counter()

    track = args.track.resolve()
    if not track.is_dir():
        raise SystemExit(f"Dossier introuvable : {track}")
    layout = args.layout
    if args.list_layouts:
        print("\n".join(list_layouts(track)) or "(layout unique : data/ à la racine)")
        return
    stage_id = args.id or re.sub(r"[^a-z0-9_-]+", "_", track.name.lower()).strip("_") or "ac_track"
    if not re.fullmatch(r"[a-z0-9_-]+", stage_id):
        raise SystemExit("L'identifiant doit contenir uniquement minuscules ASCII, chiffres, - et _.")
    destination = args.output or STAGES / stage_id
    report = Report()

    data_dir, ai_dir, models_ini, ui_dir, layout = find_layout(track, layout, report)
    models = model_files(track, models_ini, report, args.exclude or None)
    if not models:
        raise SystemExit(f"Aucun .kn5 trouvé via {models_ini.name}.")
    overrides = json.loads(args.surface_map.read_text("utf-8")) if args.surface_map else None
    table, mapping = load_surfaces(data_dir, overrides, report)

    pieces, walls, markers, unknown, dropped = collect_geometry(models, table, mapping, report)
    if not pieces:
        raise SystemExit("Aucun maillage physique (noms `1ROAD…`, `1GRASS…`) dans les .kn5 du layout.")
    roads = [t for key, _, t in pieces if mapping.get(key, (0, 0))[0] == ASPHALT]
    flip, fix = orient(np.concatenate(roads) if roads else pieces[0][2])
    report.info(f"Orientation des faces : {'inversée' if flip else 'conservée'}")

    pieces.sort(key=lambda p: classify(p[0], table, mapping, {})[1])
    contact = [(classify(key, table, mapping, {})[0], fix(tri)) for key, _, tri in pieces]
    triangles = np.concatenate([tri for _, tri in contact])
    materials = np.concatenate([np.full(len(tri), material, dtype=np.uint8) for material, tri in contact])
    counts = {MATERIAL_NAMES[m]: int((materials == m).sum()) for m in sorted(set(materials.tolist()))}
    report.info(f"Faces de contact : {counts}")

    drivable = triangles[np.isin(materials, (ASPHALT, CURB))]
    ground = SurfaceIndex(drivable)
    line, _ = ai_line(ai_dir, data_dir, report, args.axis)
    route, timing, closed = build_route(line, markers, ground, report, args.mode)
    obstacles = build_obstacles(walls, fix, report)

    destination.mkdir(parents=True, exist_ok=True)
    write_terrain(destination / "terrain.bin", triangles, materials, report)
    write_json(destination / "route.json", route)
    profile = road_profile(pieces, table, mapping, route, triangles, materials, report)
    profile_file = destination / "road_profile.json"
    if profile:
        write_json(profile_file, profile)
    else:
        profile_file.unlink(missing_ok=True)
    with (destination / "obstacles.json").open("w", encoding="utf-8", newline="\n") as stream:
        stream.write("[\n  " + ",\n  ".join(json.dumps(box) for box in obstacles) + "\n]\n")
    geometry_seconds = time.perf_counter() - started

    visual_started = time.perf_counter()
    visual = None
    if args.visual_glb:
        visual = args.visual_glb.name
        shutil.copyfile(args.visual_glb, destination / visual)
    elif not args.no_textures:
        visual = f"{stage_id}.glb"
        count = export_textured_glb(models, track, destination / visual,
                                    lambda name: keep_physical(name, table, mapping), args.max_texture, report,
                                    args.visual_keep_physical or None)
        if count:
            for stale in (f"{stage_id}_surfaces.glb", f"{stage_id}_surfaces.glb.import"):
                (destination / stale).unlink(missing_ok=True)
        else:
            report.warn("Aucun maillage visuel exportable dans les .kn5 du layout.")
            visual = None
    if visual is None:
        visual = f"{stage_id}_surfaces.glb"
        groups = [(MATERIAL_COLORS[m], triangles[materials == m]) for m in range(8)]
        # Les `1WALL` d'AC sont des parois de collision invisibles (souvent 20 m de haut) :
        # elles restent dans obstacles.json mais ne sont pas dessinées.
        write_visual_glb(destination / visual, groups)
        report.warn("Visuel : maillage physique coloré par surface (pas de textures AC).")
    visual_seconds = time.perf_counter() - visual_started

    info = {}
    ui_file = ui_dir / "ui_track.json"
    if ui_file.exists():
        try:
            info = json.loads(ui_file.read_text("utf-8-sig"))
        except json.JSONDecodeError:
            report.warn("ui_track.json illisible (JSON non standard).")
    name = args.name or info.get("name") or track.name
    stage = {
        "schemaVersion": 1, "displayName": name, "route": "route.json", "terrain": "terrain.bin",
        "visual": visual, "obstacles": "obstacles.json", "preferEarlierTerrainTriangles": True,
        "timing": timing}
    if args.tire_follows_slope:
        stage["tirePatchFollowsSlope"] = True
    write_json(destination / "stage.json", stage)
    write_json(destination / "attribution.json", {
        "title": name, "author": info.get("author", "inconnu"), "source": "Assetto Corsa (mod importé)",
        "license": "À vérifier : conditions de redistribution du mod d'origine",
        "country": info.get("country", ""), "length": info.get("length", "")})
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        write_json(args.report, {
            "schema": 1, "id": stage_id, "layout": layout, "mode": "loop" if closed else "point-to-point",
            "warnings": report.warnings, "unknownSurfaceKeys": unknown, "droppedMeshKeys": dropped,
            "contactFaces": counts, "obstacles": len(obstacles),
            "routeLengthMeters": route["frames"][-1]["station"], "timing": timing,
            "visual": visual, "visualBytes": (destination / visual).stat().st_size,
            "terrainBytes": (destination / "terrain.bin").stat().st_size,
            "seconds": {"geometry": round(geometry_seconds, 3), "visual": round(visual_seconds, 3),
                        "total": round(time.perf_counter() - started, 3)}})
    report.info(f"Package écrit dans {destination}")
    if report.warnings:
        report.info(f"{len(report.warnings)} avertissement(s) à examiner avant de jouer.")


if __name__ == "__main__":
    main()
