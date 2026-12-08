"""Précalcule le champ acoustique d'un circuit (contrat : docs/plans/archives/88-acoustique-chocs/contrat-champ-acoustique.md).

    python tools/content/acoustics/bake_acoustics.py <dossier du circuit> [--glb nom.glb] [--cell 2.0] [--output dossier]

Lit `stage.json` (clé `visual`), `route.json`, `obstacles.json`, `trackside.json`, `dressing.json` du dossier
et écrit `acoustics.json` (en-tête) et `acoustics.bin` (6 couches d'octets, zlib).

Repère du .glb (écrit par `write_visual_glb`, import_ac_track.py) : Godot, x droite, y haut, z arrière ;
iso = (-z, -x, y). Le .glb est lu par primitive et par blocs de triangles (memmap) : jamais tout en mémoire.
Les instances de trackside.json et dressing.json sont en repère Godot ; leur `yawDeg` suit la convention
de place_objects.py (X local -> (cos, 0, -sin)).
"""
import argparse
import json
import math
import struct
import sys
import time
import zlib
from dataclasses import dataclass
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
from glb_geometry import local_transform  # noqa: E402

VERSION = 1
GENERATOR = f"bake_acoustics.py {VERSION}"
LAYERS = ("open", "meanDist", "meanHeight", "cover", "coverHeight", "material")
CORRIDOR_M = 40.0
RAY_COUNT = 16
OBSTACLE_RAY_MIN_M = 0.6
SAMPLE_STEP_M = 1.0
MAX_SUBDIVISIONS = 400
(NONE, CONCRETE, ARMCO, TYRES, FENCE, BUILDING, GRANDSTAND, GROUND) = range(8)

# trackside.json : (hauteur m, demi-longueur m, demi-largeur m, matière). pole et street_lamp : ignorés.
TRACKSIDE = {"tyre": (1.0, 0.45, 0.45, TYRES), "armco_rail": (0.75, 2.0, 0.15, ARMCO),
             "armco_post": (0.75, 0.1, 0.1, ARMCO), "fence_post": (2.5, 0.1, 0.1, FENCE)}
# dressing.json : (hauteur m, demi-longueur m, demi-largeur m, matière), d'après l'emprise connue.
DRESSING = {"grandstand": (8.0, 15.0, 4.0, GRANDSTAND), "tribune": (8.0, 15.0, 4.0, GRANDSTAND),
            "building": (10.0, 8.0, 8.0, BUILDING), "hotel": (30.0, 15.0, 15.0, BUILDING)}


class AlignmentError(RuntimeError):
    """Le .glb n'est pas dans le repère de la route."""


@dataclass
class Solid:
    """Rectangle orienté au sol, de sommet z_top absolu."""
    x: float
    y: float
    ux: float          # axe long, unitaire, horizontal
    uy: float
    half_u: float
    half_v: float
    z_top: float
    material: int


@dataclass
class Layers:
    origin_x: float
    origin_y: float
    width: int
    height: int
    cell_size: float
    arrays: dict
    stats: dict


def _densify(points, step):
    points = np.asarray(points, dtype=float)
    out = [points[0]]
    for a, b in zip(points[:-1], points[1:]):
        n = max(1, int(math.ceil(math.hypot(*(b[:2] - a[:2])) / step)))
        out.extend(a + (b - a) * (i / n) for i in range(1, n + 1))
    return np.array(out)


def _build_grid(route, cell):
    lo = route[:, :2].min(axis=0) - CORRIDOR_M - cell
    hi = route[:, :2].max(axis=0) + CORRIDOR_M + cell
    ox, oy = np.floor(lo / cell) * cell
    width = int(math.ceil((hi[0] - ox) / cell))
    height = int(math.ceil((hi[1] - oy) / cell))
    ground = np.full((height, width), np.nan)
    best = np.full((height, width), np.inf)
    reach = int(math.ceil(CORRIDOR_M / cell)) + 1
    for px, py, pz in route:
        cx, cy = int(math.floor((px - ox) / cell)), int(math.floor((py - oy) / cell))
        x0, x1, y0, y1 = max(cx - reach, 0), min(cx + reach + 1, width), max(cy - reach, 0), min(cy + reach + 1, height)
        gx = ox + (np.arange(x0, x1) + 0.5) * cell - px
        gy = oy + (np.arange(y0, y1) + 0.5) * cell - py
        d2 = gy[:, None] ** 2 + gx[None, :] ** 2
        sub_best, sub_ground = best[y0:y1, x0:x1], ground[y0:y1, x0:x1]
        better = (d2 < sub_best) & (d2 <= CORRIDOR_M ** 2)
        sub_best[better] = d2[better]
        sub_ground[better] = pz
    return (float(ox), float(oy), width, height), ground


