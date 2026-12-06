"""Mobilier urbain d'un lot (familles `street_lamp`, `pole`, `traffic_light`, `hydrant` de `objects.families`) : reconnaît les
ensembles d'origine par leur forme, les remplace par des instances de `content/trackside/` et retire leurs triangles. Tout ce qui ne
correspond pas à une forme reconnue reste d'origine. Appelé par `place_objects.py` ; tout le circuit est traité (ni station ni
distance à l'axe). Repère et `yawDeg` : ceux de `place_objects.py`.

- `hydrant` : amas de composantes d'une borne incendie ;
- `pole` : poteau de grillage à retour (composante haute et mince) et ses colliers ;
- `street_lamp` : lampadaire à crosse simple d'un seul tenant (mât, bras, tête) ;
- `traffic_light` : boîtier de feu, colonne de trois modules ; mât et potence restent d'origine.

`street_lamp` et `traffic_light` partagent les mêmes images : chacun reconnaît sa forme parmi les composantes des deux familles.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
from place_objects import image_name, label_components, local_axes, yaw_from_x, yaw_from_z  # noqa: E402

FAMILIES = ("street_lamp", "pole", "traffic_light", "hydrant")
LAMP_FAMILIES = ("street_lamp", "traffic_light")
WELD = 0.002

HYDRANT_GAP = 0.05
HYDRANT_HEIGHT = (0.7, 1.25)
HYDRANT_MAX_EXTENT = 0.7

POLE_HEIGHT = (2.4, 3.6)
POLE_MAX_WIDTH = 0.15       # côté court de l'emprise
POLE_MAX_LENGTH = 0.85      # côté long (retour compris)
CLAMP_MAX = 0.2
CLAMP_REACH = 0.12
POLE_KNEE = 0.81            # hauteur du coude rapportée à la hauteur totale

LAMP_GAP = 0.25
LAMP_HEIGHT = (8.0, 14.5)
LAMP_REACH = (1.4, 5.0)
LAMP_HALF_WIDTH = 0.42      # écart au plan vertical mât - tête
LAMP_BEHIND = 0.45          # rien derrière le mât (double crosse)
LAMP_ARM_FROM = 0.65        # tout ce qui s'écarte du mât est au-dessus de cette fraction de la hauteur (potences de feux)

MODULE_HEIGHT = (0.27, 0.38)
MODULE_EXTENT = (0.12, 0.8)
MODULE_COLUMN = 0.3         # écart plan entre modules d'une même colonne
MODULE_PITCH = (0.3, 0.55)
HEAD_HEIGHT = (0.95, 1.45)


def split(world, faces, family, mesh=0, prim=0):
    """Composantes (sommets soudés à 2 mm) d'une primitive."""
    _, weld = np.unique(np.round(world / WELD).astype(np.int64), axis=0, return_inverse=True)
    labels = label_components(faces, weld.reshape(-1))
    order = np.argsort(labels, kind="stable")
    cuts = np.nonzero(np.diff(labels[order]))[0] + 1
    parts = []
    for rows in np.split(order, cuts):
        verts = world[np.unique(faces[rows])]
        parts.append({"family": family, "mesh": mesh, "prim": prim, "rows": np.sort(rows), "verts": verts,
                      "lo": verts.min(axis=0), "hi": verts.max(axis=0)})
    return parts


def read_parts(original, families):
    """Composantes des primitives dont l'image de couleur de base est rattachée à une famille de mobilier."""
    gltf, glb = original.gltf, original.glb
    worlds = bru.mesh_world_matrices(gltf)
    parts = []
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        matrices = worlds.get(mesh_index, [])
        for prim_index, prim in enumerate(mesh["primitives"]):
            if "material" not in prim or len(matrices) != 1 or prim.get("mode", 4) != 4:
                continue
            family = families.get(image_name(gltf, gltf["materials"][prim["material"]]))
            if family not in FAMILIES:
                continue
            accessor = prim["attributes"]["POSITION"]
            pos = bru.to_float(bru.read_accessor(glb, accessor), gltf["accessors"][accessor])
            world = pos @ matrices[0][:3, :3].T + matrices[0][:3, 3]
            ids = bru.read_accessor(glb, prim["indices"])[:, 0].astype(np.int64) if "indices" in prim else np.arange(len(pos))
            parts.extend(split(world, ids.reshape(-1, 3), family, mesh_index, prim_index))
    return parts


