"""Réparations d'enrobé (`patch`) et taches d'huile (`stain`) de ribbons.json, puis repère de route de chaque ruban (contrat-rubans.md).

python -I tools/content/trackside/build_patches.py --stage content/stages/sebring --frames artifacts/road-uv/sebring/road_frames.json

Graine fixe : deux exécutions écrivent le même fichier. Remplace seulement les rubans `patch` et `stain` ; ajoute à tous les rubans
le champ `road` ([station, décalage] par point, comme TEXCOORD_1 de la route) qui aligne l'eau et la gomme sur la route.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
for sub in ("", "road_uv", "trackside"):
    sys.path.insert(0, str(ROOT / "tools" / "content" / sub))
from glb_geometry import GlbGeometry, SurfaceIndex  # noqa: E402
import glb_edit  # noqa: E402
import build_slabs as slabs  # noqa: E402
from road_projection import RoadFrames, project  # noqa: E402

SEED = 20261206
PATCH_EVERY = 22.0          # m de route béton par réparation en moyenne
PATCH_LENGTH = (2.0, 7.0)
PATCH_WIDTH = (0.9, 2.6)
STAIN_COUNT = 90
STAIN_SIZE = (0.5, 1.4)     # diamètre
PIT_MARGIN = 0.5            # taches : béton à plus de demi-largeur + marge de l'axe (stands)
PIT_MATERIAL = "ac_ml_28"   # béton des stands et du paddock
PIT_STATIONS = ((0.0, 650.0), (5450.0, 5850.0))   # voie des stands, de part et d'autre de la ligne
MAX_FLATNESS = 0.02         # écart de hauteur toléré sous un ruban (m)
STEP = 0.9                  # pas des points d'un ruban (contrat : 1 m au plus)


def to_iso(point):
    return np.array([-point[2], -point[0]])


def godot(xy, z):
    return [round(float(-xy[1]), 3), round(float(z), 3), round(float(-xy[0]), 3)]


def sample_surface(tris, area, count, rng):
    pick = rng.choice(len(tris), size=count, p=area / area.sum())
    r1, r2 = rng.random(count), rng.random(count)
    flip = r1 + r2 > 1
    r1, r2 = np.where(flip, 1 - r1, r1), np.where(flip, 1 - r2, r2)
    t = tris[pick]
    return t[:, 0] + r1[:, None] * (t[:, 1] - t[:, 0]) + r2[:, None] * (t[:, 2] - t[:, 0])


def load_config(stage_name):
    """Réglages d'un circuit (`dressing/<circuit>_patches.json`, facultatif) ; sans fichier, les valeurs par défaut (Sebring)."""
    path = Path(__file__).resolve().parent / "dressing" / f"{stage_name}_patches.json"
    if not path.exists():
        return {}
    return json.loads(path.read_text(encoding="utf-8"))


def pit_triangles(glb, frames, material=PIT_MATERIAL, stations=PIT_STATIONS):
    """Triangles plats du béton des stands, hors de la route (stations de la voie des stands)."""
    found = []
    for index in glb.mesh_nodes:
        for name, tris, _ in glb.parts(index, with_uv=True):
            if name == material and len(tris):
                found.append(tris.astype(np.float64))
    tris = np.concatenate(found)
    normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    area = 0.5 * np.linalg.norm(normal, axis=1)
    station, offset, _ = project(tris.mean(axis=1), frames)
    keep = (area > 1e-6) & (normal[:, 2] > 1.4 * area) & (np.abs(offset) > frames.half_width + PIT_MARGIN) & (np.abs(offset) < 60)
    keep &= np.any([(station >= a) & (station <= b) for a, b in stations], axis=0)
    return tris[keep], area[keep]


