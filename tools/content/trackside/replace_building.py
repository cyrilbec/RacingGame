"""Remplacement d'un bâtiment d'origine par un objet de la bibliothèque (contrat-hotel.md, clé `buildings` du lot).

Lot : "buildings":[{"asset":"hotel_t7","materials":["SEBRING_HOTELWALL_1",...],"station":1992,"radiusMeters":80}]
Retire les triangles de ces matériaux autour de la station (centroïde à moins de `radiusMeters` de la station et de 90 m du centre relevé),
ajoute l'instance (teinte blanche, lacet 0 : le modèle est déjà dans l'orientation du circuit) à la liste écrite dans trackside.json par
`place_objects`. Le relevé `buildings/<asset>.footprint.json` donne le centre (`centerXZ`) et le niveau de pose (`placeY`, sinon `groundY`).
Réversible : seul `glb_edit` modifie le GLB. Sans la clé : bâtiment d'origine.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import survey_building  # noqa: E402

CENTRE_RADIUS = 90.0      # le second groupe de mêmes matériaux (autre station) reste d'origine
PREFILTER = 200.0         # lecture de la station seulement pour les triangles proches du centre
COUNT_TOLERANCE = 0.02    # écart admis entre les triangles retirés et ceux du relevé


def building_instance(footprint, asset):
    """Instance de l'objet posé sur l'emprise relevée."""
    centre = footprint["centerXZ"]
    return {"asset": asset, "x": centre[0], "y": float(footprint.get("placeY", footprint["groundY"])), "z": centre[1],
            "yawDeg": 0.0, "scale": [1.0, 1.0, 1.0], "tint": [1.0, 1.0, 1.0]}


def removed_rows(original, frames, footprint, spec):
    """{(mesh, prim): lignes de triangles} des matériaux du bâtiment autour de sa station."""
    gltf, glb = original.gltf, original.glb
    worlds = bru.mesh_world_matrices(gltf)
    a = frames.glb_to_iso
    names = set(spec["materials"])
    centre = np.asarray(footprint["centerXZ"], dtype=np.float64)
    found = {}
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        matrices = worlds.get(mesh_index, [])
        if len(matrices) != 1:
            continue
        for prim_index, prim in enumerate(mesh["primitives"]):
            if "material" not in prim or prim.get("mode", 4) != 4 or gltf["materials"][prim["material"]].get("name", "") not in names:
                continue
            position = prim["attributes"]["POSITION"]
            pos = bru.to_float(bru.read_accessor(glb, position), gltf["accessors"][position])
            world = pos @ matrices[0][:3, :3].T + matrices[0][:3, 3]
            ids = bru.read_accessor(glb, prim["indices"])[:, 0].astype(np.int64) if "indices" in prim else np.arange(len(pos))
            centroids = world[ids.reshape(-1, 3)].mean(axis=1)
            distance = np.linalg.norm(centroids[:, [0, 2]] - centre, axis=1)
            rows = np.nonzero(distance < PREFILTER)[0]
            if not len(rows):
                continue
            station, _, dist = survey_building.project(centroids[rows] @ a[:3, :3].T + a[:3, 3], frames)
            keep = (np.abs(station - spec["station"]) < spec["radiusMeters"]) & (dist < spec["radiusMeters"] + 60) & (distance[rows] < CENTRE_RADIUS)
            if keep.any():
                found[(mesh_index, prim_index)] = rows[keep]
    return found


def generate_factory(lot, frames, buildings_dir, log=print):
    """Générateur `generate(original, edits)` : retire le bâtiment d'origine, ajoute l'instance dans `edits.extra_instances`. None sans clé."""
    if not lot.get("buildings"):
        return None

    def generate(original, edits):
        instances = []
        for spec in lot["buildings"]:
            with open(os.path.join(buildings_dir, spec["asset"] + ".footprint.json"), encoding="utf-8") as handle:
                footprint = json.load(handle)
            rows = removed_rows(original, frames, footprint, spec)
            total = sum(len(r) for r in rows.values())
            if abs(total - footprint["triangles"]) > COUNT_TOLERANCE * footprint["triangles"]:
                raise ValueError("bâtiment %s : %d triangles retirés, le relevé en compte %d" % (spec["asset"], total, footprint["triangles"]))
            for (mesh, prim), part in sorted(rows.items()):
                edits.remove_triangles(mesh, prim, part)
            instances.append(building_instance(footprint, spec["asset"]))
            log("bâtiment %s : %d triangles retirés (relevé %d), posé à (%.2f, %.2f, %.2f)" %
                (spec["asset"], total, footprint["triangles"], instances[-1]["x"], instances[-1]["y"], instances[-1]["z"]))
        edits.extra_instances = getattr(edits, "extra_instances", []) + instances

    return generate
