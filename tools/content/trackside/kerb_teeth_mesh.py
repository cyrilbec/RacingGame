"""Générateur des vibreurs visibles (contrat-glb.md, « Vibreurs ajoutés ») : grille régulière en (s, d) de chaque bande de kerbs.json,
posée à 1 mm au-dessus des triangles d'origine, plus joint creusé entre blocs. Les triangles d'origine couverts sont retirés."""
import json
import math
import os
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import build_kerbs as bk  # noqa: E402
import kerb_profile as kp  # noqa: E402
from glb_geometry import SurfaceIndex  # noqa: E402

LIFT = 0.001          # 1 mm au-dessus de l'original
MAX_STEP_D = 0.10     # pas latéral maximal
U_PER_METER = 1.0 / 4.48
SAMPLES_PER_PITCH = 12
SAMPLE_TOLERANCE = 0.06  # lancer hors triangle : plan prolongé jusqu'à 6 cm
FILL_DISTANCE = 0.12  # sommet sans triangle : hauteur du plus proche sommet valide de la rangée jusqu'à 12 cm
COVER_TOLERANCE = 0.02  # un sommet d'origine à moins de 2 cm hors de la grille compte comme couvert


def sample_positions(length, pitch):
    """Abscisses de la grille : pas pitch/12, plus 4 points par joint (trapèze de 1 cm tous les 1,2 m)."""
    count = max(1, math.ceil(length / (pitch / SAMPLES_PER_PITCH)))
    base = np.linspace(0.0, length, count + 1)
    half = kp.JOINT_WIDTH / 2.0
    joints = np.arange(1, int(length / kp.JOINT_PITCH) + 1) * kp.JOINT_PITCH
    joints = joints[joints + half < length]
    extra = np.concatenate([joints + o for o in (-half, -half / 2, half / 2, half)]) if len(joints) else np.empty(0)
    keep = np.ones(len(base), dtype=bool)
    for j in joints:
        keep &= np.abs(base - j) > half * 1.5  # pas de sommet qui écrase le trapèze
    out = np.unique(np.round(np.concatenate([base[keep], extra, [0.0, length]]), 6))
    return out


def polyline(points):
    pts = np.asarray(points, dtype=np.float64)
    seg = np.diff(pts, axis=0)
    seg_len = np.linalg.norm(seg, axis=1)
    cum = np.concatenate([[0.0], np.cumsum(seg_len)])
    tangent = seg / seg_len[:, None]
    return pts, cum, tangent


def point_on(pts, cum, tangent, s, d):
    i = np.clip(np.searchsorted(cum, s, side="right") - 1, 0, len(tangent) - 1)
    t = tangent[i]
    base = pts[i] + t * (s - cum[i])[:, None]
    normal = np.stack([-t[:, 1], t[:, 0]], axis=1)
    return base + normal * d[:, None]


def locate(pts, cum, tangent, xy):
    """(s, d) de points XY sur la polyligne (segment le plus proche) ; s non borné aux bouts."""
    a = pts[:-1][None, :, :]
    t = tangent[None, :, :]
    rel = xy[:, None, :] - a
    along = (rel * t).sum(axis=2)
    seg_len = np.diff(cum)[None, :]
    clamped = np.clip(along, 0.0, seg_len)
    foot = a + t * clamped[:, :, None]
    dist = np.linalg.norm(xy[:, None, :] - foot, axis=2)
    best = dist.argmin(axis=1)
    rows = np.arange(len(xy))
    s = cum[best] + along[rows, best]  # non borné : dépassement des bouts visible par l'appelant
    tb = tangent[best]
    lateral = -(xy - pts[best])[:, 0] * tb[:, 1] + (xy - pts[best])[:, 1] * tb[:, 0]
    return s, lateral


