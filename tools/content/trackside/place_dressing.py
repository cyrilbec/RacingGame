"""Habillage de bord de piste (contrat-bord.md) : camping, panneaux de freinage, postes de commissaires, mâts d'éclairage, écrans, terrasse.
Écrit `content/stages/<id>/dressing.json` (même schéma que `trackside.json`) depuis `tools/content/trackside/dressing/<id>.json`.

python -I tools/content/trackside/place_dressing.py --stage content/stages/sebring [--config <fichier>] [--frames <road_frames.json>]

Repère de calcul : ISO (x, y, hauteur z), comme les repères de route et `obstacles.json` ; sortie en repère Godot (x = -y, y = z, z = -x).
Un point est abandonné si : il est à moins de 4 m du bord de piste (demi-largeur + 4 m de l'axe) ; il n'y a pas de sol du GLB d'origine
dessous (lancer vertical, fenêtre -6 m / +2 m autour de la hauteur de l'axe) ou ce sol est une surface en dur de la piste (`road_materials.json`) ;
un toit ou un pont le couvre ; il est à moins de 1,5 m d'un autre objet (habillage ou `trackside.json`) ; il n'est pas derrière le premier
obstacle de `obstacles.json` vu depuis l'axe (exception : panneaux de freinage, 4 m du bord seulement). Aucune collision ajoutée.
Même entrées, mêmes octets : graines par zone, aucun ordre dépendant d'un dictionnaire ou de l'horloge.

Zones du fichier de configuration (`seed` obligatoire) :
- bande : `asset` (ou liste), `stationStart`, `stationEnd`, `side` (left|right), `offsetMin`, `offsetMax`, `count` (ou `every` en mètres),
  `yaw` (random|road|facing|oncoming), `clusters`/`spread` (grappes), `tints`, `scale` ([min, max]).
- `camps` : grappes composées (`members` : asset et `each` [min, max] par grappe) dans une bande.
- `corners` : un objet aux virages (`at` : fractions de la longueur du virage, `outside` vrai ou faux, `offsetMin/Max`, `minTurn`).
- `brakeBoards` : panneaux 300/200/100 avant les virages précédés d'une droite (`distances`, `straightMeters`, `maxStraightTurn`, `minTurn`).
- `points` : objets sur les points d'un relevé de bâtiment (`file`, `key`), `each` objets par point sur un cercle de `radius`
  (`asset` peut être une liste ; `keep` : fraction des points retenus ; `yaw` `toward` : face à l'axe de la piste).
- `rows` : public d'une tribune, rangée par rangée. `rows` : `start` et `end` ([x, y, z] Godot, extrémités du premier rang, y = hauteur
  de sa marche, qui peut varier d'un bout à l'autre), `count` (rangs), `step` (marche : recul par rang, à l'opposé de l'axe), `rise`
  (hauteur par rang), `pitch` (m entre deux places), `keep` (fraction occupée), `cap` (facultatif : personnes au plus avant tests ;
  réduit `keep` d'autant). Face à la piste. Pas de test de sol (gradins du GLB) ;
  4 m du bord comme ailleurs ; derrière le premier obstacle sur au moins un rayon à ±1 m le long de l'axe (jours des murs).
Clés facultatives du fichier : `personMinAxisMeters` (aucun `person_*` plus près de l'axe), `blockedGround` (expression des matériaux
du GLB qui ne sont pas un sol : véhicules, toiles ; traités comme une surface en dur).
Clé facultative d'une zone (bande, grappes, virages, `beside`) : `groundWindow` [bas, haut] (m autour de la hauteur de l'axe, défaut -6 / +2),
pour des buttes et gradins plus hauts que la piste.
- `beside` : `each` [min, max] objets autour de chaque objet déjà placé de l'asset `beside` (rayon `radius` [min, max] m), `yaw` comme une bande.
"""
import argparse
import json
import math
import os
import random
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
for sub in ("", "road_uv", "trackside"):
    sys.path.insert(0, os.path.join(ROOT, "tools", "content", sub))

