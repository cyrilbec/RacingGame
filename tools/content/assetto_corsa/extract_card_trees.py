"""Extrait les arbres en cartes d'un circuit (GLB) vers vegetation.json.

Format produit : content/stages/README.md, « Arbres 3D ».

python -I tools/content/assetto_corsa/extract_card_trees.py --stage <dossier du circuit> --config <config.json>
       [--report <json>] [--sheet <png>]

Inventaire seul (aucun vegetation.json écrit) :
python -I tools/content/assetto_corsa/extract_card_trees.py --stage <dossier du circuit>
       --inventory [--csp-list <tree_pos_3D.txt>] [--report <json>]
"""
import argparse
import io
import json
import os
import random
import re
import struct
import sys
from collections import defaultdict

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
sys.path.insert(0, HERE)
from glb_geometry import local_transform  # noqa: E402
from remap_species import REMAP_SEED, VARIANTS, remap_trees  # noqa: E402

FOOT_DROP_M = 0.2
MERGE_M = 1.0
ROAD_CHECK_MAX_M = 8.0
ROAD_SAMPLES = 20000
# Registre unique des essences, partagé avec les outils Blender et le client.
with open(os.path.join(HERE, "..", "..", "..", "content", "vegetation", "species.json"), encoding="utf-8") as _f:
    SPECIES = tuple(e["id"] for e in json.load(_f)["species"])
SPECIES += tuple(s for s in VARIANTS if s not in SPECIES)  # essences ajoutees au plan 66, acceptees avant leur entree au registre
TREE_MATERIAL = re.compile(r"(?i)palm|(?<!s)tree|leaf|leaves|frond|trunk|bark|foliage")  # (?<!s) : pas « street »
CSP_LINE = re.compile(r"^\s*tree:\s*([A-Za-z0-9_]+)\.bin\s*;\s*([-\d.]+)\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*;.*?size=\s*([\d.]+)")
CSP_MATCH_M = 3.0
WELD_M = 0.001
GROUND_CELL_M = 8.0
GROUND_UP_MIN = 0.5  # face porteuse : normale à moins de 60 deg de la verticale
CARD_MAX_TRIANGLES = 64  # arbre en cartes : 4 à 64 triangles ; arbre 3D : 324 et plus (Long Beach)
MIN_TREE_HEIGHT_M = 4.0


class ExtractError(Exception):
    pass


class Glb:
    """Lecture ciblée : chunk JSON, puis accesseurs lus à la demande dans le chunk BIN (memmap)."""

    def __init__(self, path):
        with open(path, "rb") as stream:
            magic, version, _ = struct.unpack("<4sII", stream.read(12))
            size, kind = struct.unpack("<I4s", stream.read(8))
            if (magic, version, kind) != (b"glTF", 2, b"JSON"):
                raise ExtractError("GLB glTF 2.0 attendu")
            self.document = json.loads(stream.read(size))
            bin_size, kind = struct.unpack("<I4s", stream.read(8))
            if kind != b"BIN\0":
                raise ExtractError("chunk BIN attendu")
            self.bin_offset = stream.tell()
            self.bin_size = bin_size
        self.buffer = np.memmap(path, dtype=np.uint8, mode="r", offset=self.bin_offset, shape=(bin_size,))

    def accessor(self, index):
        acc = self.document["accessors"][index]
        view = self.document["bufferViews"][acc["bufferView"]]
        dtype = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[acc["componentType"]])
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[acc["type"]]
        data = np.ndarray((acc["count"], n), dtype=dtype, buffer=self.buffer,
                          offset=view.get("byteOffset", 0) + acc.get("byteOffset", 0),
                          strides=(view.get("byteStride", dtype.itemsize * n), dtype.itemsize))
        data = np.array(data)
        if acc.get("normalized") and dtype.kind == "u":
            data = data.astype(np.float64) / np.iinfo(dtype).max
        return data

    def image_bytes(self, material_name):
        doc = self.document
        for mat in doc["materials"]:
            if mat.get("name") == material_name:
                tex = mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]
                image = doc["images"][doc["textures"][tex]["source"]]
                view = doc["bufferViews"][image["bufferView"]]
                start = view.get("byteOffset", 0)
                return bytes(self.buffer[start:start + view["byteLength"]])
        raise ExtractError(f"matériau {material_name!r} introuvable")

    def world_nodes(self):
        doc = self.document
        scene = doc["scenes"][doc.get("scene", 0)]
        stack = [(i, np.eye(4)) for i in scene["nodes"]]
        while stack:
            index, parent = stack.pop()
            node = doc["nodes"][index]
            world = parent @ local_transform(node)
            if "mesh" in node:
                yield index, node, world
            stack.extend((c, world) for c in node.get("children", ()))

    def primitives(self, names, with_uv=True):
        """(matériau, positions monde Godot, uv|None, faces) pour les primitives des matériaux donnés."""
        doc = self.document
        wanted = {i for i, m in enumerate(doc["materials"]) if m.get("name") in names}
        for _, node, world in sorted(self.world_nodes(), key=lambda t: t[0]):
            for prim in doc["meshes"][node["mesh"]]["primitives"]:
                if prim.get("material") not in wanted or prim.get("mode", 4) != 4:
                    continue
                pos = self.accessor(prim["attributes"]["POSITION"]).astype(np.float64)
                pos = pos @ world[:3, :3].T + world[:3, 3]
                uv = None
                if with_uv:
                    uv = self.accessor(prim["attributes"]["TEXCOORD_0"]).astype(np.float64)
                if "indices" in prim:
                    ids = self.accessor(prim["indices"])[:, 0].astype(np.int64)
                else:
                    ids = np.arange(len(pos))
                yield doc["materials"][prim["material"]]["name"], pos, uv, ids.reshape(-1, 3)


