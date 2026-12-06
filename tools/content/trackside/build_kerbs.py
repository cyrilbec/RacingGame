"""Relevé des vibreurs d'un lot : écrit content/stages/<id>/kerbs.json (contrat-profil.md).

python -I tools/content/trackside/build_kerbs.py --stage content/stages/sebring --lot tools/content/trackside/lots/sebring.json
"""
import argparse
import heapq
import json
import re
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools" / "content"))
sys.path.insert(0, str(ROOT / "tools" / "content" / "road_uv"))
sys.path.insert(0, str(ROOT / "tools" / "content" / "trackside"))
from glb_geometry import GlbGeometry, SurfaceIndex  # noqa: E402
import glb_edit  # noqa: E402
from road_projection import RoadFrames, project  # noqa: E402

SLICE = 0.5
SMOOTH_PASSES = 2
RESAMPLE = 0.75  # pas des points de la bande, sous la limite de 1 m du champ C#
SMOOTH_ROWS = 15  # tranches lissées sur 7,5 m : coude entre points < 3 degrés
MIN_LENGTH = 1.5
MIN_HALF_WIDTH = 0.10  # en dessous, liseré de triangles sans largeur de vibreur : la bande n'a pas de dents à poser
MAX_SPACING = 0.99  # marge pour l'arrondi à 1 mm des points : le champ C# refuse plus de 1 m
CELL = 0.05  # maille de la rastérisation d'une composante (axe propre)
AXIS_BIN = 1.0  # pas des points de l'axe propre (distance géodésique)
MAX_TURN = 2.8  # degrés entre deux segments d'une bande à axe propre (limite du relevé : 3)


def tooth_mask(tris, uv, frames, lot, material=None):
    """Triangles de dents du lot : station du centre dans le lot et v (mod 1) dans la bande des dents.

    `teethU` / `teethV` : une bande, une liste de bandes, ou (par matériau, quand les textures diffèrent) un dict matériau -> bandes."""
    st, _, _ = project(tris.mean(axis=1), frames)
    mask = (st >= lot["stationStart"]) & (st <= lot["stationEnd"])
    for key, axis in (("teethU", 0), ("teethV", 1)):
        bands = lot["kerbs"].get(key)
        if isinstance(bands, dict):
            bands = bands.get(material)
        if bands is None:
            continue
        if len(bands) == 0:  # liste vide : aucune dent sur ce matériau
            return np.zeros(len(tris), dtype=bool)
        if not isinstance(bands[0], list):  # une bande [min, max] ou une liste de bandes
            bands = [bands]
        coord = np.mod(uv[:, :, axis].mean(axis=1), 1.0)
        mask &= np.any([(coord >= lo) & (coord <= hi) for lo, hi in bands], axis=0)
    return mask


def find_components(triangles):
    """Composantes connexes de triangles (sommets confondus à 1 cm) : tableau d'étiquettes."""
    keys = np.rint(triangles.reshape(-1, 3) * 100).astype(np.int64)
    _, ids = np.unique(keys, axis=0, return_inverse=True)
    ids = ids.reshape(-1, 3)
    parent = np.arange(ids.max() + 1 if len(ids) else 0)

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for a, b, c in ids:
        for x, y in ((a, b), (a, c)):
            rx, ry = find(x), find(y)
            if rx != ry:
                parent[rx] = ry
    return np.array([find(a) for a in ids[:, 0]])


def road_point(frames, station, offset):
    """Point ISO (x, y) à `station` et `offset` (positif à gauche), normale (-ty, tx)."""
    f = frames.frames
    x = np.interp(station, f[:, 0], f[:, 1])
    y = np.interp(station, f[:, 0], f[:, 2])
    i = np.clip(np.searchsorted(f[:, 0], station) - 1, 0, len(f) - 2)
    t = f[i + 1, 1:3] - f[i, 1:3]
    t = t / np.linalg.norm(t)
    return np.array([x - t[1] * offset, y + t[0] * offset])


def smooth(values, window=SMOOTH_ROWS):
    """Moyenne glissante centrée (bords : fenêtre réduite) : retire le bruit de découpe en tranches du bord des bandes."""
    out = np.empty(len(values))
    half = window // 2
    for i in range(len(values)):
        out[i] = values[max(0, i - half):i + half + 1].mean()
    return out


