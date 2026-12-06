"""Relevé des ouvrages qui couvrent la piste : géométrie du GLB d'origine au-dessus de l'axe de route.json.

python -I tools/content/trackside/survey_overpasses.py --stage content/stages/<id> [--json <sortie.json>]
Lecture seule (GLB relu dans son état d'origine). Les triangles sont d'abord filtrés par une grille autour de l'axe
(couloir `--corridor`, défaut 14 m), puis seuls ceux-là sont repérés (station, écart latéral, hauteur au-dessus de la chaussée).
Un ouvrage = triangles à plus de `--min-clear` m au-dessus de la chaussée dans le couloir `--half` m de l'axe,
regroupés par station (écart `--gap`). Colonnes : station min/max, centre, longueur, largeur couverte, hauteur libre,
matériaux, nœuds. Ensuite : relevé des nœuds nommés `--names` (boîte, station, distance à l'axe).
"""
import argparse
import json
import os
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import glb_edit  # noqa: E402

CELL = 2.0  # m, taille de cellule de la grille de filtrage


def load_axis(route, step=1.0):
    """Axe rééchantillonné tous les `step` m : station, x, y (iso), z (hauteur), direction unitaire."""
    frames = route["frames"]
    st = np.array([f["station"] for f in frames], dtype=np.float64)
    xyz = np.array([(f["center"]["x"], f["center"]["y"], f["center"].get("z", 0.0)) for f in frames], dtype=np.float64)
    s = np.arange(st[0], st[-1], step)
    pts = np.stack([np.interp(s, st, xyz[:, k]) for k in range(3)], axis=1)
    d = np.gradient(pts[:, :2], axis=0)
    d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
    return s, pts, d


class Grid:
    """Cellule 2D -> indice de l'échantillon d'axe le plus proche, dans un couloir autour de l'axe."""

    def __init__(self, pts, corridor):
        self.origin = pts[:, :2].min(axis=0) - corridor - CELL
        size = np.ceil((pts[:, :2].max(axis=0) + corridor + CELL - self.origin) / CELL).astype(int)
        self.shape = (int(size[0]), int(size[1]))
        self.best = np.full(self.shape, -1, dtype=np.int32)
        dist = np.full(self.shape, np.inf)
        reach = int(np.ceil(corridor / CELL))
        offs = np.arange(-reach, reach + 1)
        for i, p in enumerate(pts[:, :2]):
            cx, cy = np.floor((p - self.origin) / CELL).astype(int)
            gx, gy = np.meshgrid(cx + offs, cy + offs, indexing="ij")
            centre = (np.stack([gx, gy], axis=-1) + 0.5) * CELL + self.origin
            d = np.linalg.norm(centre - p, axis=-1)
            sub = dist[gx, gy]
            better = d < sub
            sub[better] = d[better]
            dist[gx, gy] = sub
            cur = self.best[gx, gy]
            cur[better] = i
            self.best[gx, gy] = cur
        self.dist = dist

    def lookup(self, iso):
        cell = np.floor((iso - self.origin) / CELL).astype(int)
        ok = (cell >= 0).all(axis=1) & (cell[:, 0] < self.shape[0]) & (cell[:, 1] < self.shape[1])
        index = np.full(len(iso), -1, dtype=np.int64)
        index[ok] = self.best[cell[ok, 0], cell[ok, 1]]
        return index


def to_iso(glb_points):
    return np.column_stack([-glb_points[:, 2], -glb_points[:, 0]])