class UnionFind:
    def __init__(self, n):
        self.parent = list(range(n))

    def find(self, a):
        parent = self.parent
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    def union(self, a, b):
        a, b = self.find(a), self.find(b)
        if a != b:
            self.parent[max(a, b)] = min(a, b)


def components(pos, faces, weld=False):
    """Composantes connexes d'une primitive : (indices des sommets, nombre de triangles).

    `weld` relie aussi les sommets de même position (à WELD_M près) : cartes en étoile dont chaque triangle a ses sommets.
    """
    used = np.unique(faces)
    local = np.full(len(pos), -1, dtype=np.int64)
    local[used] = np.arange(len(used))
    key = np.arange(len(used))
    if weld and len(used):
        key = np.unique(np.round(pos[used] / WELD_M).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1)
    uf = UnionFind(int(key.max()) + 1 if len(key) else 0)
    f = key[local[faces]]
    for a, b, c in f:
        uf.union(a, b)
        uf.union(a, c)
    roots = np.array([uf.find(k) for k in key])
    tri_count = dict(zip(*np.unique(roots[local[faces[:, 0]]], return_counts=True)))
    return [(used[roots == root], int(tri_count[root])) for root in np.unique(roots)]


def cards_of(glb, names, weld=False):
    """Une carte par composante connexe : dict(pos, uv) avec les sommets de la carte."""
    cards = []
    for _, pos, uv, faces in glb.primitives(names):
        for sel, _ in components(pos, faces, weld):
            card_uv = uv[sel]
            # Les UV peuvent sortir de [0, 1] (v négatif) : le sampler répète l'atlas, on replie la carte entière.
            card_uv = card_uv - np.floor((card_uv.min(axis=0) + card_uv.max(axis=0)) / 2)
            cards.append((pos[sel], card_uv))
    return cards


def merge_cards(cards, radius=MERGE_M):
    """Fusion des cartes dont les centres (x, z) sont à moins de `radius` : liste de listes d'indices."""
    centers = np.array([c[0][:, [0, 2]].mean(axis=0) for c in cards]) if cards else np.zeros((0, 2))
    grid = defaultdict(list)
    keys = np.floor(centers / radius).astype(int)
    for i, (kx, kz) in enumerate(keys):
        grid[kx, kz].append(i)
    uf = UnionFind(len(cards))
    for i, (kx, kz) in enumerate(keys):
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for j in grid.get((kx + dx, kz + dz), ()):
                    if j > i and np.hypot(*(centers[i] - centers[j])) < radius:
                        uf.union(i, j)
    groups = defaultdict(list)
    for i in range(len(cards)):
        groups[uf.find(i)].append(i)
    return [groups[k] for k in sorted(groups)]