def ribbon(surface, frames, centre, tangent, length, width, kind, opacity, flatness=MAX_FLATNESS):
    n = max(2, int(np.ceil(length / STEP)) + 1)
    pts = [centre + tangent * (s - length / 2) for s in np.linspace(0, length, n)]
    heights = []
    for p in pts:
        _, z = surface.hits(p)
        if not len(z):
            return None
        heights.append(float(z.max()))
    if max(heights) - min(heights) > flatness:
        return None
    # Les bords du ruban doivent aussi reposer sur le béton.
    normal = np.array([-tangent[1], tangent[0]])
    for p in (centre + normal * width / 2, centre - normal * width / 2):
        _, z = surface.hits(p)
        if not len(z) or abs(float(z.max()) - np.mean(heights)) > flatness:
            return None
    return {"kind": kind, "widthMeters": round(float(width), 3), "opacity": opacity,
            "points": [godot(p, h) for p, h in zip(pts, heights)]}


def main():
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
    config = load_config(stage.name)
    road_materials = tuple(config.get("roadMaterials", slabs.MATERIALS))
    pit_material = config.get("pitMaterial", PIT_MATERIAL)
    pit_stations = tuple(tuple(s) for s in config.get("pitStations", PIT_STATIONS))
    patch_every = config.get("patchEvery", PATCH_EVERY)
    stain_count = config.get("stainCount", STAIN_COUNT)
    flatness = config.get("maxFlatness", MAX_FLATNESS)
    data = slabs.load_triangles(glb, frames, road_materials)
    tris = np.concatenate([data[m][0] for m in road_materials if len(data[m][0])])
    area = np.concatenate([data[m][3] for m in road_materials if len(data[m][0])])
    pit_tris, pit_area = pit_triangles(glb, frames, pit_material, pit_stations)
    surface = SurfaceIndex(np.concatenate([tris, pit_tris]))
    rng = np.random.default_rng(SEED)

    new = []
    # Réparations : alignées sur la route, sur la partie béton circulée.
    wanted = int(area.sum() / (2 * frames.half_width) / patch_every)
    for p in sample_surface(tris, area, wanted * 6, rng):
        if sum(r["kind"] == "patch" for r in new) >= wanted:
            break
        s, o, _ = project(p[None], frames)
        if s[0] < 0 or abs(o[0]) > frames.half_width - 0.5:
            continue
        t = slabs.tangents(frames, s)[0]
        length, width = rng.uniform(*PATCH_LENGTH), rng.uniform(*PATCH_WIDTH)
        r = ribbon(surface, frames, p[:2], t, length, width, "patch", round(float(rng.uniform(0.75, 0.95)), 2), flatness)
        if r:
            new.append(r)
    # Taches d'huile : béton des stands (hors de la route, au-delà de la demi-largeur).
    stains = 0
    if len(pit_tris):
        for p in sample_surface(pit_tris, pit_area, stain_count * 8, rng):
            if stains >= stain_count:
                break
            angle = rng.uniform(0, 2 * np.pi)
            size = rng.uniform(*STAIN_SIZE)
            r = ribbon(surface, frames, p[:2], np.array([np.cos(angle), np.sin(angle)]), size * rng.uniform(1.0, 1.6), size,
                       "stain", round(float(rng.uniform(0.5, 0.9)), 2), flatness)
            if r:
                new.append(r)
                stains += 1

    path = stage / "ribbons.json"
    existing = json.loads(path.read_text(encoding="utf-8"))["ribbons"] if path.exists() else []
    ribbons = [r for r in existing if r.get("kind") not in ("patch", "stain")] + new
    for r in ribbons:
        iso = np.array([to_iso(p) for p in r["points"]])
        s, o, _ = project(iso, frames)
        r["road"] = [[round(float(a), 2), round(float(b), 2)] for a, b in zip(s, o)]
    path.write_text(json.dumps({"schemaVersion": 1, "ribbons": ribbons}, separators=(",", ":")) + "\n", encoding="utf-8")
    kinds = {}
    for r in ribbons:
        kinds[r["kind"]] = kinds.get(r["kind"], 0) + 1
    print(f"ribbons.json : {kinds} (graine {SEED}, {len(pit_tris)} triangles de stands)")


if __name__ == "__main__":
    main()
