"""Inventaire par matériau du GLB d'un circuit : images, maillages, composantes, boîte, station et distance à l'axe.

python -I tools/content/trackside/inventory_glb.py --stage content/stages/<id> --output <inventaire.tsv>
Lecture seule : le GLB est relu dans son état d'origine (roadUvBake et trackside annulés en mémoire). Colonnes : COLUMNS.
"""
import argparse
import io
import json
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import glb_edit  # noqa: E402
from place_objects import label_components  # noqa: E402

COLUMNS = ("index", "materiau", "alpha_mode", "images", "tailles", "blanc", "alpha",
           "maillages", "noeuds", "triangles", "composantes",
           "long_med", "larg_med", "haut_med", "long_p10_p90", "larg_p10_p90", "haut_p10_p90",
           "xmin", "ymin", "zmin", "xmax", "ymax", "zmax",
           "station_min", "station_med", "station_max", "dist_min", "dist_med", "dist_max")
WELD = 0.002  # m
SAMPLES = 2000  # triangles au plus par matériau pour la station et la distance
NODES = 3


def image_stats(glb, index, cache):
    """(nom, "LxH", part de pixels blancs, part de pixels non opaques ou "-")."""
    if index not in cache:
        image = glb.gltf["images"][index]
        name = os.path.splitext(image.get("name") or image.get("uri") or "image%d" % index)[0]
        if "bufferView" in image:
            view = glb.gltf["bufferViews"][image["bufferView"]]
            start = glb.bin_start + view.get("byteOffset", 0)
            source = io.BytesIO(glb.map[start:start + view["byteLength"]])
        else:
            source = os.path.join(os.path.dirname(glb.path), image["uri"])
        with Image.open(source) as handle:
            has_alpha = "A" in handle.getbands() or "transparency" in handle.info
            pixels = np.asarray(handle.convert("RGBA"))
        white = float((pixels[..., :3] >= 250).all(axis=-1).mean())
        alpha = "%.3f" % float((pixels[..., 3] < 250).mean()) if has_alpha else "-"
        cache[index] = (name, "%dx%d" % (pixels.shape[1], pixels.shape[0]), "%.3f" % white, alpha)
    return cache[index]


def material_images(gltf, material):
    """Index des images des textures citées par le matériau, couleur de base en tête."""
    found = []

    def walk(value, key=""):
        if isinstance(value, dict):
            if key.endswith("Texture") and "index" in value:
                source = gltf["textures"][value["index"]].get("source")
                if source is not None and source not in found:
                    found.append(source)
            for child_key, child in value.items():
                walk(child, child_key)

    walk(material)
    return found


def component_sizes(verts, faces):
    """(longueur, largeur, hauteur) de chaque composante soudée ; longueur et largeur selon l'axe principal en plan."""
    _, weld = np.unique(np.round(verts / WELD).astype(np.int64), axis=0, return_inverse=True)
    weld = weld.reshape(-1)
    _, face_label = np.unique(label_components(faces, weld), return_inverse=True)
    count = int(face_label.max()) + 1
    # Couples (composante, sommet soudé) uniques.
    size = int(weld.max()) + 1
    pairs = np.unique(np.repeat(face_label.reshape(-1), 3).astype(np.int64) * size + weld[faces].reshape(-1))
    label, vertex = pairs // size, pairs % size
    points = np.empty((size, 3))
    points[weld] = verts
    p = points[vertex]
    number = np.bincount(label, minlength=count)
    mean = np.stack([np.bincount(label, p[:, k], count) / number for k in range(3)], axis=1)
    c = p - mean[label]
    xx, zz, xz = (np.bincount(label, v, count) for v in (c[:, 0] ** 2, c[:, 2] ** 2, c[:, 0] * c[:, 2]))
    angle = 0.5 * np.arctan2(2 * xz, xx - zz)
    cos, sin = np.cos(angle)[label], np.sin(angle)[label]
    local = np.stack([c[:, 0] * cos + c[:, 2] * sin, -c[:, 0] * sin + c[:, 2] * cos, c[:, 1]], axis=1)
    starts = np.concatenate(([0], np.cumsum(number)[:-1]))  # `pairs` trié : composantes contiguës
    extent = np.maximum.reduceat(local, starts) - np.minimum.reduceat(local, starts)
    horizontal = np.sort(extent[:, :2], axis=1)[:, ::-1]
    return np.column_stack([horizontal, extent[:, 2]])


