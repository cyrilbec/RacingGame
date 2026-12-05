"""Relevé des joints de dalles béton : écrit slabs.json et les rubans `joint` de ribbons.json (contrat-dalles.md, contrat-rubans.md).

python -I tools/content/trackside/build_slabs.py --stage content/stages/sebring --frames artifacts/road-uv/sebring/road_frames.json
"""
import argparse
import json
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

MATERIALS = ("ac_ml_7", "ac_ml_11", "ac_ml_19", "ac_ml_28")
SEED = 20261205
LINE_THRESHOLD = 8.0  # creux de luminance (niveaux sur 255) sous la médiane locale : en dessous, fissures et damier
MIN_ANGLE_COS = float(np.cos(np.radians(45.0)))  # joint gardé s'il coupe la tangente à plus de 45°
MAX_SPACING = 0.99  # le champ C# refuse plus de 1 m entre deux points
GAP = 2.0  # trou de maillage au-delà duquel le joint est coupé
MIN_LENGTH = 2.0
DEDUPE = 0.03
RELAX_METERS = 2.0
RIBBON_WIDTH = 0.025
MIN_JOINTS = 50


def detect_lines(gray, axis):
    """Positions (fraction 0..1 de la texture, sous-pixel) des lignes sombres. axis 0 : colonnes (u), 1 : lignes (v)."""
    profile = gray.mean(axis=axis)
    n = len(profile)
    k = max(3, n // 100) | 1
    half = k // 2
    padded = np.concatenate([profile[-half:], profile, profile[:half]])
    windows = np.lib.stride_tricks.sliding_window_view(padded, k)
    depth = profile - np.median(windows, axis=1)
    found = []
    for i in range(n):
        if depth[i] >= -LINE_THRESHOLD:
            continue
        around = [depth[(i + j) % n] for j in range(-6, 7)]
        if depth[i] > min(around):
            continue
        a, b, c = profile[(i - 1) % n], profile[i], profile[(i + 1) % n]
        denominator = a - 2 * b + c
        shift = 0.5 * (a - c) / denominator if denominator > 1e-9 else 0.0
        found.append(((i + float(np.clip(shift, -1, 1)) + 0.5) / n) % 1.0)  # centre de pixel
    merged = []
    for value in sorted(found):
        if merged and value - merged[-1] < 0.01:
            continue
        merged.append(value)
    if len(merged) > 1 and merged[0] + 1.0 - merged[-1] < 0.01:
        merged.pop()
    return merged


def line_segments(tris, uv, axis, value):
    """Segments de la ligne `axis` = `value` (UV) dans chaque triangle : (xy0, xy1, w0, w1, index) ; w : autre coordonnée UV."""
    s = uv[:, :, axis] - value
    other = uv[:, :, 1 - axis]
    below = s < 0
    ids, pts, ws = [], [], []
    for a, b in ((0, 1), (1, 2), (2, 0)):
        crossing = below[:, a] != below[:, b]
        ids.append(crossing)
        t = np.where(crossing, s[:, a] / np.where(crossing, s[:, a] - s[:, b], 1.0), 0.0)
        pts.append(tris[:, a, :2] + (tris[:, b, :2] - tris[:, a, :2]) * t[:, None])
        ws.append(other[:, a] + (other[:, b] - other[:, a]) * t)
    mask = np.stack(ids, axis=1)
    keep = np.nonzero(mask.sum(axis=1) == 2)[0]
    if len(keep) == 0:
        empty = np.empty((0, 2))
        return empty, empty, np.empty(0), np.empty(0), keep
    order = np.argsort(~mask[keep], axis=1, kind="stable")[:, :2]
    pts, ws = np.stack(pts, axis=1)[keep], np.stack(ws, axis=1)[keep]
    rows = np.arange(len(keep))
    return (pts[rows, order[:, 0]], pts[rows, order[:, 1]], ws[rows, order[:, 0]], ws[rows, order[:, 1]], keep)


def tangents(frames, stations):
    f = frames.frames
    i = np.clip(np.searchsorted(f[:, 0], stations) - 1, 0, len(f) - 2)
    t = f[i + 1, 1:3] - f[i, 1:3]
    return t / np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)