EDGE_MARGIN = 4.0          # m entre l'objet et le bord de piste
SPACING = 1.5              # m entre deux objets
GROUND_WINDOW = (-6.0, 2.0)  # m autour de la hauteur de l'axe
COVER_RANGE = (1.2, 14.0)  # un sol à cette hauteur au-dessus du sol retenu : l'objet serait sous un toit
GROUND_RADIUS = 130.0      # m de l'axe : sol relevé
ATTEMPTS = 40
BOARD_PREFIX = "brake_board"
PERSON_PREFIX = "person_"
ROW_RAYS = (0.0, -0.5, 0.5, -1.0, 1.0)  # m le long de l'axe : test d'obstacle d'un rang de tribune
EXEMPT_OBSTACLE = ("brake_board_300", "brake_board_200", "brake_board_100")


# ---------------------------------------------------------------- repère

def iso_to_godot(point):
    return float(-point[1]), float(point[2]), float(-point[0])


def godot_to_iso(x, y, z):
    return np.array([-z, -x, y])


def plan_to_godot(direction):
    """Direction plane ISO (x, y) -> plan Godot (x, z)."""
    return np.array([-direction[1], -direction[0]])


# ---------------------------------------------------------------- axe

class Axis:
    """Axe de route : projection brute (assez pour quelques milliers de requêtes), tangente, normale gauche."""

    def __init__(self, frames):
        self.s = frames.frames[:, 0]
        self.p = frames.frames[:, 1:4]
        self.half_width = frames.half_width
        self.length = float(self.s[-1])
        self.a, self.b = self.p[:-1, :2], self.p[1:, :2]
        self.d = self.b - self.a
        self.d2 = np.maximum((self.d ** 2).sum(axis=1), 1e-12)

    def at(self, station):
        station = min(max(station, self.s[0]), self.s[-1])
        return np.array([np.interp(station, self.s, self.p[:, c]) for c in range(3)])

    def tangent(self, station):
        t = self.at(station + 1.0)[:2] - self.at(station - 1.0)[:2]
        n = np.linalg.norm(t)
        return t / n if n > 1e-9 else np.array([1.0, 0.0])

    @staticmethod
    def left(tangent):
        return np.array([-tangent[1], tangent[0]])

    def nearest(self, point):
        """(station, point de l'axe [x, y, z], distance) du point le plus proche (plan)."""
        q = np.asarray(point[:2], dtype=np.float64)
        t = np.clip(((q - self.a) * self.d).sum(axis=1) / self.d2, 0.0, 1.0)
        foot = self.a + self.d * t[:, None]
        dist = np.linalg.norm(q - foot, axis=1)
        i = int(np.argmin(dist))
        station = float(self.s[i] + (self.s[i + 1] - self.s[i]) * t[i])
        z = float(self.p[i, 2] + (self.p[i + 1, 2] - self.p[i, 2]) * t[i])
        return station, np.array([foot[i, 0], foot[i, 1], z]), float(dist[i])


# ---------------------------------------------------------------- sol et obstacles

class Ground:
    """Triangles de sol (faces vers le haut) du GLB d'origine autour de l'axe ; requête verticale."""

    def __init__(self, triangles, material_ids, material_names, hard_names):
        from glb_geometry import SurfaceIndex
        self.index = SurfaceIndex(triangles)
        self.material_ids = np.asarray(material_ids)
        self.hard = np.array([name in hard_names for name in material_names], dtype=bool)

    def query(self, point_xy, reference_z, window=GROUND_WINDOW):
        """(hauteur du sol, dur?, couvert?) ou None sans sol dans la fenêtre."""
        ids, heights = self.index.hits(np.asarray(point_xy, dtype=np.float64))
        if not len(ids):
            return None
        low, high = reference_z + window[0], reference_z + window[1]
        inside = (heights >= low) & (heights <= high)
        if not inside.any():
            return None
        ground = float(heights[inside].max())
        near = np.abs(heights - ground) < 0.15
        hard = bool(self.hard[self.material_ids[ids[near]]].any())
        covered = bool(((heights > ground + COVER_RANGE[0]) & (heights < ground + COVER_RANGE[1])).any())
        return ground, hard, covered