def _rasterize_solids(solids, grid, ground, hmax, material, cell):
    ox, oy, width, height = grid
    for s in solids:
        step = cell / 2
        nu, nv = max(1, int(math.ceil(2 * s.half_u / step))), max(1, int(math.ceil(2 * s.half_v / step)))
        u = np.linspace(-s.half_u, s.half_u, nu + 1)
        v = np.linspace(-s.half_v, s.half_v, nv + 1)
        uu, vv = np.meshgrid(u, v)
        px = s.x + uu * s.ux - vv * s.uy
        py = s.y + uu * s.uy + vv * s.ux
        ix = np.floor((px - ox) / cell).astype(int).ravel()
        iy = np.floor((py - oy) / cell).astype(int).ravel()
        inside = (ix >= 0) & (ix < width) & (iy >= 0) & (iy < height)
        ix, iy = ix[inside], iy[inside]
        g = ground[iy, ix]
        ok = ~np.isnan(g)
        ix, iy, h = ix[ok], iy[ok], np.minimum(s.z_top - g[ok], 25.0)
        keep = h >= 0.4
        ix, iy, h = ix[keep], iy[keep], h[keep]
        np.maximum.at(hmax, (iy, ix), h)
        material[iy, ix] = s.material
    return material


def _sample_chunk(tri, grid, ground, corridor_sat, cell, state):
    """Échantillonne un bloc de triangles (N,3,3) et met à jour hmax, matière, couverture."""
    ox, oy, width, height = grid
    hmax, material, cover_min = state["hmax"], state["material"], state["cover_min"]
    lo = tri[:, :, :2].min(axis=1)
    hi = tri[:, :, :2].max(axis=1)
    x0 = np.clip(np.floor((lo[:, 0] - ox) / cell).astype(int), 0, width)
    x1 = np.clip(np.floor((hi[:, 0] - ox) / cell).astype(int) + 1, 0, width)
    y0 = np.clip(np.floor((lo[:, 1] - oy) / cell).astype(int), 0, height)
    y1 = np.clip(np.floor((hi[:, 1] - oy) / cell).astype(int) + 1, 0, height)
    inside = (x1 > x0) & (y1 > y0)
    count = (corridor_sat[y1, x1] - corridor_sat[y0, x1] - corridor_sat[y1, x0] + corridor_sat[y0, x0]) > 0
    tri = tri[inside & count]
    if not len(tri):
        return
    a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
    normal = np.cross(b - a, c - a)
    length = np.linalg.norm(normal, axis=1)
    nz = np.abs(normal[:, 2]) / np.maximum(length, 1e-12)
    ok = length > 1e-9
    longest = np.maximum.reduce([np.linalg.norm(b - a, axis=1), np.linalg.norm(c - b, axis=1), np.linalg.norm(a - c, axis=1)])
    subdiv = np.clip(np.ceil(longest / SAMPLE_STEP_M), 1, MAX_SUBDIVISIONS).astype(int)
    subdiv[~ok] = 0
    for k in np.unique(subdiv):
        if k == 0:
            continue
        ii, jj = np.meshgrid(np.arange(k + 1), np.arange(k + 1))
        keep = ii + jj <= k
        u, v = (ii[keep] / k)[None, :, None], (jj[keep] / k)[None, :, None]
        group = np.nonzero(subdiv == k)[0]
        batch = max(1, 2_000_000 // u.shape[1])
        for start in range(0, len(group), batch):
            ids = group[start:start + batch]
            pts = (a[ids, None] * (1 - u - v) + b[ids, None] * u + c[ids, None] * v).reshape(-1, 3)
            n = np.repeat(nz[ids], u.shape[1])
            ix = np.floor((pts[:, 0] - ox) / cell).astype(int)
            iy = np.floor((pts[:, 1] - oy) / cell).astype(int)
            valid = (ix >= 0) & (ix < width) & (iy >= 0) & (iy < height)
            ix, iy, z, n = ix[valid], iy[valid], pts[valid, 2], n[valid]
            g = ground[iy, ix]
            valid = ~np.isnan(g)
            ix, iy, n = ix[valid], iy[valid], n[valid]
            h = z[valid] - g[valid]
            obstacle = (h >= 0.4) & (h <= 25.0) & ((n < 0.5) | (h <= 3.0))
            if obstacle.any():
                np.maximum.at(hmax, (iy[obstacle], ix[obstacle]), h[obstacle])
                tall = obstacle & (h >= OBSTACLE_RAY_MIN_M)
                free = tall & (material[iy, ix] == NONE)
                material[iy[free], ix[free]] = CONCRETE
            cover = (h >= 3.0) & (h <= 25.0) & (n >= 0.5)
            if cover.any():
                np.minimum.at(cover_min, (iy[cover], ix[cover]), h[cover])


def _alignment_state(route, count=200):
    pick = np.linspace(0, len(route) - 1, count).astype(int)
    return {"points": route[pick], "found": np.zeros(count, dtype=bool)}


def _alignment_chunk(tri, state):
    lo = tri[:, :, :2].min(axis=1)
    hi = tri[:, :, :2].max(axis=1)
    for n, (px, py, pz) in enumerate(state["points"]):
        if state["found"][n]:
            continue
        ids = np.nonzero((lo[:, 0] <= px) & (hi[:, 0] >= px) & (lo[:, 1] <= py) & (hi[:, 1] >= py))[0]
        if not len(ids):
            continue
        a, b, c = tri[ids, 0], tri[ids, 1], tri[ids, 2]
        u, v = b - a, c - a
        den = u[:, 0] * v[:, 1] - u[:, 1] * v[:, 0]
        good = np.abs(den) > 1e-12
        dx, dy = px - a[:, 0], py - a[:, 1]
        with np.errstate(divide="ignore", invalid="ignore"):
            wb = (dx * v[:, 1] - dy * v[:, 0]) / den
            wc = (u[:, 0] * dy - u[:, 1] * dx) / den
        inside = good & (wb >= -1e-5) & (wc >= -1e-5) & (wb + wc <= 1.00001)
        z = a[:, 2] + wb * u[:, 2] + wc * v[:, 2]
        if (inside & (np.abs(z - pz) <= 0.5)).any():
            state["found"][n] = True


def _cast_rays(hmax, corridor, cell):
    height, width = hmax.shape
    cells = np.argwhere(corridor)
    n_cells = len(cells)
    step = cell / 2
    steps = np.arange(1, int(CORRIDOR_M / step) + 1)
    hits = np.zeros(n_cells, dtype=np.int32)
    dist_sum = np.zeros(n_cells)
    height_sum = np.zeros(n_cells)
    for ray in range(RAY_COUNT):
        angle = ray * 2 * math.pi / RAY_COUNT
        dx, dy = math.cos(angle), math.sin(angle)
        for start in range(0, n_cells, 20000):
            block = cells[start:start + 20000]
            fx = block[:, 1, None] + 0.5 + dx * steps[None, :] * step / cell
            fy = block[:, 0, None] + 0.5 + dy * steps[None, :] * step / cell
            ix, iy = np.floor(fx).astype(int), np.floor(fy).astype(int)
            valid = (ix >= 0) & (ix < width) & (iy >= 0) & (iy < height)
            values = np.where(valid, hmax[np.clip(iy, 0, height - 1), np.clip(ix, 0, width - 1)], 0.0)
            hit = values >= OBSTACLE_RAY_MIN_M
            first = hit.argmax(axis=1)
            any_hit = hit.any(axis=1)
            rows = np.arange(len(block))
            sl = slice(start, start + len(block))
            hits[sl] += any_hit
            dist_sum[sl] += np.where(any_hit, (first + 1) * step, 0.0)
            height_sum[sl] += np.where(any_hit, values[rows, first], 0.0)
    return cells, hits, dist_sum, height_sum


def _box_sum(mask, radius):
    pad = np.pad(mask.astype(np.float32), radius)
    sat = pad.cumsum(0).cumsum(1)
    sat = np.pad(sat, ((1, 0), (1, 0)))
    size = 2 * radius + 1
    h, w = mask.shape
    return sat[size:size + h, size:size + w] - sat[:h, size:size + w] - sat[size:size + h, :w] + sat[:h, :w]


def bake(triangles_iso, route_points, solids, cell_size, require_alignment=True):
    """Fonction pure. triangles_iso : tableau (N,3,3) ou itérable de tels blocs (repère ISO, m) ;
    route_points : (M,3) axe de la route ; solids : liste de Solid ; retourne un Layers."""
    started = time.time()
    route = _densify(route_points, 2.0)
    grid, ground = _build_grid(route, cell_size)
    ox, oy, width, height = grid
    corridor = ~np.isnan(ground)
    sat = np.pad(corridor.astype(np.int64).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
    state = {"hmax": np.zeros((height, width)), "material": np.zeros((height, width), dtype=np.uint8),
             "cover_min": np.full((height, width), np.inf)}
    _rasterize_solids(solids, grid, ground, state["hmax"], state["material"], cell_size)
    alignment = _alignment_state(route)
    if isinstance(triangles_iso, np.ndarray):
        triangles_iso = [triangles_iso]
    total = 0
    for chunk in triangles_iso:
        chunk = np.asarray(chunk, dtype=np.float64)
        if not len(chunk):
            continue
        total += len(chunk)
        _alignment_chunk(chunk, alignment)
        _sample_chunk(chunk, grid, ground, sat, cell_size, state)
    aligned = float(alignment["found"].mean())
    if require_alignment and aligned < 0.95:
        raise AlignmentError(f"Repère du .glb faux ou géométrie absente : {aligned:.0%} des points d'axe ont de la "
                             f"géométrie à moins de 0,5 m en z (95 % requis)")

    cells, hits, dist_sum, height_sum = _cast_rays(state["hmax"], corridor, cell_size)
    safe = np.maximum(hits, 1)
    layers = {name: np.zeros((height, width), dtype=np.uint8) for name in LAYERS}
    for name, fill in (("open", 255), ("meanDist", 255), ("coverHeight", 255)):
        layers[name][:] = fill
    iy, ix = cells[:, 0], cells[:, 1]
    layers["open"][iy, ix] = np.rint((RAY_COUNT - hits) / RAY_COUNT * 255).astype(np.uint8)
    layers["meanDist"][iy, ix] = np.where(hits > 0, np.minimum(np.rint(dist_sum / safe / 0.25), 254), 255).astype(np.uint8)
    layers["meanHeight"][iy, ix] = np.where(hits > 0, np.minimum(np.rint(height_sum / safe / 0.25), 254), 0).astype(np.uint8)
    has_cover = np.isfinite(state["cover_min"])
    share = _box_sum(has_cover, 2) / 25.0
    layers["cover"][corridor] = np.rint(share[corridor] * 255).astype(np.uint8)
    cover_units = np.minimum(np.rint(np.where(has_cover, state["cover_min"], 0) / 0.25), 254)
    layers["coverHeight"][has_cover] = cover_units[has_cover].astype(np.uint8)
    layers["material"][corridor] = state["material"][corridor]

    stats = {"seconds": time.time() - started, "corridorCells": int(corridor.sum()), "triangles": total,
             "alignment": aligned, "route": route, "grid": grid, "cell": cell_size}
    return Layers(ox, oy, width, height, cell_size, layers, stats)


def sample_axis(layers, route):
    """Valeurs de chaque couche à la cellule de chaque point d'axe : dict nom -> tableau."""
    ix = np.clip(np.floor((route[:, 0] - layers.origin_x) / layers.cell_size).astype(int), 0, layers.width - 1)
    iy = np.clip(np.floor((route[:, 1] - layers.origin_y) / layers.cell_size).astype(int), 0, layers.height - 1)
    return {name: layers.arrays[name][iy, ix] for name in LAYERS}


def report(layers):
    route = layers.stats["route"]
    axis = sample_axis(layers, route)
    station = np.concatenate(([0.0], np.cumsum(np.hypot(*np.diff(route[:, :2], axis=0).T))))
    covered = axis["cover"] >= 128
    runs, start = [], None
    for i, flag in enumerate(covered):
        if flag and start is None:
            start = i
        if not flag and start is not None:
            runs.append((station[start], station[i - 1]))
            start = None
    if start is not None:
        runs.append((station[start], station[-1]))
    closed = float((axis["open"] < 128).mean())
    lines = [f"Acoustique : {layers.stats['seconds']:.1f} s, grille {layers.width}x{layers.height}, "
             f"{layers.stats['corridorCells']} cellules de couloir, {layers.stats['triangles']} triangles, "
             f"alignement {layers.stats['alignment']:.0%}",
             f"Tronçons couverts (cover >= 0,5 sur l'axe) : {len(runs)}"]
    lines += [f"  {a:.0f} m -> {b:.0f} m" for a, b in runs]
    lines.append(f"Part de l'axe avec open < 0,5 : {closed:.1%}")
    return "\n".join(lines)


def write_outputs(directory, layers, source_glb):
    directory = Path(directory)
    header = {"version": VERSION, "cellSizeMeters": layers.cell_size, "originX": layers.origin_x,
              "originY": layers.origin_y, "width": layers.width, "height": layers.height, "compression": "zlib",
              "layers": list(LAYERS), "generator": GENERATOR, "sourceGlb": source_glb}
    (directory / "acoustics.json").write_text(json.dumps(header, indent=2) + "\n", encoding="utf-8", newline="\n")
    raw = b"".join(layers.arrays[name].tobytes() for name in LAYERS)
    (directory / "acoustics.bin").write_bytes(zlib.compress(raw, 9))


def read_outputs(directory):
    directory = Path(directory)
    header = json.loads((directory / "acoustics.json").read_text(encoding="utf-8"))
    raw = zlib.decompress((directory / "acoustics.bin").read_bytes())
    size = header["width"] * header["height"]
    arrays = {name: np.frombuffer(raw, dtype=np.uint8, count=size, offset=i * size).reshape(header["height"], header["width"])
              for i, name in enumerate(header["layers"])}
    return header, arrays


# --- lecture des fichiers -------------------------------------------------------------------------

def _godot_to_iso(x, y, z):
    return -z, -x, y


def solids_from_stage(stage_dir):
    stage_dir = Path(stage_dir)
    solids, ignored = [], {}
    path = stage_dir / "obstacles.json"
    if path.exists():
        for box in json.loads(path.read_text(encoding="utf-8")):
            c, r, f, hs = box["center"], box["right"], box["front"], box["halfSize"]
            length = math.hypot(f["x"], f["y"]) or 1.0
            solids.append(Solid(c["x"], c["y"], f["x"] / length, f["y"] / length, hs["y"],
                                max(hs["x"], 0.05), c["z"] + hs["z"], CONCRETE))
    for name, table in (("trackside.json", TRACKSIDE), ("dressing.json", DRESSING)):
        path = stage_dir / name
        if not path.exists():
            continue
        for item in json.loads(path.read_text(encoding="utf-8")).get("instances", ()):
            entry = table.get(item["asset"])
            if entry is None:
                if name == "dressing.json" or item["asset"] not in ("pole", "street_lamp"):
                    ignored[item["asset"]] = ignored.get(item["asset"], 0) + 1
                continue
            h, half_u, half_v, material = entry
            yaw = math.radians(item.get("yawDeg", 0.0))
            x, y, z = _godot_to_iso(item["x"], item["y"], item["z"])
            ux, uy = _godot_to_iso(math.cos(yaw), 0.0, -math.sin(yaw))[:2]
            solids.append(Solid(x, y, ux, uy, half_u, half_v, z + h, material))
    return solids, ignored


def route_points(stage_dir):
    frames = json.loads((Path(stage_dir) / "route.json").read_text(encoding="utf-8"))["frames"]
    return np.array([[f["center"]["x"], f["center"]["y"], f["center"]["z"]] for f in frames])


def iter_glb_triangles(path, block=200_000):
    """Triangles ISO du .glb par blocs, primitive par primitive (memmap du tampon binaire)."""
    path = Path(path)
    with path.open("rb") as stream:
        magic, version, _ = struct.unpack("<4sII", stream.read(12))
        size, kind = struct.unpack("<I4s", stream.read(8))
        if (magic, version, kind) != (b"glTF", 2, b"JSON"):
            raise ValueError("glTF 2.0 binaire attendu")
        document = json.loads(stream.read(size))
        _, kind = struct.unpack("<I4s", stream.read(8))
        if kind != b"BIN\0":
            raise ValueError("tampon GLB intégré attendu")
        binary_offset = stream.tell()
    buffer = np.memmap(path, dtype=np.uint8, mode="r", offset=binary_offset)

    def accessor(index, components, types):
        info = document["accessors"][index]
        if info["componentType"] not in types or "sparse" in info or "bufferView" not in info:
            raise ValueError(f"accessor {index} non pris en charge")
        view = document["bufferViews"][info["bufferView"]]
        dtype = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[info["componentType"]])
        return np.ndarray((info["count"], components), dtype=dtype, buffer=buffer,
                          offset=view.get("byteOffset", 0) + info.get("byteOffset", 0),
                          strides=(view.get("byteStride", dtype.itemsize * components), dtype.itemsize))

    nodes = []

    def visit(index, parent):
        node = document["nodes"][index]
        world = parent @ local_transform(node)
        if "mesh" in node:
            nodes.append((node, world))
        for child in node.get("children", ()):
            visit(child, world)

    for root in document["scenes"][document.get("scene", 0)]["nodes"]:
        visit(root, np.eye(4))
    for node, matrix in nodes:
        flip = np.linalg.det(matrix[:3, :3]) < 0
        for primitive in document["meshes"][node["mesh"]]["primitives"]:
            if primitive.get("mode", 4) != 4:
                continue
            vertices = accessor(primitive["attributes"]["POSITION"], 3, (5126,))
            if "indices" in primitive:
                indices = accessor(primitive["indices"], 1, (5121, 5123, 5125))
                faces_total = len(indices) // 3
            else:
                indices, faces_total = None, len(vertices) // 3
            for start in range(0, faces_total, block):
                stop = min(start + block, faces_total)
                if indices is None:
                    ids = np.arange(start * 3, stop * 3)
                else:
                    ids = np.asarray(indices[start * 3:stop * 3, 0], dtype=np.int64)
                world = np.asarray(vertices[ids], dtype=np.float64) @ matrix[:3, :3].T + matrix[:3, 3]
                iso = world[:, [2, 0, 1]] * [-1, -1, 1]
                faces = iso.reshape(-1, 3, 3)
                yield faces[:, [0, 2, 1]] if flip else faces


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("stage", type=Path, help="dossier du circuit (content/stages/<id>)")
    parser.add_argument("--glb", help="nom du .glb (défaut : clé `visual` de stage.json)")
    parser.add_argument("--cell", type=float, default=2.0, help="taille de cellule en m (défaut 2)")
    parser.add_argument("--output", type=Path, help="dossier de sortie (défaut : le dossier du circuit)")
    args = parser.parse_args()
    stage = json.loads((args.stage / "stage.json").read_text(encoding="utf-8"))
    glb_name = args.glb or stage["visual"]
    solids, ignored = solids_from_stage(args.stage)
    if ignored:
        print("Types ignorés (comptés) : " + ", ".join(f"{k} {v}" for k, v in sorted(ignored.items())))
    try:
        layers = bake(iter_glb_triangles(args.stage / glb_name), route_points(args.stage), solids, args.cell)
    except AlignmentError as error:
        print(f"ÉCHEC : {error}", file=sys.stderr)
        return 1
    print(report(layers))
    write_outputs(args.output or args.stage, layers, Path(glb_name).name)
    return 0


if __name__ == "__main__":
    sys.exit(main())