def parts(glb):
    """Itère (nom de nœud, matériau, sommets monde, faces)."""
    gltf = glb.gltf
    worlds = bru.mesh_world_matrices(gltf)
    names = {}
    for node in gltf["nodes"]:
        if "mesh" in node:
            names.setdefault(node["mesh"], []).append(node.get("name") or "@%d" % node["mesh"])
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        for primitive in mesh["primitives"]:
            if primitive.get("mode", 4) != 4:
                continue
            accessor = primitive["attributes"]["POSITION"]
            pos = bru.to_float(bru.read_accessor(glb, accessor), gltf["accessors"][accessor])
            ids = (bru.read_accessor(glb, primitive["indices"])[:, 0].astype(np.int64)
                   if "indices" in primitive else np.arange(len(pos)))
            if len(ids) < 3:
                continue
            faces = ids[: len(ids) // 3 * 3].reshape(-1, 3)
            material = primitive.get("material", -1)
            mname = gltf["materials"][material].get("name", "?") if material >= 0 else "(sans)"
            for k, matrix in enumerate(worlds.get(mesh_index, [])):
                node_names = names.get(mesh_index, ["?"])
                node = node_names[min(k, len(node_names) - 1)]
                yield node, mname, pos @ matrix[:3, :3].T + matrix[:3, 3], faces


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--stage", required=True)
    ap.add_argument("--json", help="sortie JSON des ouvrages")
    ap.add_argument("--corridor", type=float, default=14.0, help="demi-largeur du couloir de filtrage (m)")
    ap.add_argument("--half", type=float, default=12.0, help="demi-largeur de chaussée retenue pour un ouvrage (m)")
    ap.add_argument("--min-clear", type=float, default=3.5, help="hauteur libre minimale au-dessus de la chaussée (m)")
    ap.add_argument("--max-clear", type=float, default=14.0)
    ap.add_argument("--gap", type=float, default=6.0, help="écart de station séparant deux ouvrages (m)")
    ap.add_argument("--names", default=r"obj_dayt_tunnel|bldg_dayt_fandeck|bldg_dayt_stairs_metal")
    ap.add_argument("--min-triangles", type=int, default=20)
    args = ap.parse_args()
    with open(os.path.join(args.stage, "stage.json"), encoding="utf-8-sig") as h:
        stage = json.load(h)
    with open(os.path.join(args.stage, stage["route"]), encoding="utf-8-sig") as h:
        route = json.load(h)
    station, pts, fwd = load_axis(route)
    length = float(station[-1])
    grid = Grid(pts, args.corridor)
    name_re = re.compile(args.names)

    original = glb_edit.OriginalGlb(os.path.join(args.stage, stage["visual"]))
    hits = []  # (station, lateral, clear, node, material, area)
    named = {}  # nœud -> [min xyz, max xyz, stations, distances]
    try:
        glb = original.glb
        for node, mname, world, faces in parts(glb):
            iso = to_iso(world)
            # nœuds nommés : boîte et position par rapport à l'axe (sommets, grille large)
            if name_re.search(node):
                rec = named.setdefault(node, {"min": world.min(axis=0), "max": world.max(axis=0), "st": [], "d": []})
                rec["min"] = np.minimum(rec["min"], world.min(axis=0))
                rec["max"] = np.maximum(rec["max"], world.max(axis=0))
                pick = iso[np.linspace(0, len(iso) - 1, min(len(iso), 1500)).astype(int)]
                near = np.linalg.norm(pick[:, None, :] - pts[None, ::2, :2], axis=2)
                best = near.argmin(axis=1)
                rec["st"].append(station[::2][best])
                rec["d"].append(near[np.arange(len(best)), best])
            cent = world[faces].mean(axis=1)
            ciso = to_iso(cent)
            idx = grid.lookup(ciso)
            ok = idx >= 0
            if not ok.any():
                continue
            ci, ciso, cent, sub = idx[ok], ciso[ok], cent[ok], faces[ok]
            rel = ciso - pts[ci, :2]
            lateral = rel[:, 0] * -fwd[ci, 1] + rel[:, 1] * fwd[ci, 0]
            along = rel[:, 0] * fwd[ci, 0] + rel[:, 1] * fwd[ci, 1]
            clear = cent[:, 1] - pts[ci, 2]
            keep = (np.abs(lateral) <= args.half) & (clear >= args.min_clear) & (clear <= args.max_clear)
            if not keep.any():
                continue
            tri = world[sub[keep]]
            e1, e2 = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]
            area = 0.5 * np.linalg.norm(np.cross(e1, e2), axis=1)
            for s, l, c, a in zip(station[ci[keep]] + along[keep], lateral[keep], clear[keep], area):
                hits.append((float(s), float(l), float(c), node, mname, float(a)))
    finally:
        original.close()

    print("TRIANGLES au-dessus de la chaussée : %d" % len(hits))
    hits.sort()
    groups, cur = [], []
    for h in hits:
        if cur and h[0] - cur[-1][0] > args.gap:
            groups.append(cur)
            cur = []
        cur.append(h)
    if cur:
        groups.append(cur)
    structures = []
    for g in groups:
        if len(g) < args.min_triangles:
            continue
        arr = np.array([(h[0], h[1], h[2], h[5]) for h in g])
        s0, s1 = arr[:, 0].min(), arr[:, 0].max()
        lat = arr[:, 1]
        # largeur couverte : étendue latérale des triangles de plus de 1 m² (toit), sinon de tous
        big = arr[:, 3] > 1.0
        lat_b = lat[big] if big.any() else lat
        clear_b = arr[big, 2] if big.any() else arr[:, 2]
        mats = {}
        for h in g:
            mats[h[4]] = mats.get(h[4], 0.0) + h[5]
        nodes = {}
        for h in g:
            nodes[h[3]] = nodes.get(h[3], 0) + 1
        structures.append({
            "stationStart": round(float(s0), 1), "stationEnd": round(float(s1), 1),
            "triangles": len(g), "area": round(float(arr[:, 3].sum()), 1),
            "lateralMin": round(float(lat_b.min()), 1), "lateralMax": round(float(lat_b.max()), 1),
            "clearMin": round(float(clear_b.min()), 2), "clearMed": round(float(np.median(clear_b)), 2),
            "materials": sorted(mats, key=mats.get, reverse=True)[:4],
            "nodes": sorted(nodes, key=nodes.get, reverse=True)[:4],
        })
    print("OUVRAGES candidats : %d (>= %d triangles)" % (len(structures), args.min_triangles))
    for s in structures:
        print("  st %7.1f-%7.1f  n=%6d aire=%8.1f lat %6.1f..%6.1f  libre min %5.2f med %5.2f  %s | %s"
              % (s["stationStart"], s["stationEnd"], s["triangles"], s["area"], s["lateralMin"], s["lateralMax"],
                 s["clearMin"], s["clearMed"], ",".join(s["materials"]), ",".join(s["nodes"])))
    print("NOEUDS nommés (%s) : %d" % (args.names, len(named)))
    out_named = {}
    for node in sorted(named):
        rec = named[node]
        if rec["st"]:
            st, d = np.concatenate(rec["st"]), np.concatenate(rec["d"])
            info = "station %.0f..%.0f dist min %.1f med %.1f" % (st.min(), st.max(), d.min(), np.median(d))
        else:
            info = "hors couloir (%d sommets)" % rec.get("far", 0)
        out_named[node] = {"min": [round(float(v), 1) for v in rec["min"]], "max": [round(float(v), 1) for v in rec["max"]], "info": info}
        print("  %-52s %s  boite %s..%s" % (node, info, out_named[node]["min"], out_named[node]["max"]))
    if args.json:
        with open(args.json, "w", encoding="utf-8", newline="\n") as h:
            json.dump({"length": length, "structures": structures, "named": out_named}, h, indent=1)


if __name__ == "__main__":
    main()