def load_ground(stage_dir, frames, hard_names):
    """Sol du GLB d'origine à moins de GROUND_RADIUS de l'axe."""
    import glb_edit
    from glb_geometry import GlbGeometry
    from pathlib import Path
    glb = GlbGeometry(next(Path(stage_dir).glob("*.glb")), prepare=glb_edit.original_state)
    cell = 50.0
    reach = int(math.ceil(GROUND_RADIUS / cell))
    keys = set()
    for x, y in np.floor(frames.frames[:, 1:3] / cell).astype(int):
        for dx in range(-reach, reach + 1):
            for dy in range(-reach, reach + 1):
                keys.add((int(x) + dx) * 100000 + int(y) + dy)
    wanted = np.array(sorted(keys), dtype=np.int64)
    names, found, ids = [], [], []
    for index in sorted(glb.mesh_nodes):
        for material, tris in glb.parts(index):
            if not len(tris):
                continue
            normal = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
            norm = np.linalg.norm(normal, axis=1)
            centre = np.floor(tris.mean(axis=1)[:, :2] / cell).astype(np.int64)
            keep = (norm > 2e-6) & (normal[:, 2] > 0.5 * norm) & np.isin(centre[:, 0] * 100000 + centre[:, 1], wanted)
            if not keep.any():
                continue
            if material not in names:
                names.append(material)
            found.append(tris[keep].astype(np.float64))
            ids.append(np.full(int(keep.sum()), names.index(material), dtype=np.int32))
    return Ground(np.concatenate(found), np.concatenate(ids), names, hard_names)


class Obstacles:
    """Boîtes orientées de `obstacles.json` (plan ISO) ; test « derrière le premier obstacle »."""

    def __init__(self, boxes):
        self.c = np.array([[b["center"]["x"], b["center"]["y"]] for b in boxes]).reshape(-1, 2)
        self.right = np.array([[b["right"]["x"], b["right"]["y"]] for b in boxes]).reshape(-1, 2)
        self.front = np.array([[b["front"]["x"], b["front"]["y"]] for b in boxes]).reshape(-1, 2)
        self.half = np.array([[b["halfSize"]["x"], b["halfSize"]["y"]] for b in boxes]).reshape(-1, 2)

    def behind_first(self, a, p):
        """Vrai si le segment axe -> point franchit au moins un obstacle en entier (le point n'est pas dedans)."""
        if not len(self.c):
            return False
        a, p = np.asarray(a[:2]), np.asarray(p[:2])
        rel = a - self.c
        d = p - a
        o = np.stack([(rel * self.right).sum(axis=1), (rel * self.front).sum(axis=1)], axis=1)
        v = np.stack([(d * self.right).sum(axis=1), (d * self.front).sum(axis=1)], axis=1)
        near = (np.abs(o) - self.half).max(axis=1) < np.linalg.norm(d) + 1.0
        if not near.any():
            return False
        o, v, h = o[near], v[near], self.half[near]
        lo, hi = np.full(len(o), -np.inf), np.full(len(o), np.inf)
        valid = np.ones(len(o), dtype=bool)
        for k in range(2):
            parallel = np.abs(v[:, k]) < 1e-12
            valid &= ~(parallel & (np.abs(o[:, k]) > h[:, k]))
            with np.errstate(divide="ignore", invalid="ignore"):
                t0, t1 = (-h[:, k] - o[:, k]) / v[:, k], (h[:, k] - o[:, k]) / v[:, k]
            t0, t1 = np.where(parallel, -np.inf, np.minimum(t0, t1)), np.where(parallel, np.inf, np.maximum(t0, t1))
            lo, hi = np.maximum(lo, t0), np.minimum(hi, t1)
        hit = valid & (lo <= hi) & (hi >= 0.0) & (lo <= 1.0)
        return bool((hit & (hi < 1.0)).any() and not (hit & (hi >= 1.0) & (lo <= 1.0)).any())


# ---------------------------------------------------------------- contexte de placement

class Context:
    def __init__(self, axis, ground, obstacles, existing_godot_xz, person_min=0.0):
        self.axis, self.ground, self.obstacles = axis, ground, obstacles
        self.person_min = person_min
        self.cell = 4.0
        self.grid = {}
        self.out = []
        for x, z in existing_godot_xz:
            self._add_grid(x, z)

    def _key(self, x, z):
        return int(math.floor(x / self.cell)), int(math.floor(z / self.cell))

    def _add_grid(self, x, z):
        self.grid.setdefault(self._key(x, z), []).append((x, z))

    def too_close(self, x, z, gap=SPACING):
        kx, kz = self._key(x, z)
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for ox, oz in self.grid.get((kx + dx, kz + dz), ()):
                    if (ox - x) ** 2 + (oz - z) ** 2 < gap * gap:
                        return True
        return False

    def near_limit(self, asset):
        """Distance à l'axe en deçà de laquelle l'objet est refusé."""
        edge = self.axis.half_width + EDGE_MARGIN
        return max(edge, self.person_min) if asset.startswith(PERSON_PREFIX) else edge

    def valid(self, asset, iso_xy, gap=SPACING, window=GROUND_WINDOW):
        """(station, point d'axe, hauteur du sol) ou None."""
        station, foot, dist = self.axis.nearest(iso_xy)
        if dist < self.near_limit(asset):
            return None
        found = self.ground.query(iso_xy, foot[2], window)
        if found is None or found[1] or found[2]:
            return None
        height = found[0]
        x, _, z = iso_to_godot((iso_xy[0], iso_xy[1], height))
        if self.too_close(x, z, gap):
            return None
        if asset not in EXEMPT_OBSTACLE and not self.obstacles.behind_first(foot, np.asarray(iso_xy)):
            return None
        return station, foot, height

    def add(self, asset, iso_xy, height, yaw_deg, scale, tint):
        x, y, z = iso_to_godot((iso_xy[0], iso_xy[1], height))
        self.out.append({"asset": asset, "x": x, "y": y, "z": z, "yawDeg": yaw_deg % 360.0, "scale": [scale] * 3, "tint": tint})
        self._add_grid(x, z)


