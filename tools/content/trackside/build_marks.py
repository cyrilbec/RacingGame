"""Traces de freinage et gomme déposée (rubans `skid` de ribbons.json, contrat-rubans.md).

python -I tools/content/trackside/build_marks.py --stage content/stages/sebring --frames artifacts/road-uv/sebring/road_frames.json

Zones de freinage déduites de la courbure de l'axe (repères de route) : virage = suite de repères dont le cap tourne vite ;
freinage = ligne droite avant le virage. Graine fixe : deux exécutions écrivent le même fichier. Remplace seulement les rubans `skid`.
Ne touche ni `rubber.bin` ni la gomme simulée : les rubans restent plus discrets qu'elle (opacité <= 0.4, gomme <= 0.16).
"""
import argparse
import json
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


def generate(frames, surface, rng):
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
        r = make_ribbon(surface, line_points(frames, s0, s1, racing, hw), RUBBER_WIDTH, rng.uniform(*RUBBER_OPACITY))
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
    frames_path = args.frames or ROOT / "artifacts" / "road-uv" / stage.name / "road_frames.json"
    if not frames_path.exists():
        sys.exit(f"Repères absents : {frames_path}")
    frames = RoadFrames.load(frames_path)
    glb = GlbGeometry(next(stage.glob("*.glb")), prepare=glb_edit.original_state)
    surface = SurfaceIndex(road_triangles(glb, frames, project))
    skids, corner_count = generate(frames, surface, np.random.default_rng(SEED))
    for r in skids:
        iso = np.array([bp.to_iso(p) for p in r["points"]])
        s, o, _ = project(iso, frames)
        r["road"] = [[round(float(a), 2), round(float(b), 2)] for a, b in zip(s, o)]
    path = stage / "ribbons.json"
    existing = json.loads(path.read_text(encoding="utf-8"))["ribbons"] if path.exists() else []
    ribbons = [r for r in existing if r.get("kind") != "skid"] + skids
    path.write_text(json.dumps({"schemaVersion": 1, "ribbons": ribbons}, separators=(",", ":")) + "\n", encoding="utf-8")
    print(f"ribbons.json : {len(skids)} rubans skid pour {corner_count} virages (graine {SEED})")


if __name__ == "__main__":
    main()
