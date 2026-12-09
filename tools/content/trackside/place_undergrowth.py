"""Sous-bois et horizon de Sebring (prompt 23) : ajoute des palmiers nains, des buissons, des pins et un anneau d'arbres lointains
(imposteurs) à `vegetation.json`, sans toucher aux arbres existants.

python -I tools/content/trackside/place_undergrowth.py --stage content/stages/sebring [--frames artifacts/road-uv/sebring/road_frames.json]

Format de sortie : `content/stages/README.md#arbres-3d`. Les lignes ajoutées portent `"origin": "undergrowth"` : une relance les remplace,
les autres lignes (et leurs fins de ligne) restent d'origine. Même entrées, mêmes octets (graine fixe, aucun ordre dépendant de l'horloge).

Circuit rural (Road Atlanta) : si `dressing/<id>_horizon.json` a une clé `rural` (sans clé `undergrowth`), ses valeurs remplacent celles
des constantes ci-dessous (clés de `settings`) : essences, probabilités, distances, plafonds `maxBushes` et `maxRing`, grappes de buissons
sous les couverts (`each`), anneau commençant à `ringStartPercentile` des distances des arbres existants (au moins `ring.range[0]`),
altitude de l'anneau interpolée sur le relief des arbres voisins. Sans cette clé, les octets de sortie sont ceux d'avant.
Clés facultatives (Daytona) : `blockedGround` (expression des matériaux du GLB à traiter comme sol dur : aucun buisson ni arbre de lisière dessus)
et `ringKeepOutM` (aucun arbre d'anneau à moins de cette distance d'un objet de `trackside.json` ou `dressing.json`).

Circuits de feuillus (prompt 13) : clés `ringTerrain` (l'anneau commence au bord de `terrain.bin`, `ringEdgeM` de marge ; son altitude suit le relief lu dans
`terrain.bin` et `far_height.bin`, jamais écrits ; sans arbre d'origine, les bornes viennent de l'axe) et `variants` du registre
`content/vegetation/species.json` (défaut 3, option `--species`) : `rng.randrange(variants)` au même appel, donc mêmes octets sans la clé. Les
essences à `variants` >= 5 passent une décorrélation sans tirage : deux arbres de même essence à moins de 6 m n'ont pas la même variante avec
un lacet à moins de 30 degrés (variante suivante libre, sinon lacet tourné).

Circuit en ville : si `dressing/<id>_horizon.json` a une clé `undergrowth`, les zones ci-dessous sont remplacées par les siennes (Long
Beach) : `massifs` (grappes de buissons sur les seuls matériaux de `ground` : pelouses et terre, mêmes rejets) et `farTrees` (arbres
lointains en masses sur le terrain de base hors d'eau, sans autre géométrie, relevé de `place_horizon.py`, à l'écart des tours de
`horizon.json`). Ses lignes sont insérées avant les palmiers (`"origin":"palms"`) : `replace_palms.py` relancé ne change rien.

Zones :
- sous-bois : 1 à 3 `saw_palmetto` ou `scrub` à 1,5-4,5 m d'un arbre existant (0 à 300 m de l'axe), au pied des clôtures (côté opposé à la piste)
  et en bouquets plus lâches ;
- lisière : un `slash_pine` derrière un arbre isolé (peu de voisins à 12 m), plus loin de l'axe ;
- anneau : `slash_pine` et `laurel_oak` au-delà de 820 m de l'axe, en masses (bruit de valeur) séparées de clairières, à 35 m au moins des arbres existants ;
  seule leur altitude est lue (sol voisin des arbres existants), ils ne sont vus qu'en imposteurs.
Rejets du sous-bois et de la lisière (même test que `place_dressing.py`) : à moins de `demi-largeur + 4 m` de l'axe, hors sol du GLB d'origine,
surface en dur (`road_materials.json`), sous un toit, pas derrière le premier obstacle de `obstacles.json`, couronne (`rMaxM`) à moins de
`clearanceM` de l'axe (12 m, demi-largeur de `rubber`), à moins de 1,2 m d'un autre objet (arbre, `trackside.json`, `dressing.json`, ajout).
"""
import argparse
import json
import math
import os
import random
import re
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
for sub in ("", "road_uv", "trackside"):
    sys.path.insert(0, os.path.join(ROOT, "tools", "content", sub))

import place_dressing as pd  # noqa: E402

ORIGIN = "undergrowth"
MARKER = ', "origin": "%s"' % ORIGIN
SEED = 23
GAP = 1.2                       # m entre deux objets
CLEARANCE_MARGIN = 1.0          # m au-delà de clearanceM + rMaxM

