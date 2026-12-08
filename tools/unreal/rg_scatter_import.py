"""Cailloux et débris en bord de piste (plan 86, prompt 06) : dispersion déterministe, à l'import, des modèles Poly Haven du rôle rocks.

Sols : triangles des classes gravier, terre et herbe (rg_ground_scan.classes_of), normale peu inclinée ; distance au bord de la route
mesurée sur une grille de 0,5 m rasterisée depuis les triangles de la classe route, indexée par une grille spatiale de 2 m.
Trois paliers (UnrealTracksideScatter : 50, 100, 150 %), chacun la moitié de la densité de 100 % ; le tirage est initialisé par l'empreinte
de l'identifiant du circuit : même import, mêmes instances. Rendu : ARacingScatter, un composant par palier et par modèle (étiquette RgScatterTier<N>).
Journal : RG_IMPORT scatter.
"""
import math
import random
import zlib

import unreal

import rg_grass as grass
import rg_ground_import as ground
import rg_ground_scan as scan

TIERS = 3
# classe -> (densité de 100 % en /m², distance minimale au bord de la route en m, maximale) ; chaque palier = la moitié.
RULES = {"gravier": (1.6, 0.5, 12.0), "terre": (1.0, 0.5, 12.0), "herbe": (0.2, 0.5, 3.0)}
MIN_UP = 0.7
SIZE_MIN, SIZE_MAX = 0.04, 0.18   # m, plus grande dimension
SINK = 0.30                       # part de la hauteur enfoncée
TILT = 10.0                       # degrés autour de la normale
FINE = 0.5                        # m, grille de la route
COARSE = 2.0                      # m, grille spatiale


def log(message):
    unreal.log("RG_IMPORT scatter " + message)


def collect(glb, doc, world_matrices, apply, kinds):
    """{classe : [(a, b, c)]} : triangles glTF (mètres, Y en haut) des matériaux dont le nom est dans kinds {nom : classe}, nœuds appliqués."""
    found = {name: kind for name, kind in kinds.items()}
    triangles = {}
    world = world_matrices(doc)
    binary = grass.GlbBinary(glb, doc)
    try:
        for node_index, node in enumerate(doc["nodes"]):
            if "mesh" not in node:
                continue
            for primitive in doc["meshes"][node["mesh"]]["primitives"]:
                index = primitive.get("material")
                kind = found.get(doc["materials"][index].get("name", "")) if index is not None else None
                if kind is None or primitive.get("mode", 4) != 4:
                    continue
                matrix = world(node_index)
                points = [apply(matrix, p) for p in binary.read(primitive["attributes"]["POSITION"])]
                order = binary.read(primitive["indices"]) if "indices" in primitive else range(len(points))
                out = triangles.setdefault(kind, [])
                for t in range(0, len(order) - 2, 3):
                    out.append((points[order[t]], points[order[t + 1]], points[order[t + 2]]))
    finally:
        binary.close()
    return triangles