def yaw_for(mode, rng, axis, station, foot, iso_xy):
    tangent = axis.tangent(station)
    toward = foot[:2] - np.asarray(iso_xy[:2])
    norm = np.linalg.norm(toward)
    toward = toward / norm if norm > 1e-9 else -Axis.left(tangent)
    import place_objects as po
    if mode == "random":
        return rng.uniform(0.0, 360.0)
    if mode == "road":
        return po.yaw_from_x(plan_to_godot(tangent))
    if mode == "facing":
        return po.yaw_from_z(plan_to_godot(toward))
    if mode == "oncoming":
        view = -0.75 * tangent + 0.25 * toward   # la face regarde les pilotes qui arrivent, un peu vers la piste
        return po.yaw_from_z(plan_to_godot(view / np.linalg.norm(view)))
    raise ValueError("yaw inconnu : %s" % mode)


def draw_tint(rng, tints):
    return list(tints[rng.randrange(len(tints))]) if tints else [1.0, 1.0, 1.0]


def draw_scale(rng, bounds):
    return round(rng.uniform(bounds[0], bounds[1]), 3) if bounds else 1.0


def side_sign(side, rng=None):
    return 1.0 if side == "left" else -1.0


# ---------------------------------------------------------------- zones

def candidate(rng, axis, zone, center=None, spread=0.0):
    """Point ISO tiré dans la bande (ou autour d'un centre de grappe)."""
    if center is not None:
        angle, radius = rng.uniform(0.0, 2.0 * math.pi), abs(rng.gauss(0.0, spread / 2.0))
        return center + radius * np.array([math.cos(angle), math.sin(angle)])
    station = rng.uniform(zone["stationStart"], zone["stationEnd"])
    offset = rng.uniform(zone["offsetMin"], zone["offsetMax"])
    return axis.at(station)[:2] + side_sign(zone["side"]) * offset * Axis.left(axis.tangent(station))


def place_one(ctx, rng, zone, asset, iso_xy, gap=SPACING):
    found = ctx.valid(asset, iso_xy, gap, tuple(zone.get("groundWindow", GROUND_WINDOW)))
    if found is None:
        return False
    station, foot, height = found
    ctx.add(asset, iso_xy, height, yaw_for(zone.get("yaw", "random"), rng, ctx.axis, station, foot, iso_xy),
            draw_scale(rng, zone.get("scale")), draw_tint(rng, zone.get("tints")))
    return True


def assets_of(zone):
    value = zone["asset"]
    return value if isinstance(value, list) else [value]


def run_band(ctx, zone):
    rng = random.Random(zone["seed"])
    assets = assets_of(zone)
    stations = None
    if "every" in zone:
        stations = list(np.arange(zone["stationStart"], zone["stationEnd"], zone["every"]))
    count = len(stations) if stations is not None else zone["count"]
    centers = []
    if zone.get("clusters"):
        for _ in range(zone["clusters"]):
            centers.append(candidate(rng, ctx.axis, zone))
    placed = 0
    for i in range(count):
        asset = assets[rng.randrange(len(assets))]
        for _ in range(ATTEMPTS):
            if stations is not None:
                s = stations[i] + rng.uniform(-0.1, 0.1) * zone["every"]
                point = ctx.axis.at(s)[:2] + side_sign(zone["side"]) * rng.uniform(zone["offsetMin"], zone["offsetMax"]) * Axis.left(ctx.axis.tangent(s))
            elif centers:
                point = candidate(rng, ctx.axis, zone, centers[rng.randrange(len(centers))], zone.get("spread", 10.0))
            else:
                point = candidate(rng, ctx.axis, zone)
            if place_one(ctx, rng, zone, asset, point):
                placed += 1
                break
    return placed, count