UNDER = [("saw_palmetto", 0.6, (1.45, 1.85), 3.0), ("scrub", 0.4, (1.9, 2.5), 3.0)]   # (espèce, poids, hauteur, rMaxM)
UNDER_TREE_RANGE = (14.0, 300.0)   # m de l'axe : arbres entourés
UNDER_TREE_PROB = 0.2
UNDER_EACH = (1, 3)
UNDER_RADIUS = (1.5, 4.5)
FENCE_PROB = 0.07
FENCE_BEHIND = (1.5, 3.5)
FENCE_LATERAL = 2.5
PINE = ("slash_pine", (23.0, 27.5), 6.0)
PINE_TREE_RANGE = (60.0, 450.0)
PINE_PROB = 0.3
PINE_BEHIND = (3.5, 9.0)
PINE_MAX_NEIGHBOURS = 14        # voisins à PINE_NEIGHBOUR_RADIUS : au-delà, l'arbre n'est pas en lisière
PINE_NEIGHBOUR_RADIUS = 12.0
RING_RANGE = (820.0, 1350.0)    # m de l'axe
RING_SPACING = 35.0
RING_MASS = (0.42, 0.95)        # seuil du bruit (au-dessus : peuplé)
RING = [("slash_pine", 0.45, (22.0, 28.0), 8.0), ("laurel_oak", 0.55, (12.0, 17.0), 14.0)]
RING_CELL = 100.0               # m : maille du relevé d'altitude
DEFAULT_VARIANTS = 3
VARIANTS = {}                   # essence -> nombre de variantes (registre) ; vide : 3 partout
DECORRELATE_FROM = 5            # variantes : décorrélation à partir de ce nombre
DECORRELATE_RADIUS = 6.0        # m
DECORRELATE_YAW = 30.0          # degrés
TERRAIN_CELL = 30.0             # m : maille de la couverture de terrain.bin
FAR_BLOCK = 16                  # cellules de far_height.bin par bloc (minimum du bloc = sol sous les objets)


def settings(rural):
    """Réglages du mode campagne : constantes par défaut, remplacées clé par clé par `rural` (liste -> tuple)."""
    p = {"under": UNDER, "treeRange": UNDER_TREE_RANGE, "treeProb": UNDER_TREE_PROB, "each": UNDER_EACH, "radius": UNDER_RADIUS,
         "fenceProb": FENCE_PROB, "fenceBehind": FENCE_BEHIND, "fenceLateral": FENCE_LATERAL,
         "pines": [(PINE[0], 1.0, PINE[1], PINE[2])], "pineTreeRange": PINE_TREE_RANGE, "pineProb": PINE_PROB, "pineBehind": PINE_BEHIND,
         "pineMaxNeighbours": PINE_MAX_NEIGHBOURS, "pineNeighbourRadius": PINE_NEIGHBOUR_RADIUS,
         "ring": RING, "ringRange": RING_RANGE, "ringSpacing": RING_SPACING, "ringMass": RING_MASS, "ringStartPercentile": None,
         "ringRelief": False, "maxBushes": None, "maxRing": None, "blockedGround": None, "ringKeepOutM": None,
         "ringTerrain": False, "ringEdgeM": 0.0}
    for key, value in (rural or {}).items():
        if key not in p:
            sys.exit("Clé `rural` inconnue : %s" % key)
        p[key] = tuple(tuple(v) if isinstance(v, list) else v for v in value) if isinstance(value, list) and key in ("under", "pines", "ring") else \
            (tuple(value) if isinstance(value, list) else value)
    return p


def variant_of(rng, species):
    """Variante tirée : `randrange(3)` sans entrée au registre (même appel du générateur qu'avant)."""
    return rng.randrange(VARIANTS.get(species, DEFAULT_VARIANTS))


def load_variants(path):
    """Nombre de variantes par essence (`variants` de species.json) ; clé absente : 3."""
    if not os.path.isfile(path):
        return {}
    return {s["id"]: int(s["variants"]) for s in read_json(path)["species"] if "variants" in s}