def smooth_open(values, window=5):
    """Moyenne glissante d'un tracé ouvert : bords prolongés par symétrie centrale, extrémités et pente conservées."""
    k = window // 2
    if len(values) <= k:
        return values.copy()
    padded = np.concatenate([2 * values[0] - values[k:0:-1], values, 2 * values[-1] - values[-2:-k - 2:-1]])
    return np.convolve(padded, np.ones(window) / window, mode="valid")


def raster_cells(tris):
    """Cellules (ix, iy) de CELL dont le centre tombe dans un triangle (plan XY)."""
    found = []
    for tri in tris[:, :, :2]:
        lo, hi = np.floor(tri.min(axis=0) / CELL).astype(int), np.floor(tri.max(axis=0) / CELL).astype(int)
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        cells = np.stack([gx.ravel(), gy.ravel()], axis=1)
        a, b, c = tri
        u, v, w = b - a, c - a, (cells + 0.5) * CELL - a
        den = u[0] * v[1] - u[1] * v[0]
        if abs(den) < 1e-12:
            continue
        wb = (w[:, 0] * v[1] - w[:, 1] * v[0]) / den
        wc = (u[0] * w[:, 1] - u[1] * w[:, 0]) / den
        found.append(cells[(wb >= -0.02) & (wc >= -0.02) & (wb + wc <= 1.02)])
    return np.unique(np.concatenate(found), axis=0)


def geodesic(cells, start):
    """Distance (m) de chaque cellule à la cellule `start`, par les voisines (16 directions) ; inf hors d'atteinte."""
    index = {(int(x), int(y)): i for i, (x, y) in enumerate(cells)}
    steps = [(dx, dy, CELL * float(np.hypot(dx, dy))) for dx in range(-2, 3) for dy in range(-2, 3)
             if np.gcd(dx, dy) == 1]
    dist = np.full(len(cells), np.inf)
    dist[start] = 0.0
    heap = [(0.0, start)]
    while heap:
        d, i = heapq.heappop(heap)
        if d > dist[i]:
            continue
        x, y = int(cells[i, 0]), int(cells[i, 1])
        for dx, dy, step in steps:
            j = index.get((x + dx, y + dy))
            if j is not None and d + step < dist[j]:
                dist[j] = d + step
                heapq.heappush(heap, (d + step, j))
    return dist


def component_frames(tris, road):
    """Repères (station, x, y, 0) de l'axe propre d'une composante, orientés dans le sens de la route, prolongés aux bouts.

    Les vibreurs en travers de la route (sorties de virage, chicanes) ne se découpent pas selon la station."""
    cells = raster_cells(tris)
    first = geodesic(cells, 0)
    a = int(np.argmax(np.where(np.isfinite(first), first, -1)))
    from_a = geodesic(cells, a)
    b = int(np.argmax(np.where(np.isfinite(from_a), from_a, -1)))
    from_b = geodesic(cells, b)
    reached = np.isfinite(from_a)
    coordinate = (from_a[reached] - from_b[reached]) / 2
    centers = (cells[reached] + 0.5) * CELL
    count = max(2, int(round((coordinate.max() - coordinate.min()) / AXIS_BIN)))
    edges = np.linspace(coordinate.min(), coordinate.max() + 1e-9, count + 1)
    bins = np.clip(np.searchsorted(edges, coordinate, side="right") - 1, 0, count - 1)
    axis = np.array([centers[bins == k].mean(axis=0) for k in range(count) if (bins == k).any()])
    if len(axis) > 4:
        axis = np.stack([smooth_open(axis[:, 0]), smooth_open(axis[:, 1])], axis=1)
    station, _, _ = project(np.column_stack([axis[[0, -1]], np.zeros(2)]), road)
    if station[1] < station[0]:
        axis = axis[::-1]
    head = (axis[0] - axis[min(2, len(axis) - 1)])
    tail = (axis[-1] - axis[max(-3, -len(axis))])
    if np.linalg.norm(head) < 1e-9 or np.linalg.norm(tail) < 1e-9:  # composante réduite à un point : pas d'axe
        return None
    axis = np.vstack([axis[0] + 3 * head / np.linalg.norm(head), axis, axis[-1] + 3 * tail / np.linalg.norm(tail)])
    arc = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(axis, axis=0), axis=1))])
    fine = np.linspace(0.0, arc[-1], int(np.ceil(arc[-1] / 0.25)) + 1)
    x, y = np.interp(fine, arc, axis[:, 0]), np.interp(fine, arc, axis[:, 1])
    return RoadFrames({"stage": road.stage if hasattr(road, "stage") else "", "roadLengthMeters": float(fine[-1]),
                       "closed": False, "halfWidthMeters": 10.0, "glbToIso": list(np.eye(4).ravel()),
                       "frames": [[s, px, py, 0.0] for s, px, py in zip(fine, x, y)], "checks": []})