def cluster(parts, gap):
    """Amas de composantes dont les emprises en plan se touchent à `gap` près."""
    if not parts:
        return []
    lo = np.array([p["lo"][[0, 2]] for p in parts])
    hi = np.array([p["hi"][[0, 2]] for p in parts])
    parent = list(range(len(parts)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for i in range(len(parts)):
        near = np.all((lo <= hi[i] + gap) & (hi >= lo[i] - gap), axis=1)
        for j in np.nonzero(near)[0]:
            a, b = find(i), find(int(j))
            if a != b:
                parent[max(a, b)] = min(a, b)
    groups = {}
    for i, part in enumerate(parts):
        groups.setdefault(find(i), []).append(part)
    return list(groups.values())


def make(asset, origin, y, yaw, scale, box):
    lo, hi = box
    return {"asset": asset, "x": float(origin[0]), "y": float(y), "z": float(origin[1]), "yawDeg": float(yaw),
            "scale": [float(s) for s in scale], "tint": [1.0, 1.0, 1.0],
            "rect": (float(lo[0] * scale[0]), float(hi[0] * scale[0]), float(lo[2] * scale[2]), float(hi[2] * scale[2]))}


def fitted(asset, verts, yaw, box):
    """Instance dont l'emprise orientée selon `yaw` et la hauteur épousent celles de `verts`."""
    x, z = local_axes(yaw)
    plan = verts[:, [0, 2]]
    local = np.stack([plan @ x, plan @ z], axis=1)
    low, high = local.min(axis=0), local.max(axis=0)
    lo, hi = box
    sx, sz = (high[0] - low[0]) / (hi[0] - lo[0]), (high[1] - low[1]) / (hi[2] - lo[2])
    sy = (verts[:, 1].max() - verts[:, 1].min()) / (hi[1] - lo[1])
    origin = x * (low[0] - lo[0] * sx) + z * (low[1] - lo[2] * sz)
    return make(asset, origin, verts[:, 1].min() - lo[1] * sy, yaw, (sx, sy, sz), box)


def stack_verts(parts):
    return np.concatenate([p["verts"] for p in parts])


# ---------------------------------------------------------------- reconnaissance : (instance, composantes remplacées)

def find_hydrants(parts, boxes, road):
    found = []
    for group in cluster(parts, HYDRANT_GAP):
        verts = stack_verts(group)
        extent = verts.max(axis=0) - verts.min(axis=0)
        if not HYDRANT_HEIGHT[0] <= extent[1] <= HYDRANT_HEIGHT[1] or max(extent[0], extent[2]) > HYDRANT_MAX_EXTENT:
            continue
        centre = verts[:, [0, 2]].mean(axis=0)
        _, toward = road(centre)
        found.append((fitted("hydrant", verts, yaw_from_z(toward), boxes["hydrant"]), group))
    return found


def post_shape(part):
    """(pied, direction du retour ou None) d'un poteau de grillage ; None si la composante n'en est pas un."""
    verts = part["verts"]
    height = part["hi"][1] - part["lo"][1]
    if not POLE_HEIGHT[0] <= height <= POLE_HEIGHT[1]:
        return None
    y0 = part["lo"][1]
    foot = verts[verts[:, 1] < y0 + 0.05][:, [0, 2]]
    foot = (foot.min(axis=0) + foot.max(axis=0)) / 2.0
    top = verts[verts[:, 1] > part["hi"][1] - 0.08][:, [0, 2]].mean(axis=0)
    lean = top - foot
    direction = lean / np.linalg.norm(lean) if np.linalg.norm(lean) > 0.05 else np.array([0.0, 1.0])
    plan = verts[:, [0, 2]] - foot
    along, across = plan @ direction, plan @ np.array([-direction[1], direction[0]])
    if np.ptp(across) > POLE_MAX_WIDTH or np.ptp(along) > POLE_MAX_LENGTH:
        return None
    return foot, direction


def segment_distance(p, a, b):
    d = b - a
    t = np.clip((p - a) @ d / max(d @ d, 1e-12), 0.0, 1.0)
    return float(np.linalg.norm(p - a - t * d))


def find_poles(parts, boxes):
    posts = []
    for part in parts:
        shape = post_shape(part)
        if shape:
            foot, direction = shape
            y0, y1 = part["lo"][1], part["hi"][1]
            reach = float(((part["verts"][:, [0, 2]] - foot) @ direction).max())
            top = foot + direction * max(reach - 0.03, 0.0)
            line = [np.array([foot[0], y0, foot[1]]), np.array([foot[0], y0 + POLE_KNEE * (y1 - y0), foot[1]]), np.array([top[0], y1, top[1]])]
            posts.append((part, foot, direction, line, [part]))
    cells = {}
    for index, post in enumerate(posts):
        cells.setdefault((int(post[1][0] // 2), int(post[1][1] // 2)), []).append(index)
    for part in parts:
        extent = part["hi"] - part["lo"]
        if extent.max() > CLAMP_MAX:
            continue
        centre = (part["hi"] + part["lo"]) / 2.0
        cx, cz = int(centre[0] // 2), int(centre[2] // 2)
        best = None
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for index in cells.get((cx + dx, cz + dz), []):
                    line = posts[index][3]
                    distance = min(segment_distance(centre, line[0], line[1]), segment_distance(centre, line[1], line[2]))
                    if distance <= CLAMP_REACH and (best is None or distance < best[0]):
                        best = (distance, index)
        if best:
            posts[best[1]][4].append(part)
    lo, hi = boxes["pole"]
    found = []
    for part, foot, direction, _, members in posts:
        verts = part["verts"]
        reach = float(((verts[:, [0, 2]] - foot) @ direction).max())
        scale = (1.0, (part["hi"][1] - part["lo"][1]) / (hi[1] - lo[1]), max(reach, 0.04) / hi[2])
        found.append((make("pole", foot, part["lo"][1] - lo[1] * scale[1], yaw_from_z(direction), scale, boxes["pole"]), members))
    return found


def lamp_shape(verts):
    """(pied, direction de la crosse, portée, hauteur) d'un lampadaire à crosse simple ; None sinon."""
    y0, y1 = float(verts[:, 1].min()), float(verts[:, 1].max())
    height = y1 - y0
    if not LAMP_HEIGHT[0] <= height <= LAMP_HEIGHT[1]:
        return None
    foot = verts[verts[:, 1] < y0 + 0.05][:, [0, 2]]
    if np.ptp(foot, axis=0).max() > 0.6:
        return None
    foot = (foot.min(axis=0) + foot.max(axis=0)) / 2.0
    plan = verts[:, [0, 2]] - foot
    radius = np.linalg.norm(plan, axis=1)
    far = plan[radius.argmax()]
    direction = far / max(radius.max(), 1e-9)
    # La tête est large : la direction retenue vise le milieu des sommets les plus éloignés.
    tip = plan[radius > radius.max() - 0.4].mean(axis=0)
    direction = tip / np.linalg.norm(tip) if np.linalg.norm(tip) > 1e-6 else direction
    along, across = plan @ direction, plan @ np.array([-direction[1], direction[0]])
    reach = float(along.max())
    if not LAMP_REACH[0] <= reach <= LAMP_REACH[1] or along.min() < -LAMP_BEHIND or np.abs(across).max() > LAMP_HALF_WIDTH:
        return None
    if (verts[radius > 0.8, 1] < y0 + LAMP_ARM_FROM * height).any():
        return None
    return foot, direction, reach, height


def find_lamps(parts, boxes):
    lo, hi = boxes["street_lamp"]
    found = []
    for group in cluster(parts, LAMP_GAP):
        if any(p["family"] != "street_lamp" for p in group):  # lampadaires décoratifs (autre image) : d'origine
            continue
        verts = stack_verts(group)
        shape = lamp_shape(verts)
        if not shape:
            continue
        foot, direction, reach, height = shape
        scale = (reach / hi[0], height / (hi[1] - lo[1]), 1.0)
        found.append((make("street_lamp", foot, verts[:, 1].min() - lo[1] * scale[1], yaw_from_x(direction), scale, boxes["street_lamp"]), group))
    return found


def find_lights(parts, boxes):
    """Colonnes de trois modules superposés. La face regarde du côté des modules les plus détaillés (visières) vers l'opposé des autres."""
    modules = []
    for part in parts:
        extent = part["hi"] - part["lo"]
        plan = max(extent[0], extent[2])
        if MODULE_HEIGHT[0] <= extent[1] <= MODULE_HEIGHT[1] and MODULE_EXTENT[0] <= plan <= MODULE_EXTENT[1]:
            modules.append(part)
    if not modules:
        return []
    centres = np.array([(p["hi"] + p["lo"]) / 2.0 for p in modules])
    used = np.zeros(len(modules), dtype=bool)
    columns = []
    for i in np.argsort(centres[:, 1], kind="stable"):
        if used[i]:
            continue
        near = ~used & (np.linalg.norm(centres[:, [0, 2]] - centres[i, [0, 2]], axis=1) < MODULE_COLUMN)
        levels = []
        for j in sorted(np.nonzero(near)[0], key=lambda k: centres[k, 1]):
            if levels and centres[j, 1] - centres[levels[-1][0], 1] < 0.1:
                levels[-1].append(j)
            elif not levels or MODULE_PITCH[0] <= centres[j, 1] - centres[levels[-1][0], 1] <= MODULE_PITCH[1]:
                if len(levels) == 3:
                    break
                levels.append([j])
        for level in levels:
            used[level] = True
        if len(levels) == 3:
            columns.append([modules[j] for level in levels for j in level])
    found = []
    for group in columns:
        verts = stack_verts(group)
        if not HEAD_HEIGHT[0] <= np.ptp(verts[:, 1]) <= HEAD_HEIGHT[1]:
            continue
        rich = max(len(p["rows"]) for p in group)
        front = [p for p in group if len(p["rows"]) == rich]
        back = [p for p in group if len(p["rows"]) < rich]
        middle = lambda ps: np.mean([(p["hi"] + p["lo"])[[0, 2]] / 2.0 for p in ps], axis=0)  # noqa: E731
        direction = middle(front) - middle(back) if back else np.array([0.0, 1.0])
        if np.linalg.norm(direction) < 0.02:
            direction = np.array([0.0, 1.0])
        found.append((fitted("traffic_light", verts, yaw_from_z(direction), boxes["traffic_light"]), group))
    return found


def recognise(parts, boxes, road):
    """{famille: [(instance, composantes remplacées)]}."""
    by_family = {f: [p for p in parts if p["family"] == f] for f in FAMILIES}
    lamps = [p for p in parts if p["family"] in LAMP_FAMILIES]
    found = {"hydrant": find_hydrants(by_family["hydrant"], boxes, road) if by_family["hydrant"] else [],
             "pole": find_poles(by_family["pole"], boxes) if by_family["pole"] else [],
             "street_lamp": find_lamps(lamps, boxes) if lamps else []}
    taken = {id(p) for _, group in found["street_lamp"] for p in group}
    found["traffic_light"] = find_lights([p for p in lamps if id(p) not in taken], boxes) if lamps else []
    return found


def place(original, edits, lot, boxes, road, gap, log=print):
    """Retire les ensembles reconnus : (instances, {famille: écarts d'emprise}, triangles retirés). `gap(points_plan, instances)` : écart."""
    families = {k: v for k, v in lot.get("objects", {}).get("families", {}).items() if v in FAMILIES}
    if not families:
        return [], {}, 0
    parts = read_parts(original, families)
    found = recognise(parts, boxes, road)
    instances, gaps_by_family = [], {}
    total = 0
    for family in FAMILIES:
        removals, gaps = {}, []
        for item, group in found[family]:
            instances.append(item)
            gaps.append(gap(stack_verts(group)[:, [0, 2]], [item]))
            for part in group:
                removals.setdefault((part["mesh"], part["prim"]), []).append(part["rows"])
        removed = 0
        for (mesh, prim), rows in removals.items():
            rows = np.concatenate(rows)
            edits.remove_triangles(mesh, prim, rows)
            removed += len(rows)
        total += removed
        gaps_by_family[family] = gaps
        if found[family]:
            log("mobilier %s : %d instances, %d triangles retirés, écart d'emprise p95 %.3f m max %.3f m" %
                (family, len(found[family]), removed, np.percentile(gaps, 95), max(gaps)))
    read = sum(len(p["rows"]) for p in parts)
    log("mobilier : %d instances, %d triangles retirés, %d d'origine conservés dans les images du lot" % (len(instances), total, read - total))
    return instances, gaps_by_family, total