class Axis:
    """Axe de route.json (repère physique) : station et distance horizontale du point le plus proche, sans limite de portée."""

    def __init__(self, route):
        frames = route["frames"]
        self.station = np.array([f["station"] for f in frames], dtype=np.float64)
        xy = np.array([(f["center"]["x"], f["center"]["y"]) for f in frames], dtype=np.float64)
        self.a, self.d = xy[:-1], np.diff(xy, axis=0)
        self.length2 = np.maximum((self.d ** 2).sum(axis=1), 1e-12)

    def project(self, glb_points, chunk=2000):
        iso = np.column_stack([-glb_points[:, 2], -glb_points[:, 0]])
        station, dist = np.empty(len(iso)), np.empty(len(iso))
        for start in range(0, len(iso), chunk):
            p = iso[start:start + chunk, None, :] - self.a[None]
            t = np.clip((p * self.d).sum(axis=2) / self.length2, 0.0, 1.0)
            d2 = ((p - self.d * t[..., None]) ** 2).sum(axis=2)
            best = d2.argmin(axis=1)
            rows = np.arange(len(best))
            station[start:start + chunk] = self.station[best] + (self.station[best + 1] - self.station[best]) * t[rows, best]
            dist[start:start + chunk] = np.sqrt(d2[rows, best])
        return station, dist


def collect(glb):
    """{matériau (ou -1): liste de (maillage, nom du nœud, sommets monde, faces)}."""
    gltf = glb.gltf
    worlds = bru.mesh_world_matrices(gltf)
    names = {}
    for node in gltf["nodes"]:
        if "mesh" in node:
            names.setdefault(node["mesh"], node.get("name") or "@%d" % node["mesh"])
    parts = {}
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        for primitive in mesh["primitives"]:
            if primitive.get("mode", 4) != 4:
                continue
            accessor = primitive["attributes"]["POSITION"]
            pos = bru.to_float(bru.read_accessor(glb, accessor), gltf["accessors"][accessor])
            ids = (bru.read_accessor(glb, primitive["indices"])[:, 0].astype(np.int64)
                   if "indices" in primitive else np.arange(len(pos)))
            if not len(ids):
                continue
            used, faces = np.unique(ids, return_inverse=True)
            faces = faces.reshape(-1, 3)
            for matrix in worlds.get(mesh_index, []):
                world = pos[used] @ matrix[:3, :3].T + matrix[:3, 3]
                parts.setdefault(primitive.get("material", -1), []).append((mesh_index, names.get(mesh_index, "?"), world, faces))
    return parts


def row(index, material, images, parts, axis):
    verts = np.concatenate([p[2] for p in parts])
    offsets = np.cumsum([0] + [len(p[2]) for p in parts[:-1]])
    faces = np.concatenate([p[3] + o for p, o in zip(parts, offsets)])
    sizes = component_sizes(verts, faces)
    picks = np.unique(np.linspace(0, len(faces) - 1, min(len(faces), SAMPLES)).astype(int))
    station, dist = axis.project(verts[faces[picks]].mean(axis=1))
    meshes = sorted({p[0] for p in parts})
    nodes = list(dict.fromkeys(p[1] for p in parts))
    median = np.median(sizes, axis=0)
    low, high = np.percentile(sizes, (10, 90), axis=0)
    column = lambda k: "|".join(i[k] for i in images) or "-"  # noqa: E731
    values = [str(index), material.get("name") or "(sans nom)", material.get("alphaMode", "OPAQUE"),
              column(0), column(1), column(2), column(3),
              str(len(meshes)), "|".join(nodes[:NODES]), str(len(faces)), str(len(sizes))]
    values += ["%.2f" % v for v in median]
    values += ["%.2f|%.2f" % (low[k], high[k]) for k in range(3)]
    values += ["%.2f" % v for v in (*verts.min(axis=0), *verts.max(axis=0))]
    values += ["%.0f" % v for v in (station.min(), np.median(station), station.max())]
    values += ["%.1f" % v for v in (dist.min(), np.median(dist), dist.max())]
    return [v.replace("\t", " ").replace("\n", " ") for v in values]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--stage", required=True, help="dossier du circuit (stage.json, route.json, GLB)")
    parser.add_argument("--output", required=True, help="fichier TSV à écrire (hors git)")
    args = parser.parse_args()
    with open(os.path.join(args.stage, "stage.json"), encoding="utf-8-sig") as handle:
        stage = json.load(handle)
    with open(os.path.join(args.stage, stage["route"]), encoding="utf-8-sig") as handle:
        axis = Axis(json.load(handle))
    original = glb_edit.OriginalGlb(os.path.join(args.stage, stage["visual"]))
    try:
        glb, gltf = original.glb, original.gltf
        parts = collect(glb)
        cache, lines = {}, []
        for index in sorted(parts):
            material = gltf["materials"][index] if index >= 0 else {"name": "(sans matériau)"}
            images = [image_stats(glb, i, cache) for i in material_images(gltf, material)]
            lines.append(row(index, material, images, parts[index], axis))
        unused = len(gltf["materials"]) - sum(1 for i in parts if i >= 0)
    finally:
        original.close()
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    with open(args.output, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join("\t".join(values) for values in [list(COLUMNS)] + lines) + "\n")
    print("inventaire : %d matériaux (%d sans géométrie, omis), %d images, %d triangles -> %s"
          % (len(lines), unused, len(cache), sum(int(v[COLUMNS.index("triangles")]) for v in lines), args.output))


if __name__ == "__main__":
    main()