def max_turn(points):
    """Plus grand angle (degrés) entre deux segments consécutifs."""
    seg = np.diff(points, axis=0)
    if len(seg) < 2:
        return 0.0
    heading = np.unwrap(np.arctan2(seg[:, 1], seg[:, 0]))
    return float(np.degrees(np.abs(np.diff(heading)).max()))


def fit_curve(s, xy, trust, grid, window):
    """Régression locale du 2e degré (poids tricube de demi-fenêtre `window`) : lisse sans rentrer dans les courbes."""
    out = np.empty((len(grid), 2))
    for i, g in enumerate(grid):
        t = s - g
        reach = max(window, np.sort(np.abs(t))[min(5, len(t) - 1)] * 1.01)
        w = np.clip(1.0 - np.abs(t / reach) ** 3, 0.0, None) ** 3 * trust
        basis = np.stack([np.ones_like(t), t, t * t], axis=1) * np.sqrt(w)[:, None]
        out[i] = np.linalg.lstsq(basis, xy * np.sqrt(w)[:, None], rcond=None)[0][0]
    return out


def own_axis_strips(tris, road):
    """Bande d'une composante découpée selon son propre axe. Retourne [(points, demi-largeur, longueur)] ou []."""
    frames = component_frames(tris, road)
    if frames is None:
        return []
    cells = (raster_cells(tris) + 0.5) * CELL
    station, offset, _ = project(np.column_stack([cells, np.zeros(len(cells))]), frames)
    lo, hi = station.min(), station.max()
    count = max(1, int(np.ceil((hi - lo) / SLICE)))
    index = np.clip(((station - lo) / SLICE).astype(int), 0, count - 1)
    rows = []  # station, offset milieu, demi-étendue
    for k in range(count):
        mask = index == k
        if mask.any():
            low, high = offset[mask].min(), offset[mask].max()
            rows.append((station[mask].mean(), (low + high) / 2, (high - low + CELL) / 2))
    rows = np.array(rows)
    if len(rows) < 3:
        return []
    trust = np.clip(rows[:, 2] / np.median(rows[:, 2]), 0.05, 1.0) ** 4  # bouts en biseau : milieu peu fiable
    raw = np.array([road_point(frames, s, o) for s, o, _ in rows])
    arc = rows[:, 0] - lo
    total = float(hi - lo)
    for window in (2.5, 3.0, 4.0, 5.0, 6.0, 8.0, 12.0):
        for spacing in (RESAMPLE, 0.55, 0.4, 0.25, 0.15, 0.1):
            pts = np.round(fit_curve(arc, raw, trust, np.linspace(0.0, total, max(2, int(np.ceil(total / spacing)) + 1)), window), 3)
            if max_turn(pts) <= MAX_TURN:
                break
        if max_turn(pts) <= MAX_TURN:
            break
    if max_turn(pts) > MAX_TURN:  # axe propre non lissable (composante lacunaire) : découpe selon l'axe de la route
        return [s for s in strips_from_component(tris, road, 0) if max_turn(s[0]) <= MAX_TURN]
    steps = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    length = float(steps.sum())
    half = len(cells) * CELL * CELL / (2 * length)  # largeur moyenne : surface des bandes = surface identifiée
    if length < MIN_LENGTH or half < MIN_HALF_WIDTH or steps.max() > MAX_SPACING:
        return []
    return [(pts, half, length)]