def run_camps(ctx, zone):
    rng = random.Random(zone["seed"])
    placed = wanted = 0
    for _ in range(zone["clusters"]):
        center = None
        for _ in range(ATTEMPTS):
            point = candidate(rng, ctx.axis, zone)
            if ctx.valid("tent", point, 0.0, tuple(zone.get("groundWindow", GROUND_WINDOW))) is not None:
                center = point
                break
        if center is None:
            wanted += sum(m["each"][1] for m in zone["members"])
            continue
        for member in zone["members"]:
            n = rng.randint(member["each"][0], member["each"][1])
            wanted += n
            sub = dict(zone, **{k: member[k] for k in ("yaw", "scale", "tints") if k in member})
            for _ in range(n):
                for _ in range(ATTEMPTS):
                    point = candidate(rng, ctx.axis, zone, center, zone.get("spread", 10.0))
                    if place_one(ctx, rng, sub, member["asset"], point):
                        placed += 1
                        break
    return placed, wanted


def run_corners(ctx, zone, corner_list):
    rng = random.Random(zone["seed"])
    placed = count = 0
    for start, end, sign, total in corner_list:
        if abs(total) < zone.get("minTurn", 0.0):
            continue
        for fraction in zone["at"]:
            count += 1
            station = start + fraction * (end - start)
            side = "left" if (sign < 0) == zone.get("outside", True) else "right"   # sign + : virage à gauche, extérieur à droite
            for _ in range(ATTEMPTS):
                s = station + rng.uniform(-8.0, 8.0)
                point = ctx.axis.at(s)[:2] + side_sign(side) * rng.uniform(zone["offsetMin"], zone["offsetMax"]) * Axis.left(ctx.axis.tangent(s))
                if place_one(ctx, rng, zone, assets_of(zone)[0], point):
                    placed += 1
                    break
    return placed, count


def run_brake_boards(ctx, zone, corner_list, heading):
    import build_marks as bm
    rng = random.Random(zone["seed"])
    placed = count = 0
    for start, end, sign, total in corner_list:
        if abs(total) < zone["minTurn"] or start < zone["straightMeters"]:
            continue
        if abs(bm.turn_between(heading[0], heading[1], start - zone["straightMeters"], start)) > zone["maxStraightTurn"]:
            continue
        side = "left" if sign < 0 else "right"        # côté extérieur du virage
        for distance in zone["distances"]:
            count += 1
            asset = "%s_%d" % (BOARD_PREFIX, distance)
            for _ in range(ATTEMPTS):
                s = start - distance + rng.uniform(-3.0, 3.0)
                point = ctx.axis.at(s)[:2] + side_sign(side) * rng.uniform(zone["offsetMin"], zone["offsetMax"]) * Axis.left(ctx.axis.tangent(s))
                if place_one(ctx, rng, dict(zone, yaw="oncoming"), asset, point):
                    placed += 1
                    break
    return placed, count


def run_points(ctx, zone, points):
    """Objets sur les points d'un relevé (repère Godot) : pas de sol ni d'obstacle (dallage du bâtiment), 4 m du bord de piste seulement."""
    rng = random.Random(zone["seed"])
    placed = count = 0
    for x, y, z in points:
        each, radius = zone.get("each", 1), zone.get("radius", 0.0)
        start = rng.uniform(0.0, 2.0 * math.pi)
        if "keep" in zone and rng.random() >= zone["keep"]:
            continue
        for k in range(each):
            count += 1
            angle = start + 2.0 * math.pi * k / each
            gx, gz = x + radius * math.cos(angle), z + radius * math.sin(angle)
            iso = godot_to_iso(gx, y, gz)
            station, foot, dist = ctx.axis.nearest(iso)
            if dist < ctx.near_limit(assets_of(zone)[0]):
                continue
            if zone.get("yaw") == "toward":
                yaw = yaw_for("facing", rng, ctx.axis, station, foot, iso[:2])
            elif zone.get("yaw") == "facing":
                yaw = math.degrees(math.atan2(x - gx, z - gz)) if radius > 0 else rng.uniform(0.0, 360.0)   # +Z vers la table
            else:
                yaw = rng.uniform(0.0, 360.0)
            assets = assets_of(zone)
            ctx.add(assets[rng.randrange(len(assets))] if len(assets) > 1 else assets[0], iso[:2], y, yaw, draw_scale(rng, zone.get("scale")), draw_tint(rng, zone.get("tints")))
            placed += 1
    return placed, count