def ground_below(glb, excluded, feet):
    """Pour chaque pied (x, y, z), hauteur de la plus haute face porteuse située à la verticale sous lui ; NaN si aucune.

    Les matériaux `excluded` (les arbres remplacés) ne portent rien ; le sens des faces est ignoré.
    """
    names = {m.get("name") for m in glb.document["materials"]} - set(excluded)
    found = []
    for _, pos, _, faces in glb.primitives(names, with_uv=False):
        tri = pos[faces]
        normal = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        length = np.linalg.norm(normal, axis=1)
        found.append(tri[(length > 1e-9) & (np.abs(normal[:, 1]) > GROUND_UP_MIN * length)])
    out = np.full(len(feet), np.nan)
    if not found:
        return out
    tri = np.concatenate(found)
    low = np.floor(tri[:, :, [0, 2]].min(axis=1) / GROUND_CELL_M).astype(int)
    high = np.floor(tri[:, :, [0, 2]].max(axis=1) / GROUND_CELL_M).astype(int)
    keys = [tuple(k) for k in np.floor(np.asarray(feet)[:, [0, 2]] / GROUND_CELL_M).astype(int)]
    cells = {k: [] for k in keys}
    wanted = np.array(sorted(cells))
    for i in np.nonzero((high >= wanted.min(axis=0)).all(axis=1) & (low <= wanted.max(axis=0)).all(axis=1))[0]:
        for cx in range(low[i, 0], high[i, 0] + 1):
            for cz in range(low[i, 1], high[i, 1] + 1):
                if (cx, cz) in cells:
                    cells[cx, cz].append(i)
    for n, (x, y, z) in enumerate(feet):
        near = tri[np.array(cells[keys[n]], dtype=int)]
        a, b, c = near[:, 0], near[:, 1], near[:, 2]
        det = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])
        det = np.where(np.abs(det) < 1e-9, np.nan, det)
        u = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / det
        v = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / det
        w = 1.0 - u - v
        height = u * a[:, 1] + v * b[:, 1] + w * c[:, 1]
        under = (u >= -1e-9) & (v >= -1e-9) & (w >= -1e-9) & (height <= y + FOOT_DROP_M)
        if under.any():
            out[n] = height[under].max()
    return out


def classify_card(uc, aspect, t):
    if uc >= t["palmU"]:
        return "washingtonia" if aspect < t["washingtoniaAspect"] else "sabal"
    if aspect >= t["liveOakAspect"]:
        return "live_oak"
    if aspect >= t["laurelAspect"]:
        return "laurel_oak"
    return "slender_oak"


def axis_godot(route):
    pts = np.array([[f["center"]["x"], f["center"]["y"], f["center"]["z"]] for f in route["frames"]])
    return np.stack([-pts[:, 1], -pts[:, 0]], axis=1)  # (x, z) Godot


def distance_to_axis(points, axis, chunk=512):
    a, b = axis[:-1], axis[1:]
    ab = b - a
    denom = np.maximum((ab * ab).sum(axis=1), 1e-12)
    out = np.empty(len(points))
    for s in range(0, len(points), chunk):
        p = points[s:s + chunk][:, None, :]
        t = np.clip(((p - a) * ab).sum(axis=2) / denom, 0, 1)
        closest = a + t[:, :, None] * ab
        out[s:s + chunk] = np.sqrt(((p - closest) ** 2).sum(axis=2)).min(axis=1)
    return out