def cross(u, v):
    return (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def unit(v):
    n = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    return (v[0] / n, v[1] / n, v[2] / n) if n > 1e-12 else (0.0, 1.0, 0.0)


class RoadField:
    """Distance au bord de la route : cellules de 0,5 m couvertes par les triangles route, cellules de bord indexées par une grille de 2 m."""

    def __init__(self, triangles, reach):
        self.cells = set()
        for a, b, c in triangles:
            x0, x1 = min(a[0], b[0], c[0]), max(a[0], b[0], c[0])
            z0, z1 = min(a[2], b[2], c[2]), max(a[2], b[2], c[2])
            den = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
            if abs(den) < 1e-12:
                continue
            for i in range(int(math.floor(x0 / FINE)), int(math.floor(x1 / FINE)) + 1):
                px = (i + 0.5) * FINE
                for j in range(int(math.floor(z0 / FINE)), int(math.floor(z1 / FINE)) + 1):
                    pz = (j + 0.5) * FINE
                    w0 = ((b[2] - c[2]) * (px - c[0]) + (c[0] - b[0]) * (pz - c[2])) / den
                    w1 = ((c[2] - a[2]) * (px - c[0]) + (a[0] - c[0]) * (pz - c[2])) / den
                    if w0 >= 0 and w1 >= 0 and w0 + w1 <= 1:
                        self.cells.add((i, j))
        self.edges = {}
        for i, j in self.cells:
            if any((i + di, j + dj) not in self.cells for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                self.edges.setdefault((int(math.floor((i + 0.5) * FINE / COARSE)), int(math.floor((j + 0.5) * FINE / COARSE))), []).append(
                    ((i + 0.5) * FINE, (j + 0.5) * FINE))
        radius = int(math.ceil(reach / COARSE)) + 1
        self.reach, self.radius = reach, radius
        self.near = set()
        for ci, cj in self.edges:
            for di in range(-radius, radius + 1):
                for dj in range(-radius, radius + 1):
                    self.near.add((ci + di, cj + dj))

    def is_road(self, x, z):
        return (int(math.floor(x / FINE)), int(math.floor(z / FINE))) in self.cells

    def near_cell(self, x, z):
        return (int(math.floor(x / COARSE)), int(math.floor(z / COARSE))) in self.near

    def distance(self, x, z):
        """Distance au bord de route le plus proche (m), au plus reach ; None au-delà."""
        ci, cj = int(math.floor(x / COARSE)), int(math.floor(z / COARSE))
        best = self.reach * self.reach
        found = False
        for ring in range(self.radius + 1):
            if found and (ring - 1) * COARSE > math.sqrt(best):
                break
            for di in range(-ring, ring + 1):
                for dj in range(-ring, ring + 1):
                    if max(abs(di), abs(dj)) != ring:
                        continue
                    for ex, ez in self.edges.get((ci + di, cj + dj), ()):
                        d = (ex - x) ** 2 + (ez - z) ** 2
                        if d < best:
                            best, found = d, True
        return math.sqrt(best) if found else None


def prepare(stage, folder, glb, doc, scene, world_matrices, apply, to_unreal, rocks, prepare_mesh):
    """Avant la carte : [(palier, indice de modèle, [Transform])] et rapport. rocks : résultat de rg_polyhaven_import pour le rôle rocks ;
    prepare_mesh : réglage Nanite des maillages (import_content.configure_stage_mesh)."""
    meshes = []
    for entry in rocks:
        for path in entry["objects"][:1]:
            mesh = unreal.EditorAssetLibrary.load_asset(path)
            if isinstance(mesh, unreal.StaticMesh):
                prepare_mesh(mesh)
                unreal.EditorAssetLibrary.save_loaded_asset(mesh)
                meshes.append(mesh)
    report = {"models": len(meshes), "instances": [0] * TIERS, "byClass": {c: [0] * TIERS for c in RULES}, "onRoad": 0, "missing": []}
    if not meshes:
        report["missing"].append("modeles:rocks")
        log("modeles rocks absents : aucune instance")
        return [], report
    classes = scan.classes_of(ground.classify(doc, folder, scene), scene)
    kinds = {m["name"]: c for m, c, k in classes if (k == "sol") or c == "route"}
    triangles = collect(glb, doc, world_matrices, apply, kinds)
    reach = max(r[2] for r in RULES.values())
    road = RoadField(triangles.get("route", []), reach)
    seed = zlib.crc32(stage.encode("utf-8"))
    rng = random.Random(seed)
    bounds = []
    for mesh in meshes:
        box = mesh.get_bounds()
        ext, origin = box.box_extent, box.origin
        bounds.append((max(ext.x, ext.y, ext.z) * 2.0, ext.z * 2.0, origin.z - ext.z))
    groups = {}
    for tier in range(1, TIERS + 1):
        for kind, (density, dmin, dmax) in RULES.items():
            half = density / 2.0
            for a, b, c in triangles.get(kind, []):
                n = cross(sub(b, a), sub(c, a))
                length = math.sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2])
                if length < 1e-9 or abs(n[1]) < MIN_UP * length:
                    continue
                area = length / 2.0
                cx, cz = (a[0] + b[0] + c[0]) / 3.0, (a[2] + b[2] + c[2]) / 3.0
                span = max(abs(a[0] - cx), abs(b[0] - cx), abs(c[0] - cx), abs(a[2] - cz), abs(b[2] - cz), abs(c[2] - cz))
                if span < 8.0 and not road.near_cell(cx, cz) and not any(road.near_cell(cx + dx, cz + dz) for dx, dz in ((span, 0), (-span, 0), (0, span), (0, -span))):
                    continue
                expected = area * half
                count = int(expected) + (1 if rng.random() < expected - int(expected) else 0)
                normal = unit(n if n[1] > 0 else (-n[0], -n[1], -n[2]))
                for _ in range(count):
                    u, v = rng.random(), rng.random()
                    if u + v > 1:
                        u, v = 1 - u, 1 - v
                    p = tuple(a[k] + u * (b[k] - a[k]) + v * (c[k] - a[k]) for k in range(3))
                    if road.is_road(p[0], p[2]):
                        continue
                    d = road.distance(p[0], p[2])
                    if d is None or d < dmin or d > dmax:
                        continue
                    model = rng.randrange(len(meshes))
                    groups.setdefault((tier, model), []).append(make_transform(rng, p, normal, bounds[model], to_unreal))
                    report["instances"][tier - 1] += 1
                    report["byClass"][kind][tier - 1] += 1
    placed = [(t, m, transforms) for (t, m), transforms in sorted(groups.items())]
    placed = [(t, meshes[m], transforms) for t, m, transforms in placed]
    log(f"instances={report['instances']} modeles={len(meshes)} route_triangles={len(triangles.get('route', []))} route_cellules={len(road.cells)} sur_route={report['onRoad']} "
        f"gravier={sum(report['byClass']['gravier'])} terre={sum(report['byClass']['terre'])} herbe={sum(report['byClass']['herbe'])}")
    return placed, report