def run_beside(ctx, zone):
    """Objets autour de ceux déjà placés d'un asset (commissaires aux postes) ; mêmes règles de validité qu'une bande."""
    rng = random.Random(zone["seed"])
    anchors = [(i["x"], i["z"]) for i in ctx.out if i["asset"] == zone["beside"]]
    anchors.sort()
    assets = assets_of(zone)
    placed = count = 0
    for x, z in anchors:
        for _ in range(rng.randint(zone["each"][0], zone["each"][1])):
            count += 1
            for _ in range(ATTEMPTS):
                angle, radius = rng.uniform(0.0, 2.0 * math.pi), rng.uniform(zone["radius"][0], zone["radius"][1])
                point = godot_to_iso(x + radius * math.cos(angle), 0.0, z + radius * math.sin(angle))[:2]
                if place_one(ctx, rng, zone, assets[rng.randrange(len(assets))], point, zone.get("gap", 0.8)):
                    placed += 1
                    break
    return placed, count


def run_rows(ctx, zone):
    """Public assis ou debout sur les rangs d'une tribune (repère Godot) : places régulières le long de chaque rang."""
    rng = random.Random(zone["seed"])
    rows = zone["rows"]
    start, end = np.array(rows["start"], dtype=np.float64), np.array(rows["end"], dtype=np.float64)
    along = end - start
    length = float(math.hypot(along[0], along[2]))
    outward = np.array([-along[2], along[0]]) / length            # perpendiculaire en plan (x, z)
    middle = godot_to_iso(*(0.5 * (start + end)))
    _, foot, _ = ctx.axis.nearest(middle)
    axis_x, _, axis_z = iso_to_godot(foot)
    mid = 0.5 * (start + end)
    if np.dot(outward, (mid[0] - axis_x, mid[2] - axis_z)) < 0:
        outward = -outward                                        # les rangs montent en s'éloignant de l'axe
    toward = math.degrees(math.atan2(-outward[0], -outward[1]))   # +Z de l'objet vers la piste
    assets = assets_of(zone)
    seats = max(1, int(length / rows["pitch"]))
    keep = rows.get("keep", 1.0)
    if rows.get("cap"):                                           # plafond de personnes : fraction occupée réduite d'autant
        keep = min(keep, rows["cap"] / float(seats * rows["count"]))
    placed = count = 0
    for row in range(rows["count"]):
        for seat in range(seats):
            taken = rng.random() < keep
            fraction = (seat + 0.5 + rng.uniform(-0.12, 0.12)) / seats
            asset = assets[rng.randrange(len(assets))]
            yaw = toward + rng.uniform(-10.0, 10.0)
            scale, tint = draw_scale(rng, zone.get("scale")), draw_tint(rng, zone.get("tints"))
            if not taken:
                continue
            base = start + fraction * along
            x, z = base[0] + outward[0] * row * rows["step"], base[2] + outward[1] * row * rows["step"]
            y = base[1] + row * rows["rise"]
            iso = godot_to_iso(x, y, z)
            station, foot, dist = ctx.axis.nearest(iso)
            if dist < ctx.near_limit(asset):
                continue
            count += 1
            tangent = ctx.axis.tangent(station)                   # jours des murs plus étroits qu'une voiture : rayons voisins
            if not any(ctx.obstacles.behind_first(foot[:2] + shift * tangent, iso[:2] + shift * tangent) for shift in ROW_RAYS):
                continue
            ctx.add(asset, iso[:2], y, yaw, scale, tint)
            placed += 1
    return placed, count


# ---------------------------------------------------------------- génération