def extract(stage, config):
    glb = Glb(os.path.join(stage, next(n for n in os.listdir(stage) if n.endswith(".glb"))))
    thresholds = config.get("thresholds", {})
    fixed = config.get("cardSpecies")  # {matériau: essence ou null (classé par UV)} : un atlas par matériau, sinon un atlas unique (Sebring)
    weld = bool(config.get("weldCards", False))
    unknown = sorted({s for s in (fixed or {}).values() if s is not None and s not in SPECIES})
    if unknown:
        raise ExtractError(f"cardSpecies : essence(s) absente(s) de content/vegetation/species.json : {', '.join(unknown)}")
    unknown = sorted({r["species"] for r in config.get("cardRegions", [])} - set(SPECIES))
    if unknown:
        raise ExtractError(f"cardRegions : essence(s) absente(s) de content/vegetation/species.json : {', '.join(unknown)}")
    min_height = float(config.get("minHeightM", 0.0))
    min_height_by_material = {k: float(v) for k, v in config.get("minHeightByMaterialM", {}).items()}  # hauteur minimale propre à un matériau
    late_cards = set(config.get("lateCards", []))  # matériaux de `cardSpecies` dont les arbres se rangent après les autres
    regions = config.get("cardRegions", [])  # [{material, species, box: [u0, v0, u1, v1]}] : essence imposée par la région d'atlas du centre de la carte
    with open(os.path.join(stage, "route.json"), encoding="utf-8") as f:
        axis = axis_godot(json.load(f))
    with open(os.path.join(stage, "stage.json"), encoding="utf-8") as f:
        half = float(json.load(f)["rubber"]["halfWidthMeters"])
    half = float(config.get("clearanceM", half))  # demi-largeur du couloir dégagé

    # Contrôle du repère
    road = [pos for _, pos, _, _ in glb.primitives({config["roadCheck"]}, with_uv=False)]
    if not road:
        raise ExtractError("repère route/visuel incohérent : aucun asphalte")
    road = np.concatenate(road)[:, [0, 2]]
    if len(road) > ROAD_SAMPLES:
        road = road[np.linspace(0, len(road) - 1, ROAD_SAMPLES).astype(int)]
    check = float(np.median(distance_to_axis(road, axis)))
    if not check < ROAD_CHECK_MAX_M:
        raise ExtractError(f"repère route/visuel incohérent : médiane d'asphalte {check:.1f} m >= {ROAD_CHECK_MAX_M} m")

    # Cartes -> arbres
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    atlases = list(fixed) if fixed else config["cards"][:1]
    images = {name: Image.open(io.BytesIO(glb.image_bytes(name))) for name in atlases}
    trees = []  # dict(foot, height, rect, species)
    for material in (fixed or {None: None}):
        atlas = material or atlases[0]
        width, height = images[atlas].size
        cards = cards_of(glb, {material} if material else set(config["cards"]), weld)
        for group in merge_cards(cards):
            pos = np.concatenate([cards[i][0] for i in group])
            uv = np.concatenate([cards[i][1] for i in group])
            if pos[:, 1].max() - pos[:, 1].min() < min_height_by_material.get(material, min_height):
                continue
            rect = (uv[:, 0].min() * width, uv[:, 1].min() * height, uv[:, 0].max() * width, uv[:, 1].max() * height)
            uc = (rect[0] + rect[2]) / 2 / width
            vc = (rect[1] + rect[3]) / 2 / height
            aspect = (rect[2] - rect[0]) / max(rect[3] - rect[1], 1e-9)
            species = (fixed[material] if fixed else None) or classify_card(uc, aspect, thresholds)
            for region in regions:
                u0, v0, u1, v1 = region["box"]
                if region["material"] == atlas and u0 <= uc < u1 and v0 <= vc < v1:
                    species = region["species"]
            trees.append({
                "x": pos[:, 0].mean(), "y": pos[:, 1].min() - FOOT_DROP_M, "z": pos[:, 2].mean(),
                "heightM": pos[:, 1].max() - pos[:, 1].min(), "rect": rect, "card": True, "atlas": atlas,
                "bush": bool(fixed) and fixed.get(material) == "scrub", "late": material in late_cards,
                "species": species, "sheetSpecies": None,
            })
    trunks = cards_of(glb, {config["palmTrunks"]}) if config.get("palmTrunks") else []
    for group in merge_cards(trunks) if trunks else []:
        pos = np.concatenate([trunks[i][0] for i in group])
        trunk_h = pos[:, 1].max() - pos[:, 1].min()
        h = trunk_h + 1.5
        trees.append({
            "x": pos[:, 0].mean(), "y": pos[:, 1].min(), "z": pos[:, 2].mean(), "heightM": h,
            "rect": None, "card": False,
            "species": "washingtonia" if h >= thresholds["bridgeWashingtoniaM"] else "sabal",
        })

    for t in trees:
        t["sheetSpecies"] = t["species"]

    # Dégagement de piste
    feet = np.array([[t["x"], t["z"]] for t in trees]).reshape(-1, 2)
    dist = distance_to_axis(feet, axis) if len(trees) else np.zeros(0)
    kept, removed, flipped = [], 0, 0
    for t, d in zip(trees, dist):
        if d < half:
            removed += 1
            continue
        t["rMaxM"] = max(1.0, d - half - 1.5)
        if t["species"] in ("live_oak", "laurel_oak") and t["rMaxM"] < 2.5:
            t["species"] = "slender_oak"
            flipped += 1
        kept.append(t)
    # Buissons après les arbres : les arbres gardent leur rang, donc leur variante et leur lacet (graine par rang).
    # `lateCards` : cartes ajoutées après coup, rangées après les arbres existants (même raison : variante et lacet par rang).
    kept.sort(key=lambda t: (t.get("bush", False), t.get("late", False), round(t["x"], 2), round(t["z"], 2)))
    # Pieds en l'air (cartes posées au-dessus du terrain) : descendus sur le sol, sur demande de la configuration.
    snapped = []
    if "snapToGroundM" in config and kept:
        # Matériaux à essence fixe « scrub » (buissons) : gardés comme sol, les pieds des arbres existants ne bougent pas.
        replaced = [*(m for m in config["cards"] if not (fixed and fixed.get(m) == "scrub")), *(config[k] for k in ("palmFronds", "palmTrunks") if config.get(k))]
        ground = ground_below(glb, replaced, [(t["x"], t["y"], t["z"]) for t in kept])
        for t, g in zip(kept, ground):
            if t["y"] - g > float(config["snapToGroundM"]):  # NaN : aucun sol dessous, pied inchangé
                snapped.append(t["y"] - g)
                t["y"] = g - FOOT_DROP_M
    out = []
    for i, t in enumerate(kept):
        rnd = random.Random(39 * 1_000_003 + i)
        out.append({
            "species": t["species"], "variant": rnd.randrange(VARIANTS.get(t["species"], 3)),
            "x": round(float(t["x"]), 2), "y": round(float(t["y"]), 2), "z": round(float(t["z"]), 2),
            "yawDeg": round(rnd.uniform(0, 360), 1),
            "heightM": round(float(t["heightM"]), 2), "rMaxM": round(float(t["rMaxM"]), 2),
        })
    if "remap" in config:  # plan 67 : même remplacement que remap_species.py, avant l'écriture
        out = remap_trees(out, config["remap"], REMAP_SEED)
    document = {
        "schemaVersion": 1,
        **({"clearanceM": config["clearanceM"]} if "clearanceM" in config else {}),
        "replacesMaterials": [*config["cards"], *(config[k] for k in ("palmFronds", "palmTrunks") if config.get(k))],
        "trees": out,
    }
    heights = np.array([t["heightM"] for t in out]) if out else np.zeros(1)
    by_species = {s: {"count": 0, "variants": [0] * VARIANTS.get(s, 3)} for s in SPECIES}
    for t in out:
        by_species[t["species"]]["count"] += 1
        if "variant" in t:  # retiré par le remplacement (remap) : pas de variante
            by_species[t["species"]]["variants"][t["variant"]] += 1
    report = {
        "total": len(out), "species": by_species,
        "heightM": {"p10": round(float(np.percentile(heights, 10)), 2),
                    "p50": round(float(np.percentile(heights, 50)), 2),
                    "p90": round(float(np.percentile(heights, 90)), 2)},
        "removedOnRoad": removed, "flippedToSlender": flipped, "bridgePalms": sum(1 for t in kept if not t["card"]),
        "roadCheckMedianM": round(check, 2), "thresholds": thresholds,
    }
    if "snapToGroundM" in config:
        report["snappedToGround"] = len(snapped)
        report["maxDropM"] = round(float(max(snapped, default=0.0)), 2)
    return document, report, trees, images