def gather_lines(tris, uv, frames, lines):
    """Segments transverses de toutes les lignes `lines` = {axis: [fractions]} : dict (axis, index, k) -> liste de tableaux (n, 6)."""
    groups = {}
    for axis, fractions in lines.items():
        low, high = uv[:, :, axis].min(axis=1), uv[:, :, axis].max(axis=1)
        for index, c in enumerate(fractions):
            first = np.ceil(low - c).astype(np.int64)
            counts = np.maximum(0, np.floor(high - c).astype(np.int64) - first + 1)
            if counts.sum() == 0:
                continue
            owner = np.repeat(np.arange(len(tris)), counts)
            k = first[owner] + (np.arange(len(owner)) - np.repeat(np.cumsum(counts) - counts, counts))
            for kk in np.unique(k):
                sel = owner[k == kk]
                p0, p1, w0, w1, kept = line_segments(tris[sel], uv[sel], axis, c + kk)
                if len(kept) == 0:
                    continue
                direction = p1 - p0
                length = np.linalg.norm(direction, axis=1)
                station, _, _ = project((p0 + p1) / 2, frames)
                cosine = np.abs((direction * tangents(frames, station)).sum(axis=1)) / np.maximum(length, 1e-9)
                good = (length > 1e-4) & (cosine < MIN_ANGLE_COS)
                if good.any():
                    groups[(axis, index, int(kk))] = np.column_stack([p0[good], p1[good], w0[good], w1[good]])
    return groups


def chain(segments):
    """Un ou plusieurs tracés (points (n, 2), w (n)) à partir des segments d'une même ligne (tri par axe principal)."""
    pts = np.concatenate([segments[:, 0:2], segments[:, 2:4]])
    ws = np.concatenate([segments[:, 4], segments[:, 5]])
    centered = pts - pts.mean(axis=0)
    axis = np.linalg.svd(centered, full_matrices=False)[2][0]
    order = np.argsort(centered @ axis)
    pts, ws = pts[order], ws[order]
    keep = [0]
    for i in range(1, len(pts)):
        if np.linalg.norm(pts[i] - pts[keep[-1]]) >= DEDUPE:
            keep.append(i)
    pts, ws = pts[keep], ws[keep]
    pieces, start = [], 0
    for i in range(1, len(pts) + 1):
        if i == len(pts) or np.linalg.norm(pts[i] - pts[i - 1]) > GAP:
            if i - start >= 2:
                pieces.append((pts[start:i], ws[start:i]))
            start = i
    return pieces


def densify(pts, ws):
    """Insère des points pour que l'espacement reste sous MAX_SPACING."""
    out_p, out_w = [pts[0]], [ws[0]]
    for i in range(1, len(pts)):
        gap = np.linalg.norm(pts[i] - pts[i - 1])
        parts = max(1, int(np.ceil(gap / MAX_SPACING)))
        for j in range(1, parts + 1):
            t = j / parts
            out_p.append(pts[i - 1] + (pts[i] - pts[i - 1]) * t)
            out_w.append(ws[i - 1] + (ws[i] - ws[i - 1]) * t)
    return np.array(out_p), np.array(out_w)