def generate(axis, ground, obstacles, config, existing=(), buildings_dir=None, corner_data=None, log=print):
    """Liste d'instances triée, déterministe. `corner_data` : (virages, (stations, caps)) de build_marks."""
    ctx = Context(axis, ground, obstacles, existing, config.get("personMinAxisMeters", 0.0))
    for number, zone in enumerate(config["zones"]):
        label = zone.get("name") or "%s#%d" % (zone.get("asset", zone.get("kind", "?")), number)
        if "camps" in zone:
            placed, wanted = run_camps(ctx, zone["camps"])
        elif "corners" in zone:
            placed, wanted = run_corners(ctx, dict(zone["corners"], asset=zone["asset"], seed=zone["seed"]), corner_data[0])
        elif "brakeBoards" in zone:
            placed, wanted = run_brake_boards(ctx, dict(zone["brakeBoards"], seed=zone["seed"]), corner_data[0], corner_data[1])
        elif "beside" in zone:
            placed, wanted = run_beside(ctx, zone)
        elif "rows" in zone:
            placed, wanted = run_rows(ctx, zone)
        elif "points" in zone:
            with open(os.path.join(buildings_dir, zone["points"]["file"] + ".points.json"), encoding="utf-8") as handle:
                points = json.load(handle)[zone["points"]["key"]]
            placed, wanted = run_points(ctx, zone, [tuple(p) for p in points])
        else:
            placed, wanted = run_band(ctx, zone)
        log("habillage %s : %d placés sur %d demandés" % (label, placed, wanted))
    ctx.out.sort(key=lambda i: (i["asset"], round(i["x"], 3), round(i["z"], 3), round(i["y"], 3), round(i["yawDeg"], 2)))
    return ctx.out


def read_json(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def glb_material_names(stage_dir):
    """Noms des matériaux du GLB du circuit (en-tête JSON seul)."""
    from pathlib import Path
    with open(next(Path(stage_dir).glob("*.glb")), "rb") as handle:
        handle.seek(12)
        size = int.from_bytes(handle.read(8)[:4], "little")
        return [m.get("name", "") for m in json.loads(handle.read(size)).get("materials", [])]


def main():
    import build_marks as bm
    import place_objects as po
    from road_projection import RoadFrames
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True)
    parser.add_argument("--config")
    parser.add_argument("--frames")
    args = parser.parse_args()
    stage = args.stage if os.path.isabs(args.stage) else os.path.join(ROOT, args.stage)
    stage_id = os.path.basename(stage.rstrip("/\\"))
    config_path = args.config or os.path.join(HERE, "dressing", stage_id + ".json")
    frames_path = args.frames or os.path.join(ROOT, "artifacts", "road-uv", stage_id, "road_frames.json")
    if not os.path.isfile(frames_path):
        sys.exit("Repères absents : %s" % frames_path)
    config = read_json(config_path)
    frames = RoadFrames.load(frames_path)
    axis = Axis(frames)
    hard = {m["name"] for m in read_json(os.path.join(stage, "road_materials.json"))["materials"] if m["kind"] in ("road", "kerb")}
    library = {a["id"] for a in read_json(os.path.join(ROOT, "content", "trackside", "assets.json"))["assets"]}
    missing = sorted({a for zone in config["zones"] for a in (assets_of(zone) if "asset" in zone else [])
                      if a not in library})
    for zone in config["zones"]:
        for member in zone.get("camps", {}).get("members", []):
            if member["asset"] not in library:
                missing.append(member["asset"])
        for distance in zone.get("brakeBoards", {}).get("distances", []):
            if "%s_%d" % (BOARD_PREFIX, distance) not in library:
                missing.append("%s_%d" % (BOARD_PREFIX, distance))
    if missing:
        sys.exit("Objets absents de assets.json : %s" % ", ".join(sorted(set(missing))))
    if config.get("blockedGround"):
        blocked = re.compile(config["blockedGround"])
        hard |= {name for name in glb_material_names(stage) if blocked.search(name)}
    ground = load_ground(stage, frames, hard)
    obstacles = Obstacles(read_json(os.path.join(stage, "obstacles.json")))
    existing = []
    trackside = os.path.join(stage, "trackside.json")
    if os.path.isfile(trackside):
        existing = [(i["x"], i["z"]) for i in read_json(trackside)["instances"]]
    found, st, heading = bm.corners(frames)
    instances = generate(axis, ground, obstacles, config, existing, os.path.join(HERE, "buildings"), (found, (st, heading)))
    changed = po.write_instances(os.path.join(stage, "dressing.json"), instances)
    counts = {}
    for item in instances:
        counts[item["asset"]] = counts.get(item["asset"], 0) + 1
    print("dressing.json : %d instances %s, %s" % (len(instances), json.dumps(counts, sort_keys=True), "écrit" if changed else "inchangé"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