def read_csp_list(path):
    """Arbres de la liste CSP, convertis dans le repère Godot : (x, y, z) AC -> (z, y, -x)."""
    trees = []
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            found = CSP_LINE.match(line)
            if found:
                x, y, z, size = (float(v) for v in found.group(2, 3, 4, 5))
                trees.append({"name": found.group(1), "x": z, "y": y, "z": -x, "size": size})
    return trees


def match_positions(csp, groups, radius=CSP_MATCH_M):
    """(positions CSP ayant un groupe à moins de `radius` en plan, groupes ayant une position CSP à moins de `radius`)."""
    csp = np.asarray(csp, dtype=np.float64).reshape(-1, 2)
    groups = np.asarray(groups, dtype=np.float64).reshape(-1, 2)
    csp_hit, group_hit = np.zeros(len(csp), dtype=bool), np.zeros(len(groups), dtype=bool)
    for i, p in enumerate(csp):
        near = np.hypot(*(groups - p).T) < radius
        csp_hit[i] = near.any()
        group_hit |= near
    return int(csp_hit.sum()), int(group_hit.sum())


def material_kind(median_triangles, median_height):
    """`petit` (sous MIN_TREE_HEIGHT_M), `carte` (au plus CARD_MAX_TRIANGLES par arbre) ou `3D`."""
    if median_height < MIN_TREE_HEIGHT_M:
        return "petit"
    return "carte" if median_triangles <= CARD_MAX_TRIANGLES else "3D"