def decorrelate(trees, added):
    """Variante des essences à `variants` >= 5 : deux arbres de même essence à moins de 6 m ne partagent pas variante et lacet (< 30 degrés).
    Aucun tirage : variante suivante libre, sinon lacet tourné par pas de 31 degrés. Seuls `added` changent ; `trees` reste fixe."""
    grid, r2 = {}, DECORRELATE_RADIUS * DECORRELATE_RADIUS

    def cell(t):
        return math.floor(t["x"] / DECORRELATE_RADIUS), math.floor(t["z"] / DECORRELATE_RADIUS)

    def clash(t, variant, yaw):
        kx, kz = cell(t)
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for o in grid.get((t["species"], kx + dx, kz + dz), ()):
                    if o is t or o["variant"] != variant or (o["x"] - t["x"]) ** 2 + (o["z"] - t["z"]) ** 2 >= r2:
                        continue
                    gap = abs(o["yawDeg"] - yaw) % 360.0
                    if min(gap, 360.0 - gap) < DECORRELATE_YAW:
                        return True
        return False

    def remember(t):
        kx, kz = cell(t)
        grid.setdefault((t["species"], kx, kz), []).append(t)

    for t in trees:
        if VARIANTS.get(t["species"], DEFAULT_VARIANTS) >= DECORRELATE_FROM:
            remember(t)
    changed = 0
    for t in added:
        n = VARIANTS.get(t["species"], DEFAULT_VARIANTS)
        if n < DECORRELATE_FROM:
            continue
        if clash(t, t["variant"], t["yawDeg"]):
            changed += 1
            for turn in range(12):
                yaw = round((t["yawDeg"] + 31.0 * turn) % 360.0, 1)
                free = [(t["variant"] + k) % n for k in range(1, n) if not clash(t, (t["variant"] + k) % n, yaw)]
                if free:
                    t["variant"], t["yawDeg"] = free[0], yaw
                    break
        remember(t)
    return changed


