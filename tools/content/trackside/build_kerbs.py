"""Relevé des vibreurs d'un lot : écrit content/stages/<id>/kerbs.json (contrat-profil.md).

python -I tools/content/trackside/build_kerbs.py --stage content/stages/sebring --lot tools/content/trackside/lots/sebring.json
"""
import argparse
import json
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

KERB_MATERIAL = "SEBRING_KERBS_1"
TEETH_V = (0.12, 0.26)
SLICE = 0.5
MIN_LENGTH = 1.5
MAX_SPACING = 0.99  # marge pour l'arrondi à 1 mm des points : le champ C# refuse plus de 1 m


def tooth_mask(tris, uv, frames, lot):
    """Triangles de dents du lot : station du centre dans le lot et v (mod 1) dans la bande des dents."""
    vmod = np.mod(uv[:, :, 1].mean(axis=1), 1.0)
    st, _, _ = project(tris.mean(axis=1), frames)
    return ((st >= lot["stationStart"]) & (st <= lot["stationEnd"]) &
            (vmod >= TEETH_V[0]) & (vmod <= TEETH_V[1]))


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
    points = [road_point(frames, s, o) for s, o, _ in rows]
    pieces, current = [], [0]
    for i in range(1, len(rows)):
        if np.linalg.norm(points[i] - points[i - 1]) > MAX_SPACING:
            pieces.append(current)
            current = []
        current.append(i)
    pieces.append(current)
    result = []
    for piece in pieces:
        if len(piece) < 2:
            continue
        pts = np.array([points[i] for i in piece])
        length = float(np.linalg.norm(np.diff(pts, axis=0), axis=1).sum())
        if length < MIN_LENGTH:
            continue
        half = float(np.median(rows[piece, 2]))
        result.append((pts, half, length))
    return result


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
    stage = args.stage if args.stage.is_absolute() else ROOT / args.stage
    frames_path = args.frames or ROOT / "artifacts" / "road-uv" / lot["stage"] / "road_frames.json"
    if not frames_path.exists():
        sys.exit(f"Repères absents : {frames_path} (dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames {lot['stage']} {frames_path})")
    frames = RoadFrames.load(frames_path)
    glb = GlbGeometry(next(stage.glob("*.glb")), prepare=glb_edit.original_state)  # état d'origine, même GLB modifié

    kept = []
    for index in glb.mesh_nodes:
        for material, tris, uv in glb.parts(index, with_uv=True):
            if material != KERB_MATERIAL or len(tris) == 0:
                continue
            tris = tris.astype(np.float64)
            kept.append(tris[tooth_mask(tris, uv, frames, lot)])
    tris = np.concatenate(kept) if kept else np.empty((0, 3, 3))
    print(f"triangles de dents dans le lot : {len(tris)}")
    labels = find_components(tris)

    strips = []
    for label in np.unique(labels):
        comp = tris[labels == label]
        for pts, half, length in strips_from_component(comp, frames, label):
            strips.append((pts, half, length))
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
    print(f"bandes : {len(strips)}, longueur : {total:.1f} m, surface (2·demi-largeur·longueur) : {area:.1f} m², surface des triangles : {mesh_area:.1f} m²")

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