def choose_rule(card_groups):
    """`R2` : des arbres en cartes à remplacer (les arbres 3D du décor restent) ; `AUCUN` : rien à remplacer."""
    return "R2" if card_groups else "AUCUN"


def inventory(stage, csp_path=None):
    """Inventaire des arbres du GLB, par matériau (composantes soudées puis fusion à MERGE_M) ; lecture seule."""
    glb = Glb(os.path.join(stage, next(n for n in os.listdir(stage) if n.endswith(".glb"))))
    names = sorted({m["name"] for m in glb.document["materials"] if TREE_MATERIAL.search(m.get("name", ""))})
    groups, materials = [], {}  # groupe : dict(x, z, heightM, triangles, kind)
    for name in names:
        cards, triangles = [], []
        for _, pos, _, faces in glb.primitives({name}, with_uv=False):
            for sel, count in components(pos, faces, weld=True):
                cards.append((pos[sel], None))
                triangles.append(count)
        mine = []
        for group in merge_cards(cards):
            pos = np.concatenate([cards[i][0] for i in group])
            mine.append({"x": pos[:, 0].mean(), "z": pos[:, 2].mean(), "heightM": float(np.ptp(pos[:, 1])),
                         "triangles": sum(triangles[i] for i in group)})
        if not mine:
            continue
        tri = float(np.median([g["triangles"] for g in mine]))
        height = round(float(np.median([g["heightM"] for g in mine])), 2)
        kind = material_kind(tri, height)
        materials[name] = {"groups": len(mine), "medianTrianglesPerGroup": tri, "medianHeightM": height, "kind": kind}
        groups += [dict(g, kind=kind) for g in mine]
    cards = [g for g in groups if g["kind"] == "carte"]
    report = {
        "materials": materials,
        "kn5Groups": len(groups), "cardGroups": len(cards), "groups3D": sum(g["kind"] == "3D" for g in groups),
        "cardMaterials": [n for n, m in materials.items() if m["kind"] == "carte"],
        "medianTrianglesPerGroup": float(np.median([g["triangles"] for g in groups])) if groups else 0.0,
    }
    if csp_path:  # information seulement : la liste CSP ne décide plus de la règle
        csp = read_csp_list(csp_path)
        report["cspTrees"] = len(csp)
        report["cspMatched"], report["kn5Matched"] = match_positions(
            [(t["x"], t["z"]) for t in csp], [(g["x"], g["z"]) for g in groups if g["kind"] != "petit"])
    report["rule"] = choose_rule(len(cards))
    return report