def strips_from_component(tris, frames, label):
    """tris : (n, 3, 3) ISO. Retourne une liste de (points, demi-largeur, longueur)."""
    n = len(tris)
    vertices = tris.reshape(-1, 3)
    station, offset, _ = project(vertices, frames)
    station = station.reshape(n, 3)
    offset = offset.reshape(n, 3)
    centers = station.mean(axis=1)
    smin, smax = station.min(), station.max()
    count = max(1, int(np.ceil((smax - smin) / SLICE)))
    index = np.clip(((centers - smin) / SLICE).astype(int), 0, count - 1)
    rows = []  # station, offset milieu, demi-étendue
    for k in range(count):
        mask = index == k
        if not mask.any():
            continue
        lo, hi = offset[mask].min(), offset[mask].max()
        rows.append((station[mask].mean(), (lo + hi) / 2, (hi - lo) / 2))
    if not rows:
        return []
    rows = np.array(rows)
    rows[0, 0], rows[-1, 0] = smin, smax
    raw = [road_point(frames, s, o) for s, o, _ in rows]
    pieces, current = [], [0]
    for i in range(1, len(rows)):
        if np.linalg.norm(raw[i] - raw[i - 1]) > MAX_SPACING:
            pieces.append(current)
            current = []
        current.append(i)
    pieces.append(current)
    result = []
    for piece in pieces:
        if len(piece) < 2:
            continue
        part = rows[piece]
        if len(part) > 2:  # lissage puis rééchantillonnage à pas d'arc régulier : coude entre points < 3 degrés
            part = part.copy()
            part[:, 1], part[:, 2] = smooth(part[:, 1]), smooth(part[:, 2])
            pts = np.array([road_point(frames, s, o) for s, o, _ in part])
            arc = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])
            grid = np.linspace(0.0, arc[-1], max(2, int(np.ceil(arc[-1] / RESAMPLE)) + 1))
            pts = np.stack([np.interp(grid, arc, pts[:, 0]), np.interp(grid, arc, pts[:, 1])], axis=1)
            for _ in range(SMOOTH_PASSES):  # lissage du tracé lui-même, extrémités fixes
                pts = np.stack([smooth_open(pts[:, 0]), smooth_open(pts[:, 1])], axis=1)
            part = np.column_stack([np.zeros(len(pts)), np.zeros(len(pts)), np.interp(grid, arc, part[:, 2])])
        else:
            pts = np.array([road_point(frames, s, o) for s, o, _ in part])
        length = float(np.linalg.norm(np.diff(pts, axis=0), axis=1).sum())
        half = float(np.median(part[:, 2]))
        if length < MIN_LENGTH or half < MIN_HALF_WIDTH:
            continue
        result.append((pts, half, length))
    return result


def strip_coverage(tris, strips):
    """Part de la surface identifiée (cellules de CELL) située à moins d'une demi-largeur d'une bande."""
    cells = (raster_cells(tris) + 0.5) * CELL
    covered = np.zeros(len(cells), dtype=bool)
    for pts, half, _ in strips:
        a, seg = pts[:-1], np.diff(pts, axis=0)
        near = np.flatnonzero(((cells >= pts.min(axis=0) - half) & (cells <= pts.max(axis=0) + half)).all(axis=1))
        rel = cells[near, None, :] - a[None]
        t = np.clip((rel * seg[None]).sum(axis=2) / (seg * seg).sum(axis=1)[None], 0.0, 1.0)
        covered[near] |= np.linalg.norm(rel - seg[None] * t[:, :, None], axis=2).min(axis=1) <= half
    return float(covered.mean())