class TeethSurface:
    """Triangles de dents d'origine du lot : hauteur et u par lancer vertical."""

    def __init__(self, tris, uv):
        self.tris, self.uv = tris, uv
        self.index = SurfaceIndex(tris)

    def _nearby(self, point):
        cell = self.index.cell
        x, y = np.floor(point / cell).astype(int)
        found = [self.index.cells.get((x + dx, y + dy)) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
        found = [f for f in found if f is not None]
        return np.unique(np.concatenate(found)) if found else np.empty(0, dtype=int)

    def _edge_distance(self, ids, point):
        """Distance 2D du point au triangle (0 s'il est dedans)."""
        idx = self.index
        a = idx.a[ids, :2]
        b = a + idx.u[ids, :2]
        c = a + idx.v[ids, :2]
        best = np.full(len(ids), np.inf)
        for p0, p1 in ((a, b), (b, c), (c, a)):
            edge = p1 - p0
            t = np.clip(((point - p0) * edge).sum(axis=1) / np.maximum((edge * edge).sum(axis=1), 1e-18), 0.0, 1.0)
            best = np.minimum(best, np.linalg.norm(point - (p0 + edge * t[:, None]), axis=1))
        return best

    def sample(self, xy):
        """(z, u) par lancer vertical ; un point à moins de SAMPLE_TOLERANCE d'un triangle prolonge son plan (bords de grille)."""
        idx = self.index
        z = np.full(len(xy), np.nan)
        u = np.full(len(xy), np.nan)
        for k, point in enumerate(xy):
            ids, heights = idx.hits(point)
            if len(ids):
                tid = ids[int(np.argmax(heights))]
            else:
                near = self._nearby(point)
                if not len(near):
                    continue
                dist = self._edge_distance(near, point)
                if dist.min() > SAMPLE_TOLERANCE:
                    continue
                tid = near[int(np.argmin(dist))]
            dx, dy = point - idx.a[tid, :2]
            uu, vv, den = idx.u[tid], idx.v[tid], idx.den[tid]
            wb = (dx * vv[1] - dy * vv[0]) / den
            wc = (uu[0] * dy - uu[1] * dx) / den
            z[k] = idx.a[tid, 2] + wb * uu[2] + wc * vv[2]
            tex = self.uv[tid]
            u[k] = tex[0, 0] + wb * (tex[1, 0] - tex[0, 0]) + wc * (tex[2, 0] - tex[0, 0])
        return z, u


def kerb_materials(lot):
    """Noms de matériaux de vibreur du lot (`kerbs.material` : chaîne ou liste)."""
    material = lot["kerbs"]["material"]
    return [material] if isinstance(material, str) else list(material)


def collect_teeth(original, frames, lot):
    """Triangles de dents d'origine : ISO, UV et provenance (mesh, primitive, ligne)."""
    gltf, glb = original.gltf, original.glb
    materials = kerb_materials(lot)
    pattern = re.compile(lot["kerbs"]["nodes"]) if "nodes" in lot["kerbs"] else None  # facultatif : noms de nœuds retenus
    named = {}
    for node in gltf.get("nodes", []):
        if "mesh" in node:
            named.setdefault(node["mesh"], []).append(node.get("name", ""))
    worlds = bru.mesh_world_matrices(gltf)
    tris_all, uv_all, origin = [], [], []
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        matrices = worlds.get(mesh_index, [])
        if pattern and not any(pattern.search(name) for name in named.get(mesh_index, [])):
            continue
        for prim_index, prim in enumerate(mesh["primitives"]):
            if "material" not in prim or gltf["materials"][prim["material"]].get("name") not in materials:
                continue
            if len(matrices) != 1 or prim.get("mode", 4) != 4 or "TEXCOORD_0" not in prim["attributes"]:
                continue
            attrs = prim["attributes"]
            world = frames.glb_to_iso @ matrices[0]
            pos = bru.to_float(bru.read_accessor(glb, attrs["POSITION"]), gltf["accessors"][attrs["POSITION"]])
            iso = pos @ world[:3, :3].T + world[:3, 3]
            tex = bru.to_float(bru.read_accessor(glb, attrs["TEXCOORD_0"]), gltf["accessors"][attrs["TEXCOORD_0"]])
            n = len(iso)
            ids = bru.read_accessor(glb, prim["indices"])[:, 0].astype(np.int64) if "indices" in prim else np.arange(n)
            faces = ids.reshape(-1, 3)
            tris, uv = iso[faces], tex[faces]
            if len(tris) == 0:
                continue
            mask = bk.tooth_mask(tris, uv, frames, lot, gltf["materials"][prim["material"]].get("name"))
            rows = np.nonzero(mask)[0]
            if not len(rows):
                continue
            tris_all.append(tris[rows])
            uv_all.append(uv[rows])
            origin += [(mesh_index, prim_index, int(r)) for r in rows]
    if not tris_all:
        return np.empty((0, 3, 3)), np.empty((0, 3, 2)), []
    return np.concatenate(tris_all), np.concatenate(uv_all), origin


def fill_rows(z, d_values):
    """Sommets sans triangle dessous mais à moins de FILL_DISTANCE d'un sommet valide de la même rangée : hauteur du plus proche."""
    out = z.copy()
    for row in range(z.shape[0]):
        ok = ~np.isnan(z[row])
        if not ok.any() or ok.all():
            continue
        known = np.nonzero(ok)[0]
        for col in np.nonzero(~ok)[0]:
            nearest = known[np.argmin(np.abs(d_values[known] - d_values[col]))]
            if abs(d_values[nearest] - d_values[col]) <= FILL_DISTANCE:
                out[row, col] = z[row, nearest]
    return out


def robust_line(ss, u):
    """u linéaire en s malgré les sauts d'îlots d'UV : pente médiane des pas en s, origine médiane."""
    du = np.diff(u, axis=0) / np.diff(ss, axis=0)
    du = du[np.isfinite(du) & (np.abs(du) < 1.0)]  # plus d'une tuile par mètre : saut d'îlot
    slope = float(np.median(du)) if len(du) else 0.0
    return slope, float(np.nanmedian(u - slope * ss))


def build_strip(strip, surface, log, islands=False):
    """Grille d'une bande : sommets ISO (ns, nd, 3), u, validité des cellules, abscisses et décalages."""
    pts, cum, tangent = polyline(strip["points"])
    length = float(cum[-1])
    half = float(strip["halfWidthMeters"])
    pitch, height, phase = strip["pitchMeters"], strip["heightMeters"], strip["phaseMeters"]
    s_values = sample_positions(length, pitch)
    nd = max(1, math.ceil(2 * half / MAX_STEP_D))
    d_values = np.linspace(-half, half, nd + 1)
    ss, dd = np.meshgrid(s_values, d_values, indexing="ij")
    xy = point_on(pts, cum, tangent, ss.ravel(), dd.ravel())
    z0, u0 = surface.sample(xy)
    z0 = fill_rows(z0.reshape(ss.shape), d_values).ravel()
    teeth = np.array([kp.visual_height(s, pitch, height, phase) * kp.end_taper(s, length, pitch) for s in s_values])
    joints = np.array([kp.joint_depth(s) for s in s_values])
    blend = np.array([kp.lateral_blend(d, half) for d in d_values])
    z = z0.reshape(ss.shape) + LIFT + (teeth[:, None] - joints[:, None]) * blend[None, :]
    valid = ~np.isnan(z)
    u = u0.reshape(ss.shape)
    known = np.isfinite(u)
    if known.any() and islands:  # lot à axe propre : UV d'origine découpées en îlots
        u = np.polyval(robust_line(ss, u), ss)
    elif known.any():  # u linéaire en s (le sens dépend de la bande) : ajustement sur les lancers réussis
        coefficients = np.polyfit(ss[known], u[known], 1)
        residual = float(np.abs(np.polyval(coefficients, ss[known]) - u[known]).max())
        if residual > 0.05:
            log("AVERTISSEMENT bande %s : u s'écarte de %.3f d'une droite en s" % (strip.get("id"), residual))
        u = np.polyval(coefficients, ss)
    return {"xy": xy.reshape(ss.shape + (2,)), "z": z, "u": u, "valid": valid, "s": s_values, "d": d_values,
            "pts": pts, "cum": cum, "tangent": tangent, "half": half, "length": length}


def grid_mesh(grid):
    """Positions ISO, normales ISO, u, triangles (indices dans la liste compacte) des cellules dont les quatre sommets sont valides."""
    z, valid = grid["z"], grid["valid"]
    ns, nd = z.shape
    cell = valid[:-1, :-1] & valid[1:, :-1] & valid[:-1, 1:] & valid[1:, 1:]
    filled = np.where(valid, z, np.nanmean(z[valid]))
    position = np.concatenate([grid["xy"], filled[:, :, None]], axis=2)
    d_s = np.gradient(position, axis=0)
    d_d = np.gradient(position, axis=1)
    normal = np.cross(d_s, d_d)
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-12)
    index = -np.ones((ns, nd), dtype=np.int64)
    used = np.zeros((ns, nd), dtype=bool)
    ci, cj = np.nonzero(cell)
    for di, dj in ((0, 0), (1, 0), (0, 1), (1, 1)):
        used[ci + di, cj + dj] = True
    index[used] = np.arange(used.sum())
    a, b, c, e = index[ci, cj], index[ci + 1, cj], index[ci, cj + 1], index[ci + 1, cj + 1]
    # (s, d) : a=(i,j) b=(i+1,j) c=(i,j+1) e=(i+1,j+1) ; normale vers le haut = s × d, sens trigonométrique vu d'en haut
    triangles = np.concatenate([np.stack([a, b, e], axis=1), np.stack([a, e, c], axis=1)])
    return position[used], normal[used], grid["u"][used], triangles, cell