def render_sheet(trees, images, path):
    from PIL import Image, ImageDraw
    rects = {}
    for t in trees:
        if t["rect"] is None:
            continue
        key = (t["atlas"], *(int(round(v)) for v in t["rect"]))
        entry = rects.setdefault(key, {"count": 0, "species": t["sheetSpecies"]})
        entry["count"] += 1
    rgba = {name: image.convert("RGBA") for name, image in images.items()}
    cell, label, cols = 200, 30, 8
    keys = sorted(rects, key=lambda k: (-rects[k]["count"], k))
    rows = max(1, (len(keys) + cols - 1) // cols)
    sheet = Image.new("RGB", (cols * cell, rows * (cell + label)), (70, 70, 70))
    draw = ImageDraw.Draw(sheet)
    for n, key in enumerate(keys):
        crop = rgba[key[0]].crop(key[1:])
        crop.thumbnail((cell - 8, cell - 8))
        tile = Image.new("RGBA", crop.size, (120, 120, 120, 255))
        tile.alpha_composite(crop)
        x, y = (n % cols) * cell, (n // cols) * (cell + label)
        sheet.paste(tile.convert("RGB"), (x + 4, y + 4))
        w, h = key[3] - key[1], key[4] - key[2]
        atlas_width = images[key[0]].size[0]
        draw.text((x + 4, y + cell), f"#{n} x{rects[key]['count']} {rects[key]['species']}", fill=(255, 255, 255))
        draw.text((x + 4, y + cell + 12), f"{w}x{h} asp {w / max(h, 1):.2f} uc {(key[1] + key[3]) / 2 / atlas_width:.2f}",
                  fill=(200, 200, 200))
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    sheet.save(path)


def write_json(path, data):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(data)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--stage", required=True)
    parser.add_argument("--config")
    parser.add_argument("--report")
    parser.add_argument("--sheet")
    parser.add_argument("--inventory", action="store_true", help="inventaire seul, aucun vegetation.json écrit")
    parser.add_argument("--csp-list", help="liste d'arbres CSP (tree_pos_3D.txt), avec --inventory (information)")
    args = parser.parse_args(argv)
    if args.inventory:
        if args.config or args.sheet:
            parser.error("--inventory n'accepte ni --config ni --sheet")
        try:
            report = inventory(args.stage, args.csp_list)
        except (ExtractError, KeyError, OSError, StopIteration, ValueError) as error:
            print(f"Erreur : {error}", file=sys.stderr)
            return 1
        if args.report:
            write_json(args.report, json.dumps(report, indent=2) + "\n")
        print(", ".join(f"{k} {v}" for k, v in report.items() if k not in ("materials", "cardMaterials")))
        print("cartes : " + ", ".join(report["cardMaterials"]))
        return 0
    if not args.config or args.csp_list:
        parser.error("--config requis ; --csp-list n'est accepté qu'avec --inventory")
    try:
        with open(args.config, encoding="utf-8") as f:
            config = json.load(f)
        document, report, trees, images = extract(args.stage, config)
    except (ExtractError, KeyError, OSError, ValueError) as error:
        print(f"Erreur : {error}", file=sys.stderr)
        return 1
    head = {k: v for k, v in document.items() if k != "trees"}
    lines = ",\n".join("    " + json.dumps(t, separators=(", ", ": ")) for t in document["trees"])
    text = json.dumps(head, indent=2)[:-2] + ',\n  "trees": [\n' + lines + "\n  ]\n}\n"
    write_json(os.path.join(args.stage, "vegetation.json"), text)
    if args.report:
        write_json(args.report, json.dumps(report, indent=2) + "\n")
    if args.sheet:
        render_sheet(trees, images, args.sheet)
    print(f"{report['total']} arbres, {report['removedOnRoad']} retirés, {report['flippedToSlender']} basculés, "
          f"contrôle asphalte {report['roadCheckMedianM']} m")
    return 0


if __name__ == "__main__":
    sys.exit(main())