class TerrainRelief:
    """Relief de l'anneau : bord de `terrain.bin` (couverture en mailles de 30 m, dilatée) et altitude de `far_height.bin` (minimum par bloc)."""

    def __init__(self, stage, edge_m):
        data = open(os.path.join(stage, "terrain.bin"), "rb").read()
        if data[0] != 4 or struct.unpack_from("<I", data, 1)[0] != 0x31545352:
            sys.exit("terrain.bin : en-tête RST1 attendu")
        vc, fc = struct.unpack_from("<ii", data, 5)
        v = np.frombuffer(data, dtype="<f4", count=vc * 6, offset=13).reshape(vc, 6)[:, :3].astype(np.float64)
        faces = np.frombuffer(data, dtype=np.dtype([("i", "<i4", 3), ("m", "u1")]), count=fc, offset=13 + 24 * vc)["i"]
        tri = v[faces]
        pts = np.concatenate([v, tri.mean(axis=1), (tri[:, 0] + tri[:, 1]) / 2, (tri[:, 1] + tri[:, 2]) / 2, (tri[:, 2] + tri[:, 0]) / 2])
        gx, gz = -pts[:, 1], -pts[:, 0]                      # ISO -> Godot
        self.lo = (math.floor(gx.min() / TERRAIN_CELL) - 2, math.floor(gz.min() / TERRAIN_CELL) - 2)
        ix = np.floor(gx / TERRAIN_CELL).astype(int) - self.lo[0]
        iz = np.floor(gz / TERRAIN_CELL).astype(int) - self.lo[1]
        grid = np.zeros((int(ix.max()) + 3, int(iz.max()) + 3), dtype=bool)
        grid[ix, iz] = True
        reach = 1 + int(math.ceil(max(edge_m, 0.0) / TERRAIN_CELL))
        dil = np.zeros_like(grid)
        w, h = grid.shape
        for dx in range(-reach, reach + 1):
            for dz in range(-reach, reach + 1):
                if dx * dx + dz * dz <= reach * reach + 1:
                    dil[max(dx, 0):w + min(dx, 0), max(dz, 0):h + min(dz, 0)] |= grid[max(-dx, 0):w + min(-dx, 0), max(-dz, 0):h + min(-dz, 0)]
        self.covered = dil
        self.far = None
        path = os.path.join(stage, "far_height.bin")
        if os.path.isfile(path):
            raw = open(path, "rb").read()
            if raw[:4] == b"RGFH":
                width, height = struct.unpack_from("<ii", raw, 8)
                self.far_origin = struct.unpack_from("<2f", raw, 16)
                self.far_cell, base = struct.unpack_from("<2f", raw, 24)
                values = np.frombuffer(raw, dtype="<f2", count=width * height, offset=32).reshape(height, width).astype(np.float32)
                values = np.where(values < -1000.0, np.inf, values + base)
                b = FAR_BLOCK
                h2, w2 = height // b * b, width // b * b
                blocks = values[:h2, :w2].reshape(h2 // b, b, w2 // b, b).min(axis=(1, 3))
                self.far = np.where(np.isinf(blocks), np.nan, blocks)

    def is_covered(self, x, z):
        i, j = math.floor(x / TERRAIN_CELL) - self.lo[0], math.floor(z / TERRAIN_CELL) - self.lo[1]
        return 0 <= i < self.covered.shape[0] and 0 <= j < self.covered.shape[1] and bool(self.covered[i, j])

    def height(self, x, z):
        """Sol d'après far_height.bin (minimum du bloc, blocs voisins si vide) ; None sans donnée."""
        if self.far is None:
            return None
        size = self.far_cell * FAR_BLOCK
        i, j = int((x - self.far_origin[0]) // size), int((z - self.far_origin[1]) // size)
        for reach in range(0, 6):
            found = [self.far[b, a] for b in range(j - reach, j + reach + 1) for a in range(i - reach, i + reach + 1)
                     if max(abs(a - i), abs(b - j)) == reach and 0 <= a < self.far.shape[1] and 0 <= b < self.far.shape[0]
                     and not math.isnan(self.far[b, a])]
            if found:
                return float(sum(found) / len(found))
        return None


def pick(rng, table):
    """Espèce tirée selon les poids : (espèce, hauteur, rMaxM)."""
    x, acc = rng.random() * sum(t[1] for t in table), 0.0
    for species, weight, height, r_max in table:
        acc += weight
        if x <= acc:
            return species, rng.uniform(*height), r_max
    species, _, height, r_max = table[-1]
    return species, rng.uniform(*height), r_max


def hash01(ix, iz, seed):
    """Bruit entier -> [0, 1), indépendant de l'ordre d'appel."""
    h = (ix * 374761393 + iz * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFFFF) / float(0x1000000)


def value_noise(x, z, scale, seed):
    gx, gz = x / scale, z / scale
    ix, iz = math.floor(gx), math.floor(gz)
    fx, fz = gx - ix, gz - iz
    ux, uz = fx * fx * (3 - 2 * fx), fz * fz * (3 - 2 * fz)
    a, b = hash01(ix, iz, seed), hash01(ix + 1, iz, seed)
    c, d = hash01(ix, iz + 1, seed), hash01(ix + 1, iz + 1, seed)
    return a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz


class Neighbours:
    """Grille de points (x, z Godot) : voisins dans un rayon."""

    def __init__(self, points, cell):
        self.cell, self.grid = cell, {}
        for x, z in points:
            self.grid.setdefault((math.floor(x / cell), math.floor(z / cell)), []).append((x, z))

    def count(self, x, z, radius):
        kx, kz, reach = math.floor(x / self.cell), math.floor(z / self.cell), int(math.ceil(radius / self.cell))
        total = 0
        for dx in range(-reach, reach + 1):
            for dz in range(-reach, reach + 1):
                total += sum(1 for ox, oz in self.grid.get((kx + dx, kz + dz), ()) if (ox - x) ** 2 + (oz - z) ** 2 < radius * radius)
        return total


def godot_dist_to_axis(axis, x, z):
    """(distance à l'axe, station, pied de l'axe ISO) d'un point Godot (x, z)."""
    station, foot, dist = axis.nearest(np.array([-z, -x]))
    return dist, station, foot


class Planner:
    def __init__(self, axis, ground, obstacles, trees, others, clearance):
        self.axis, self.clearance = axis, clearance
        self.ctx = pd.Context(axis, ground, obstacles, [(t["x"], t["z"]) for t in trees] + list(others))
        self.out = []
        self.bushes = 0

    def place(self, rng, species, height, r_max, x, z, gap=GAP):
        """Ajoute la plante en (x, z) Godot si elle passe tous les rejets."""
        iso = np.array([-z, -x])
        dist, _, _ = godot_dist_to_axis(self.axis, x, z)
        if dist < self.clearance + r_max + CLEARANCE_MARGIN:
            return False
        found = self.ctx.valid(species, iso, gap)
        if found is None:
            return False
        _, _, ground_y = found
        self.ctx._add_grid(x, z)
        self.out.append({"species": species, "variant": variant_of(rng, species), "x": round(x, 2), "y": round(float(ground_y), 2), "z": round(z, 2),
                         "yawDeg": round(rng.uniform(0, 360), 1), "heightM": round(height, 2), "rMaxM": r_max})
        return True


def full(planner, p):
    return p["maxBushes"] is not None and planner.bushes >= p["maxBushes"]


def around_trees(planner, rng, trees, p):
    placed = 0
    for tree in trees:
        dist, _, _ = godot_dist_to_axis(planner.axis, tree["x"], tree["z"])
        if not (p["treeRange"][0] <= dist <= p["treeRange"][1]) or rng.random() > p["treeProb"]:
            continue
        for _ in range(rng.randint(*p["each"])):
            if full(planner, p):
                return placed
            angle, radius = rng.uniform(0, 2 * math.pi), rng.uniform(*p["radius"])
            species, height, r_max = pick(rng, p["under"])
            if planner.place(rng, species, height, r_max, tree["x"] + radius * math.cos(angle), tree["z"] + radius * math.sin(angle)):
                placed += 1
                planner.bushes += 1
    return placed


def along_fences(planner, rng, posts, p):
    placed = 0
    for post in posts:
        if rng.random() > p["fenceProb"]:
            continue
        dist, _, foot = godot_dist_to_axis(planner.axis, post[0], post[1])
        away = np.array([post[0], post[1]]) - np.array([-foot[1], -foot[0]])
        norm = np.linalg.norm(away)
        if norm < 1e-6:
            continue
        away /= norm
        side = np.array([-away[1], away[0]])
        for _ in range(rng.randint(1, 2)):
            if full(planner, p):
                return placed
            at = np.array(post) + away * rng.uniform(*p["fenceBehind"]) + side * rng.uniform(-p["fenceLateral"], p["fenceLateral"])
            species, height, r_max = pick(rng, p["under"])
            if planner.place(rng, species, height, r_max, float(at[0]), float(at[1])):
                placed += 1
                planner.bushes += 1
    return placed


def pines(planner, rng, trees, neighbours, p):
    placed = 0
    species, height_range, r_max = PINE
    for tree in trees:
        dist, _, foot = godot_dist_to_axis(planner.axis, tree["x"], tree["z"])
        if not (p["pineTreeRange"][0] <= dist <= p["pineTreeRange"][1]) or rng.random() > p["pineProb"]:
            continue
        if neighbours.count(tree["x"], tree["z"], p["pineNeighbourRadius"]) > p["pineMaxNeighbours"]:
            continue
        away = np.array([tree["x"], tree["z"]]) - np.array([-foot[1], -foot[0]])
        away /= max(np.linalg.norm(away), 1e-6)
        side = np.array([-away[1], away[0]])
        at = np.array([tree["x"], tree["z"]]) + away * rng.uniform(*p["pineBehind"]) + side * rng.uniform(-3.0, 3.0)
        if p["pines"] == [(PINE[0], 1.0, PINE[1], PINE[2])]:      # Sebring : tirages d'origine
            placed += planner.place(rng, species, rng.uniform(*height_range), r_max, float(at[0]), float(at[1]), gap=4.0)
        else:
            species, height, r_max = pick(rng, p["pines"])
            placed += planner.place(rng, species, height, r_max, float(at[0]), float(at[1]), gap=4.0)
    return placed


def ring(axis, trees, rng, existing, p):
    """Anneau lointain : maille décalée, masses de bruit, altitude du sol voisin des arbres existants."""
    cells = {}
    for t in trees:
        cells.setdefault((math.floor(t["x"] / RING_CELL), math.floor(t["z"] / RING_CELL)), []).append(t["y"])
    mean = {k: sum(v) / len(v) for k, v in cells.items()}

    def altitude(x, z):
        kx, kz = math.floor(x / RING_CELL), math.floor(z / RING_CELL)
        for reach in range(0, 12):
            found = [mean[(kx + dx, kz + dz)] for dx in range(-reach, reach + 1) for dz in range(-reach, reach + 1)
                     if max(abs(dx), abs(dz)) == reach and (kx + dx, kz + dz) in mean]
            if found:
                return sum(found) / len(found)
        return -1.4

    def relief(x, z):
        """Altitude suivant le relief : moyenne pondérée (1/d) des 6 cellules les plus proches portant des arbres."""
        kx, kz = math.floor(x / RING_CELL), math.floor(z / RING_CELL)
        best = []
        for reach in range(0, 40):
            best = sorted(((((k[0] + 0.5) * RING_CELL - x) ** 2 + ((k[1] + 0.5) * RING_CELL - z) ** 2, v) for k, v in mean.items()
                           if max(abs(k[0] - kx), abs(k[1] - kz)) == reach)) + best
            if len(best) >= 6 and reach >= 1:
                break
        best = sorted(best)[:6]
        if not best:
            return -1.4
        weights = [1.0 / (math.sqrt(d) + RING_CELL) for d, _ in best]
        return sum(w * v for w, (_, v) in zip(weights, best)) / sum(weights)

    relief_map = p.get("_relief")
    low_range = p["ringRange"][0]
    if p["ringStartPercentile"] is not None:
        distances = sorted(godot_dist_to_axis(axis, t["x"], t["z"])[0] for t in trees)
        low_range = max(low_range, distances[min(len(distances) - 1, int(len(distances) * p["ringStartPercentile"]))])
    altitude = relief if p["ringRelief"] else altitude
    if relief_map is not None:
        fallback = altitude if trees else (lambda x, z: -1.4)
        altitude = lambda x, z: (lambda h: fallback(x, z) if h is None else h)(relief_map.height(x, z))   # noqa: E731
    spacing, mass_range, high_range = p["ringSpacing"], p["ringMass"], p["ringRange"][1]

    near = Neighbours([(t["x"], t["z"]) for t in trees], 40.0)
    keep_out = Neighbours(list(existing), p["ringKeepOutM"]) if p["ringKeepOutM"] and existing else None
    xs, zs = [t["x"] for t in trees], [t["z"] for t in trees]
    if relief_map is not None:               # bornes de l'axe : un circuit sans arbre d'origine reste couvert
        xs, zs = xs + [float(v) for v in -axis.p[:, 1]], zs + [float(v) for v in -axis.p[:, 0]]
    lo_x, hi_x = min(xs) - high_range, max(xs) + high_range
    lo_z, hi_z = min(zs) - high_range, max(zs) + high_range
    out = []
    ix = 0
    x = lo_x
    while x < hi_x:
        z = lo_z
        while z < hi_z:
            px, pz = x + rng.uniform(-0.4, 0.4) * spacing, z + rng.uniform(-0.4, 0.4) * spacing
            dist, _, _ = godot_dist_to_axis(axis, px, pz)
            mass = value_noise(px, pz, 160.0, SEED) * 0.65 + value_noise(px, pz, 45.0, SEED + 1) * 0.35
            if low_range <= dist <= high_range and mass_range[0] <= mass <= mass_range[1] and near.count(px, pz, 35.0) == 0 \
                    and (relief_map is None or not relief_map.is_covered(px, pz)) \
                    and (keep_out is None or keep_out.count(px, pz, p["ringKeepOutM"]) == 0):
                species, height, r_max = pick(rng, p["ring"])
                out.append({"species": species, "variant": variant_of(rng, species), "x": round(px, 2), "y": round(altitude(px, pz), 2), "z": round(pz, 2),
                            "yawDeg": round(rng.uniform(0, 360), 1), "heightM": round(height, 2), "rMaxM": r_max})
            z += spacing
        x += spacing
    if p["maxRing"] is not None and len(out) > p["maxRing"]:
        keep = sorted(random.Random(SEED + 7).sample(range(len(out)), p["maxRing"]))
        out = [out[i] for i in keep]
    return out


# ---------------------------------------------------------------- circuit en ville (clé `undergrowth`)

def sample_on(triangles, rng, count):
    """`count` points (ISO) tirés sur des triangles, proportionnellement à leur aire en plan."""
    area = np.abs(np.cross(triangles[:, 1] - triangles[:, 0], triangles[:, 2] - triangles[:, 0])[:, 2]) / 2.0
    total = np.cumsum(area)
    out = []
    for _ in range(count):
        i = min(int(np.searchsorted(total, rng.random() * total[-1])), len(triangles) - 1)
        r1, r2 = math.sqrt(rng.random()), rng.random()
        out.append(triangles[i, 0] * (1 - r1) + triangles[i, 1] * (r1 * (1 - r2)) + triangles[i, 2] * (r1 * r2))
    return out


def massifs(planner, rng, spec, triangles):
    """Grappes de buissons sur les triangles `triangles` (pelouses, terre) : le sol retenu sous chaque plante doit être l'un d'eux."""
    from glb_geometry import SurfaceIndex
    grass = SurfaceIndex(triangles)

    def on_grass(x, z):
        iso = np.array([-z, -x])
        _, foot, dist = planner.axis.nearest(iso)
        if not spec["range"][0] <= dist <= spec["range"][1]:
            return False
        found = planner.ctx.ground.query(iso, foot[2])
        if found is None:
            return False
        _, heights = grass.hits(iso)
        return bool((np.abs(heights - found[0]) < 0.15).any())

    centres, placed, clumps = [], 0, 0
    for point in sample_on(triangles, rng, spec["attempts"]):
        if clumps >= spec["clumps"]:
            break
        x, z = -float(point[1]), -float(point[0])
        if any((x - a) ** 2 + (z - b) ** 2 < spec["clumpSpacing"] ** 2 for a, b in centres) or not on_grass(x, z):
            continue
        grown = 0
        for _ in range(rng.randint(*spec["each"])):
            for _ in range(6):
                angle, radius = rng.uniform(0, 2 * math.pi), spec["spread"] * math.sqrt(rng.random())
                px, pz = x + radius * math.cos(angle), z + radius * math.sin(angle)
                species, height, r_max = pick(rng, spec["species"])
                if on_grass(px, pz) and planner.place(rng, species, height, r_max, px, pz, spec["gap"]):
                    grown += 1
                    break
        if grown:
            centres.append((x, z))
            clumps += 1
            placed += grown
    return placed, clumps


def far_trees(axis, world, rng, spec, trees, towers):
    """Arbres lointains (imposteurs) en masses sur le terrain de base hors d'eau ; `towers` : (x, z Godot, rayon)."""
    near = Neighbours([(t["x"], t["z"]) for t in trees], 40.0)
    low, high = spec["range"]
    xs, zs = -axis.p[:, 1], -axis.p[:, 0]
    out = []
    x = float(xs.min()) - high
    while x < xs.max() + high:
        z = float(zs.min()) - high
        while z < zs.max() + high:
            px, pz = x + rng.uniform(-0.4, 0.4) * spec["spacing"], z + rng.uniform(-0.4, 0.4) * spec["spacing"]
            z += spec["spacing"]
            mass = value_noise(px, pz, spec["noiseM"], spec["seed"]) * 0.65 + value_noise(px, pz, spec["noiseM"] * 0.28, spec["seed"] + 1) * 0.35
            if not spec["mass"][0] <= mass <= spec["mass"][1]:
                continue
            iso = np.array([-pz, -px])
            dist, _, _ = godot_dist_to_axis(axis, px, pz)
            if not low <= dist <= high:
                continue
            found = world.ground(iso)
            if found is None or found[0] or not world.clear(iso, spec["marginM"]):
                continue
            if near.count(px, pz, spec["keepM"]) or any((px - a) ** 2 + (pz - b) ** 2 < (r + spec["marginM"]) ** 2 for a, b, r in towers):
                continue
            species, height, r_max = pick(rng, spec["species"])
            out.append({"species": species, "variant": variant_of(rng, species), "x": round(px, 2), "y": round(float(found[1]) - 0.3, 2), "z": round(pz, 2),
                        "yawDeg": round(rng.uniform(0, 360), 1), "heightM": round(height, 2), "rMaxM": r_max})
        x += spec["spacing"]
    if len(out) > spec["maxCount"]:
        keep = sorted(rng.sample(range(len(out)), spec["maxCount"]))
        out = [out[i] for i in keep]
    return out


def city(stage, config, axis, frames, hard, trees, others, clearance):
    """Ajouts d'un circuit en ville : (arbres ajoutés, résumé)."""
    import glb_edit
    import place_horizon as ph
    from glb_geometry import GlbGeometry
    from pathlib import Path
    spec = config["undergrowth"]
    glb = GlbGeometry(next(Path(stage).glob("*.glb")), prepare=glb_edit.original_state)
    parts = [part for index in sorted(glb.mesh_nodes) for part in glb.parts(index)]
    world = ph.World(parts, config["world"])
    wanted = re.compile(spec["massifs"]["ground"])
    grass = np.concatenate([np.asarray(t, dtype=np.float64) for name, t in parts if len(t) and wanted.search(name)])
    normal = np.cross(grass[:, 1] - grass[:, 0], grass[:, 2] - grass[:, 0])
    grass = grass[normal[:, 2] > 0.5 * np.maximum(np.linalg.norm(normal, axis=1), 1e-9)]
    ground = pd.load_ground(stage, frames, hard)
    obstacles = pd.Obstacles(read_json(os.path.join(stage, "obstacles.json")))
    planner = Planner(axis, ground, obstacles, trees, others, clearance)
    rng = random.Random(spec["seed"])
    bushes, clumps = massifs(planner, rng, spec["massifs"], grass)
    horizon = os.path.join(stage, config.get("output", "horizon.json"))
    radii = {v["asset"]: v["radius"] for v in config["towers"]["variants"]}
    towers = [(i["x"], i["z"], radii[i["asset"]] * i["scale"][0]) for i in read_json(horizon)["instances"]] if os.path.isfile(horizon) else []
    far = far_trees(axis, world, random.Random(spec["farTrees"]["seed"]), spec["farTrees"], trees, towers)
    return planner.out + far, "massifs %d (%d buissons), lointains %d" % (clumps, bushes, len(far))


def line(tree):
    return ('    {"species": "%s", "variant": %d, "x": %s, "y": %s, "z": %s, "yawDeg": %s, "heightM": %s, "rMaxM": %s%s}' %
            (tree["species"], tree["variant"], tree["x"], tree["y"], tree["z"], tree["yawDeg"], tree["heightM"], tree["rMaxM"], MARKER))


def write(path, lines, first, close, eol, body):
    """Réécrit `vegetation.json` : `body` (lignes d'arbres sans virgule) entre les lignes `first` et `close`."""
    new = lines[:first + 1] + [l + "," for l in body[:-1]] + [body[-1]] + lines[close:]
    with open(path, "wb") as handle:
        handle.write(eol.join(new).encode("utf-8"))


def report(stage_id, added, summary, originals):
    per_species = {}
    for tree in added:
        per_species[tree["species"]] = per_species.get(tree["species"], 0) + 1
    print("sous-bois %s : %d ajoutés (%s), %d arbres d'origine inchangés ; essences %s" %
          (stage_id, len(added), summary, originals, json.dumps(per_species, sort_keys=True)))


def read_json(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def main():
    from road_projection import RoadFrames
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", required=True)
    ap.add_argument("--frames")
    ap.add_argument("--config")
    ap.add_argument("--species", help="registre des essences (défaut content/vegetation/species.json)")
    args = ap.parse_args()
    stage = args.stage if os.path.isabs(args.stage) else os.path.join(ROOT, args.stage)
    stage_id = os.path.basename(stage.rstrip("/\\"))
    frames_path = args.frames or os.path.join(ROOT, "artifacts", "road-uv", stage_id, "road_frames.json")
    if not os.path.isfile(frames_path):
        sys.exit("Repères absents : %s" % frames_path)
    path = os.path.join(stage, "vegetation.json")
    with open(path, "rb") as handle:
        text = handle.read().decode("utf-8")
    eol = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(eol)
    first = next(i for i, l in enumerate(lines) if l.strip() == '"trees": [')
    close = next(i for i in range(len(lines) - 1, first, -1) if lines[i].strip() == "]")
    kept = [l.rstrip(",") for l in lines[first + 1:close] if MARKER not in l]
    trees = [json.loads(l) for l in kept]
    data = json.loads(text)
    clearance = float(data.get("clearanceM", read_json(os.path.join(stage, "stage.json"))["rubber"]["halfWidthMeters"]))

    frames = RoadFrames.load(frames_path)
    axis = pd.Axis(frames)
    hard = {m["name"] for m in read_json(os.path.join(stage, "road_materials.json"))["materials"] if m["kind"] in ("road", "kerb")}
    config_path = args.config or os.path.join(HERE, "dressing", stage_id + "_horizon.json")
    config = read_json(config_path) if os.path.isfile(config_path) else {}
    VARIANTS.clear()
    VARIANTS.update(load_variants(args.species or os.path.join(ROOT, "content", "vegetation", "species.json")))

    # Clôtures : seulement les objets de `trackside.json` du circuit ; leurs positions et celles de l'habillage restent à 1,2 m.
    objects = read_json(os.path.join(stage, "trackside.json"))["instances"] if os.path.isfile(os.path.join(stage, "trackside.json")) else []
    dressing = read_json(os.path.join(stage, "dressing.json"))["instances"] if os.path.isfile(os.path.join(stage, "dressing.json")) else []
    others = [(i["x"], i["z"]) for i in objects + dressing]
    posts = sorted((i["x"], i["z"]) for i in objects if i["asset"] == "fence_post")

    if "undergrowth" in config:
        added, summary = city(stage, config, axis, frames, hard, trees, others, clearance)
        before = next((i for i, l in enumerate(kept) if '"palms"' in l), len(kept))
        write(path, lines, first, close, eol, kept[:before] + [line(tree) for tree in added] + kept[before:])
        report(stage_id, added, summary, len(trees))
        return 0

    p = settings(config.get("rural"))
    if p["ringTerrain"]:
        p["_relief"] = TerrainRelief(stage, p["ringEdgeM"])
    if p["blockedGround"]:       # matériaux du GLB où rien ne pousse (infield, parkings) : traités comme de la chaussée
        blocked = re.compile(p["blockedGround"])
        hard |= {name for name in pd.glb_material_names(stage) if blocked.search(name)}
    ground = pd.load_ground(stage, frames, hard)
    obstacles = pd.Obstacles(read_json(os.path.join(stage, "obstacles.json")))
    planner = Planner(axis, ground, obstacles, trees, others, clearance)
    rng = random.Random(SEED)
    counts = {"sous-bois": around_trees(planner, rng, trees, p), "clôtures": along_fences(planner, rng, posts, p)}
    counts["lisière"] = pines(planner, rng, trees, Neighbours([(t["x"], t["z"]) for t in trees], 20.0), p)
    far = ring(axis, trees, rng, others, p)
    added = planner.out + far
    decorrelate(trees, added)
    write(path, lines, first, close, eol, kept + [line(tree) for tree in added])
    report(stage_id, added, "%s ; anneau %d" % (", ".join("%s %d" % kv for kv in counts.items()), len(far)), len(trees))
    return 0


if __name__ == "__main__":
    sys.exit(main())