def covered(grid, cell, xy):
    """Vrai pour les points XY dont la projection tombe dans une cellule émise de la grille."""
    s, d = locate(grid["pts"], grid["cum"], grid["tangent"], xy)
    ok = (s >= -COVER_TOLERANCE) & (s <= grid["length"] + COVER_TOLERANCE) & (np.abs(d) <= grid["half"] + COVER_TOLERANCE)
    i = np.clip(np.searchsorted(grid["s"], s, side="right") - 1, 0, len(grid["s"]) - 2)
    j = np.clip(np.searchsorted(grid["d"], d, side="right") - 1, 0, len(grid["d"]) - 2)
    return ok & cell[i, j]


def generate_factory(stage_dir, lot, frames, log=print):
    """Retourne le générateur `generate(original, edits)` des vibreurs du lot (None si kerbs.json est absent)."""
    if "kerbs" not in lot:
        return None
    kerbs_path = os.path.join(stage_dir, "kerbs.json")
    if not os.path.isfile(kerbs_path):
        return None
    with open(kerbs_path, encoding="utf-8") as handle:
        strips = json.load(handle)["strips"]

    def generate(original, edits):
        tris, uv, origin = collect_teeth(original, frames, lot)
        if not len(tris) or not strips:
            log("vibreurs : aucun triangle de dents dans le lot")
            return
        surface = TeethSurface(tris, uv)
        grids, meshes = [], []
        for strip in strips:
            grid = build_strip(strip, surface, log, islands=lot["kerbs"].get("axis") == "component")
            grids.append(grid)
        # Porteur : maillage qui contient le plus de triangles de dents ; sa matrice monde passe de ISO au repère local.
        counts = {}
        for mesh_index, _, _ in origin:
            counts[mesh_index] = counts.get(mesh_index, 0) + 1
        carrier = max(counts, key=counts.get)
        worlds = bru.mesh_world_matrices(original.gltf)[carrier]
        if len(worlds) != 1:
            raise ValueError("maillage porteur référencé par %d nœuds" % len(worlds))
        world = worlds[0]
        if np.linalg.det(world[:3, :3]) <= 0:
            raise ValueError("matrice du maillage porteur de déterminant négatif")
        to_local = np.linalg.inv(world) @ np.linalg.inv(frames.glb_to_iso)
        linear = to_local[:3, :3]
        normal_matrix = np.linalg.inv(linear).T
        material = next(p["material"] for p in original.gltf["meshes"][carrier]["primitives"]
                        if "material" in p and original.gltf["materials"][p["material"]].get("name") in kerb_materials(lot))
        positions, normals, uvs, indices = [], [], [], []
        offset = 0
        covered_rows = np.zeros(len(tris), dtype=bool)
        for grid in grids:
            pos, nor, u, tri, cell = grid_mesh(grid)
            if not len(tri):
                continue
            positions.append(pos @ linear.T + to_local[:3, 3])
            nl = nor @ normal_matrix.T
            normals.append(nl / np.linalg.norm(nl, axis=1, keepdims=True))
            uvs.append(np.stack([u, np.full(len(u), lot["kerbs"]["plainV"])], axis=1))
            indices.append(tri + offset)
            offset += len(pos)
            probe = np.concatenate([tris[:, 0, :2], tris[:, 1, :2], tris[:, 2, :2], tris.mean(axis=1)[:, :2]])
            inside = covered(grid, cell, probe).reshape(4, len(tris))
            covered_rows |= inside.all(axis=0)
        if not positions:
            log("vibreurs : aucune cellule posée")
            return
        edits.add_primitive(carrier, material, np.concatenate(positions), np.concatenate(normals),
                            np.concatenate(uvs), np.concatenate(indices).reshape(-1))
        removed = {}
        for row in np.nonzero(covered_rows)[0]:
            mesh_index, prim_index, tri_row = origin[row]
            removed.setdefault((mesh_index, prim_index), []).append(tri_row)
        for (mesh_index, prim_index), rows in removed.items():
            edits.remove_triangles(mesh_index, prim_index, rows)
        log("vibreurs : %d bandes, %d triangles ajoutés, %d d'origine retirés sur %d" %
            (len(grids), sum(len(i) for i in indices), int(covered_rows.sum()), len(tris)))

    return generate