def orient(pts, frames):
    """Ordre des points tel que la normale (-ty, tx) pointe dans le sens de roulage."""
    d = pts[-1] - pts[0]
    station, _, _ = project(pts[len(pts) // 2][None], frames)
    tangent = tangents(frames, station)[0]
    normal = np.array([-d[1], d[0]])
    return pts if normal @ tangent >= 0 else pts[::-1]


def build_joints(tris, uv, frames, lines):
    """Liste de joints dict(points, w, axis, line, station) triés par station, doublons de mailles superposées retirés."""
    joints, seen = [], set()
    groups = gather_lines(tris, uv, frames, lines)
    for key in sorted(groups):
        for pts, ws in chain(groups[key]):
            if np.linalg.norm(pts[-1] - pts[0]) < MIN_LENGTH:
                continue
            pts, ws = densify(pts, ws)
            ordered = orient(pts, frames)
            if ordered is not pts:
                ws = ws[::-1]
            pts = ordered
            mid = pts[len(pts) // 2]
            cell = (round(float(mid[0]) / 0.1), round(float(mid[1]) / 0.1))
            if cell in seen:
                continue
            seen.add(cell)
            station = float(project(mid[None], frames)[0][0])
            joints.append({"points": pts, "w": ws, "axis": key[0], "line": lines[key[0]][key[1]] + key[2], "station": station})
    joints.sort(key=lambda j: j["station"])
    return joints


def load_triangles(glb, frames, names):
    """Triangles ISO et UV des matériaux béton, sur la route (|décalage| <= demi-largeur), face vers le haut."""
    found = {name: ([], []) for name in names}
    for index in glb.mesh_nodes:
        for material, tris, uv in glb.parts(index, with_uv=True):
            if material in found and len(tris):
                found[material][0].append(tris.astype(np.float64))
                found[material][1].append(uv.astype(np.float64))
    result = {}
    for name, (t, u) in found.items():
        if not t:
            result[name] = (np.empty((0, 3, 3)), np.empty((0, 3, 2)), np.empty(0), np.empty(0))
            continue
        tris, uvs = np.concatenate(t), np.concatenate(u)
        normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
        area = 0.5 * np.linalg.norm(normal, axis=1)
        station, offset, _ = project(tris.mean(axis=1), frames)
        ok = (area > 1e-6) & (normal[:, 2] > 0.7 * 2 * area) & (np.abs(offset) <= frames.half_width) & (station >= 0)
        result[name] = (tris[ok], uvs[ok], station[ok], area[ok])
    return result


def terrain_steps(terrain_path, joints, frames):
    """Saut vertical de terrain.bin à travers chaque joint échantillonné (±0,3 m, pente retirée), en mm."""
    from build_kerbs import read_terrain
    if not joints:
        return np.empty(0)
    samples = []
    for joint in joints:
        pts = joint["points"]
        d = np.diff(pts, axis=0)
        mid = len(d) // 2
        t = d[mid] / np.linalg.norm(d[mid])
        n = np.array([-t[1], t[0]])
        samples.append((pts[mid], n))
    centers = np.array([s[0] for s in samples])
    terrain = read_terrain(terrain_path, centers.min(axis=0) - 3, centers.max(axis=0) + 3)
    cells = {(int(x), int(y)) for x, y in np.floor(centers / 12).astype(int)}
    cells |= {(x + dx, y + dy) for x, y in list(cells) for dx in (-1, 0, 1) for dy in (-1, 0, 1)}
    keys = np.floor(terrain.mean(axis=1)[:, :2] / 12).astype(int)
    terrain = terrain[np.array([(int(a), int(b)) in cells for a, b in keys])]
    index = SurfaceIndex(terrain)
    steps = []
    for p, n in samples:
        h = []
        for off in (-0.6, -0.3, 0.3, 0.6):
            _, z = index.hits(p + n * off)
            h.append(z.max() if len(z) else None)
        if None in h:
            continue
        slope = (h[3] - h[0]) / 1.2
        steps.append(abs((h[2] - h[1]) - slope * 0.6) * 1000)
    return np.array(steps)


def to_godot(points_xy, z):
    """ISO (X, Y, Z) -> repère Godot (X = -Y, Y = Z, Z = -X)."""
    return [[round(float(-y), 3), round(float(h), 3), round(float(-x), 3)] for (x, y), h in zip(points_xy, z)]


def check_alignment(joints, material_data, textures, sample_count=5):
    """Écart (m) entre le joint et le creux local de la texture, sur 5 joints échantillonnés régulièrement."""
    worst, indexes = 0.0, {}
    if not joints:
        return worst
    ids = np.unique(np.linspace(0, len(joints) - 1, sample_count).astype(int))
    for i in ids:
        joint = joints[i]
        tris, uv = material_data[joint["material"]][:2]
        gray = textures[joint["material"]]
        height, width = gray.shape
        index = indexes.setdefault(joint["material"], SurfaceIndex(tris))
        errors = []
        for p, w in zip(joint["points"][::3], joint["w"][::3]):
            hits, _ = index.hits(p)
            if not len(hits):
                continue
            t = hits[0]
            a, b, c = tris[t, :, :2]
            m = np.array([b - a, c - a]).T
            uv_per_meter = np.linalg.norm(np.linalg.inv(m).T @ (uv[t, 1:, joint["axis"]] - uv[t, 0, joint["axis"]]))
            if uv_per_meter < 1e-9:
                continue
            size = width if joint["axis"] == 0 else height
            other = height if joint["axis"] == 0 else width
            center = int(round(joint["line"] * size)) % size
            band = int(round((w % 1.0) * other))
            span = np.arange(-15, 16)
            if joint["axis"] == 0:
                patch = gray[(band + span) % height][:, (center + np.arange(-12, 13)) % width].mean(axis=0)
            else:
                patch = gray[(center + np.arange(-12, 13)) % height][:, (band + span) % width].mean(axis=1)
            shift_px = (int(np.argmin(patch)) - 12) - (-0.5)  # le centre de pixel porte déjà +0,5
            errors.append(abs(shift_px / size) / uv_per_meter)
        if errors:
            worst = max(worst, float(np.median(errors)))
    return worst


def main():
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True, type=Path)
    parser.add_argument("--frames", type=Path)
    args = parser.parse_args()
    stage = args.stage if args.stage.is_absolute() else ROOT / args.stage
    frames_path = args.frames or ROOT / "artifacts" / "road-uv" / stage.name / "road_frames.json"
    if not frames_path.exists():
        sys.exit(f"Repères absents : {frames_path}")
    frames = RoadFrames.load(frames_path)
    glb = GlbGeometry(next(stage.glob("*.glb")), prepare=glb_edit.original_state)
    materials = json.loads((stage / "materials.json").read_text(encoding="utf-8"))["materials"]
    data = load_triangles(glb, frames, MATERIALS)

    all_joints, textures, rng = [], {}, np.random.default_rng(SEED)
    inventory = []
    for name in MATERIALS:
        tris, uv, station, area = data[name]
        texture = stage / materials[name]["base"]
        gray = np.asarray(Image.open(texture).convert("L"), dtype=np.float64)
        textures[name] = gray
        lines = {axis: detect_lines(gray, axis) for axis in (0, 1)}
        lines = {axis: values for axis, values in lines.items() if values}
        joints = build_joints(tris, uv, frames, lines) if len(tris) and lines else []
        for joint in joints:
            joint["material"] = name
        steps = terrain_steps(stage / "terrain.bin", joints[:: max(1, len(joints) // 120)], frames)
        mids = np.array([j["station"] for j in joints])
        spacing = np.diff(mids)
        spacing = spacing[(spacing > 0.05) & (spacing < 30)]
        median_step = float(np.median(steps)) if len(steps) else float("nan")
        inventory.append((name, len(tris), float(area.sum()) if len(area) else 0.0,
                          (float(station.min()), float(station.max())) if len(station) else (0.0, 0.0),
                          len(joints), float(np.median(spacing)) if len(spacing) else float("nan"), median_step, lines))
        all_joints += joints
        print(f"{name} : surface {inventory[-1][2]:.0f} m², stations {inventory[-1][3][0]:.0f} à {inventory[-1][3][1]:.0f}, "
              f"{len(joints)} joints, espacement médian {inventory[-1][5]:.2f} m, saut terrain.bin médian {median_step:.2f} mm "
              f"({len(steps)} mesures), lignes {{{', '.join(f'{'uv'[a]}: {len(v)}' for a, v in lines.items())}}}")

    if len(all_joints) < MIN_JOINTS:
        sys.exit(f"Bloqué : {len(all_joints)} joints (minimum {MIN_JOINTS}), voir l'inventaire ci-dessus")

    all_joints.sort(key=lambda j: (j["station"], j["material"]))
    all_steps = np.array([s for item in inventory for s in [item[6]] if not np.isnan(s)])
    median_jump = float(np.median(all_steps)) if len(all_steps) else 0.0
    low, high = (2.0, 4.0) if median_jump < 2.0 else (1.0, 2.0)
    deltas = rng.uniform(low, high, len(all_joints)) * rng.choice([-1.0, 1.0], len(all_joints)) / 1000.0
    print(f"saut médian toutes matières : {median_jump:.2f} mm, tirage ±[{low:g} ; {high:g}] mm, graine {SEED}")

    entries = [{"id": f"j{i + 1:04d}", "stepMeters": round(float(d), 6),
                "points": [[round(float(x), 3), round(float(y), 3)] for x, y in joint["points"]]}
               for i, (joint, d) in enumerate(zip(all_joints, deltas))]
    slabs = {"schemaVersion": 1, "relaxMeters": RELAX_METERS, "joints": entries}
    (stage / "slabs.json").write_text(json.dumps(slabs, separators=(",", ":")) + "\n", encoding="utf-8")

    union_tris = np.concatenate([data[m][0] for m in MATERIALS if len(data[m][0])])
    surface = SurfaceIndex(union_tris)
    ribbons = []
    for joint in all_joints:
        heights = []
        for p in joint["points"]:
            _, z = surface.hits(p)
            heights.append(float(z.max()) if len(z) else float("nan"))
        heights = np.array(heights)
        if np.isnan(heights).all():
            continue
        good = ~np.isnan(heights)
        heights = np.interp(np.arange(len(heights)), np.nonzero(good)[0], heights[good])
        ribbons.append({"kind": "joint", "widthMeters": RIBBON_WIDTH, "opacity": 1.0, "points": to_godot(joint["points"], heights)})
    path = stage / "ribbons.json"
    existing = json.loads(path.read_text(encoding="utf-8"))["ribbons"] if path.exists() else []
    kept = [r for r in existing if r.get("kind") != "joint"]
    path.write_text(json.dumps({"schemaVersion": 1, "ribbons": kept + ribbons}, separators=(",", ":")) + "\n", encoding="utf-8")
    print(f"slabs.json : {len(entries)} joints ; ribbons.json : {len(ribbons)} rubans joint, {len(kept)} autres")

    gap = check_alignment(all_joints, data, textures)
    print(f"alignement (5 joints, médiane des écarts au creux local de la texture, pire joint) : {gap * 100:.2f} cm")
    if gap >= 0.03:
        sys.exit("Alignement au-delà de 3 cm")


if __name__ == "__main__":
    main()