def read_terrain(path, lo, hi):
    """Triangles ISO de terrain.bin dont la boîte XY touche [lo, hi]."""
    data = path.read_bytes()
    if data[0] != 4 or struct.unpack_from("<I", data, 1)[0] != 0x31545352:
        raise ValueError("terrain.bin : en-tête RST1 attendu")
    vc, fc = struct.unpack_from("<ii", data, 5)
    v = np.frombuffer(data, dtype="<f4", count=vc * 6, offset=13).reshape(vc, 6)[:, :3]
    faces = np.frombuffer(data, dtype=np.dtype([("i", "<i4", 3), ("m", "u1")]), count=fc, offset=13 + 24 * vc)["i"]
    tris = v[faces].astype(np.float64)
    keep = ((tris[:, :, :2].max(axis=1) >= lo) & (tris[:, :, :2].min(axis=1) <= hi)).all(axis=1)
    return tris[keep]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True, type=Path)
    parser.add_argument("--lot", required=True, type=Path)
    parser.add_argument("--frames", type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()

    lot = json.loads(args.lot.read_text(encoding="utf-8"))
    if "kerbs" not in lot:
        print("lot sans clé kerbs : aucun vibreur, kerbs.json non écrit")
        return
    stage = args.stage if args.stage.is_absolute() else ROOT / args.stage
    frames_path = args.frames or ROOT / "artifacts" / "road-uv" / lot["stage"] / "road_frames.json"
    if not frames_path.exists():
        sys.exit(f"Repères absents : {frames_path} (dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames {lot['stage']} {frames_path})")
    frames = RoadFrames.load(frames_path)
    glb = GlbGeometry(next(stage.glob("*.glb")), prepare=glb_edit.original_state)  # état d'origine, même GLB modifié

    materials = lot["kerbs"]["material"]
    materials = [materials] if isinstance(materials, str) else list(materials)
    node_pattern = re.compile(lot["kerbs"]["nodes"]) if "nodes" in lot["kerbs"] else None  # facultatif : noms de nœuds retenus
    kept = []
    for index, (node, _) in glb.mesh_nodes.items():
        if node_pattern and not node_pattern.search(node.get("name", "")):
            continue
        for material, tris, uv in glb.parts(index, with_uv=True):
            if material not in materials or len(tris) == 0:
                continue
            tris = tris.astype(np.float64)
            kept.append(tris[tooth_mask(tris, uv, frames, lot, material)])
    tris = np.concatenate(kept) if kept else np.empty((0, 3, 3))
    print(f"triangles de dents dans le lot : {len(tris)}")
    labels = find_components(tris)

    strips = []
    tilt_of = {}  # id(points) -> dévers de la composante (degrés)
    own_axis = lot["kerbs"].get("axis", "road") == "component"
    for label in np.unique(labels):
        comp = tris[labels == label]
        normal = np.cross(comp[:, 1] - comp[:, 0], comp[:, 2] - comp[:, 0])
        tilt = float(np.degrees(np.arccos(np.clip(np.median(np.abs(normal[:, 2]) / np.maximum(np.linalg.norm(normal, axis=1), 1e-12)), 0, 1))))
        for pts, half, length in own_axis_strips(comp, frames) if own_axis else strips_from_component(comp, frames, label):
            strips.append((pts, half, length))
            tilt_of[id(pts)] = tilt
    strips.sort(key=lambda s: project(s[0][:1], frames)[0][0])
    entries = []
    for i, (pts, half, length) in enumerate(strips):
        station = float(project(pts[:1], frames)[0][0])
        entries.append({"id": f"s{int(round(station))}{chr(97 + i % 26)}{i}", "halfWidthMeters": round(half, 3),
                        "pitchMeters": lot["pitchMeters"], "heightMeters": lot["heightMeters"], "phaseMeters": 0.0,
                        "points": [[round(float(x), 3), round(float(y), 3)] for x, y in pts]})
    out = args.out or stage / "kerbs.json"
    out.write_text(json.dumps({"schemaVersion": 1, "strips": entries}, separators=(",", ":")) + "\n", encoding="utf-8")

    total = sum(s[2] for s in strips)
    area = sum(2 * s[1] * s[2] for s in strips)
    mesh_area = 0.5 * np.linalg.norm(np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]), axis=1).sum() if len(tris) else 0
    print("coude par bande (degrés) : " + " ".join(f"{max_turn(s[0]):.1f}" for s in strips))
    print(f"coude maximal : {max(max_turn(s[0]) for s in strips):.2f} degrés" if strips else "aucune bande")
    print(f"bandes : {len(strips)}, longueur : {total:.1f} m, surface (2·demi-largeur·longueur) : {area:.1f} m², surface des triangles : {mesh_area:.1f} m²")

    if own_axis:
        print(f"surface identifiée couverte par les bandes : {100 * strip_coverage(tris, strips):.1f} %")
    if mesh_area:
        print(f"surface des bandes / surface des triangles : {100 * area / mesh_area:.1f} %")
    banked = [s for s in strips if tilt_of[id(s[0])] > 10.0]
    flat = [s for s in strips if tilt_of[id(s[0])] <= 10.0]
    print(f"bandes en dévers > 10° : {len(banked)} ({sum(s[2] for s in banked):.1f} m, {sum(2 * s[1] * s[2] for s in banked):.1f} m²) ; "
          f"autres : {len(flat)} ({sum(s[2] for s in flat):.1f} m, {sum(2 * s[1] * s[2] for s in flat):.1f} m²)")
    axis = np.concatenate([s[0] for s in strips])
    index = SurfaceIndex(tris)
    terrain = SurfaceIndex(read_terrain(stage / "terrain.bin", axis.min(axis=0) - 2, axis.max(axis=0) + 2))
    gaps, missing = [], 0
    for p in axis:
        _, g = index.hits(p)
        _, t = terrain.hits(p)
        if len(g) and len(t):
            gaps.append(abs(g.max() - t.max()))
        else:
            missing += 1
    gaps = np.array(gaps) * 1000
    if len(gaps):
        print(f"écart vertical GLB / terrain.bin : médiane {np.median(gaps):.2f} mm, p95 {np.percentile(gaps, 95):.2f} mm "
              f"({len(gaps)} points, {missing} sans triangle)")
    print(f"écrit : {out}")


if __name__ == "__main__":
    main()