def make_transform(rng, p, normal, bound, to_unreal):
    """Transformation Unreal : taille, lacet aléatoire, inclinaison selon la normale (± TILT°), enfoncement de SINK de la hauteur."""
    size, height, bottom = bound
    scale = rng.uniform(SIZE_MIN, SIZE_MAX) * 100.0 / size
    # Normale inclinée de ± TILT° autour d'un axe horizontal tiré au hasard.
    helper = (1.0, 0.0, 0.0) if abs(normal[0]) < 0.9 else (0.0, 0.0, 1.0)
    e1 = unit(cross(normal, helper))
    e2 = cross(normal, e1)
    phi, tilt = rng.uniform(0, 2 * math.pi), math.radians(rng.uniform(-TILT, TILT))
    axis = tuple(math.cos(phi) * e1[k] + math.sin(phi) * e2[k] for k in range(3))
    turned = cross(axis, normal)
    z = unit(tuple(normal[k] * math.cos(tilt) + turned[k] * math.sin(tilt) for k in range(3)))
    # Direction de lacet aléatoire dans le plan perpendiculaire à z.
    f1 = unit(cross(z, helper))
    f2 = cross(z, f1)
    yaw = rng.uniform(0, 2 * math.pi)
    x = tuple(math.cos(yaw) * f1[k] + math.sin(yaw) * f2[k] for k in range(3))
    def uv(vec):
        r = to_unreal(vec)
        return unreal.Vector(r[0] / 100.0, r[1] / 100.0, r[2] / 100.0)   # direction : l'échelle de to_unreal s'annule
    rotation = unreal.MathLibrary.make_rot_from_zx(uv(z), uv(x))
    lift = -bottom * scale - SINK * height * scale   # le dessous du maillage à SINK de sa hauteur sous la surface
    q = to_unreal(p)
    zu = uv(z)
    location = unreal.Vector(q[0] + zu.x * lift, q[1] + zu.y * lift, q[2] + zu.z * lift)
    return unreal.Transform(location, rotation, unreal.Vector(scale, scale, scale))


def place(actors, placed, report):
    """Acteur RgScatter de la carte courante : un composant par palier et par modèle ; complète le rapport (instances posées)."""
    if not placed:
        return report
    actor = actors.spawn_actor_from_class(unreal.RacingTracksideScatter, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgScatter")
    counts = [0] * TIERS
    for index, (tier, mesh, transforms) in enumerate(placed):
        counts[tier - 1] += actor.add_tier(f"Scatter_T{tier}_{index}", mesh, transforms, tier)
    report["placed"] = counts
    log(f"posees={counts} composants={len(placed)}")
    return report
