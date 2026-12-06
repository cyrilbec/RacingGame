"""Remplacement des palmiers 3D d'un circuit par les essences de la bibliothèque (clé `palms` du lot).

Lot : "palms":{"trunks":["PalmTrunk",...],"crowns":["Tree_Palm_G_001_a.001",...],"sabalBelowM":11.0,"attachM":5.0}
Relevé sur le GLB d'origine : un palmier par composante de tronc (pieds à moins de 0,3 m confondus) ; chaque composante de couronne
va au sommet de tronc le plus proche (à moins de `attachM`) ; les autres couronnes sont groupées et posées sur le sol sous elles.
Sous `sabalBelowM` : `sabal`, sinon `washingtonia`. Les lignes ajoutées à `vegetation.json` portent `"origin":"palms"` : une relance
les remplace, les autres lignes restent d'origine. Les triangles de ces matériaux sont retirés par `glb_edit` (réversible).

python -I tools/content/trackside/replace_palms.py --stage content/stages/<id> --lot <lot> [--report <json>]
écrit `vegetation.json` seul (GLB lu, jamais modifié).
"""
import argparse
import glob
import json
import os
import random
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
sys.path.insert(0, os.path.join(HERE, "..", "assetto_corsa"))
import add_hotel_palms  # noqa: E402
import bake_road_uv as bru  # noqa: E402
import extract_card_trees as cards  # noqa: E402
import glb_edit  # noqa: E402

ORIGIN = "palms"
SEED = 61 * 1_000_003
END_SLICE_M = 0.3         # tranche des sommets qui donnent le pied et le sommet d'un tronc
SAME_FOOT_M = 0.3         # troncs superposés : un seul palmier
ORPHAN_MERGE_M = 2.5      # couronnes sans tronc : cartes regroupées à cette distance en plan
BARE_CROWN_M = 1.5        # couronne supposée au-dessus d'un tronc sans feuillage
ROAD_MARGIN_M = 0.5       # rMaxM = distance à l'axe - clearanceM - cette marge


class View(cards.Glb):
    """Le GLB à l'état d'origine (`glb_edit.OriginalGlb`) sous l'interface de lecture de `extract_card_trees`."""

    def __init__(self, original):
        self.document = original.gltf
        self.original = original.glb

    def accessor(self, index):
        data = bru.read_accessor(self.original, index)
        acc = self.document["accessors"][index]
        return bru.to_float(data, acc) if acc.get("normalized") else np.array(data)


def pieces(original, names):
    """(mesh, prim, nombre de triangles, [sommets monde de chaque composante]) des primitives de ces matériaux."""
    gltf, view = original.gltf, View(original)
    worlds = bru.mesh_world_matrices(gltf)
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        matrices = worlds.get(mesh_index, [])
        for prim_index, prim in enumerate(mesh["primitives"]):
            if "material" not in prim or prim.get("mode", 4) != 4 or gltf["materials"][prim["material"]].get("name", "") not in names:
                continue
            if len(matrices) != 1:
                raise ValueError("palmiers : maillage %d référencé par %d nœuds" % (mesh_index, len(matrices)))
            pos = view.accessor(prim["attributes"]["POSITION"]).astype(np.float64)
            pos = pos @ matrices[0][:3, :3].T + matrices[0][:3, 3]
            ids = view.accessor(prim["indices"])[:, 0].astype(np.int64) if "indices" in prim else np.arange(len(pos))
            faces = ids.reshape(-1, 3)
            yield mesh_index, prim_index, len(faces), [pos[sel] for sel, _ in cards.components(pos, faces, weld=True)]


def trunk_of(vertices):
    low, high = vertices[:, 1].min(), vertices[:, 1].max()
    foot = vertices[vertices[:, 1] <= low + END_SLICE_M].mean(axis=0)
    top = vertices[vertices[:, 1] >= high - END_SLICE_M].mean(axis=0)
    return {"foot": np.array([foot[0], low, foot[2]]), "top": np.array([top[0], high, top[2]])}


def survey(original, spec):
    """(palmiers [dict(x, y, z, heightM, crownRadiusM, orphan)], {(mesh, prim): nombre de triangles à retirer})."""
    removals, trunks, crowns = {}, [], []
    for kind, found in (("trunks", trunks), ("crowns", crowns)):
        for mesh, prim, triangles, parts in pieces(original, set(spec[kind])):
            removals[(mesh, prim)] = triangles
            found.extend(parts)
    trunks = [trunk_of(v) for v in trunks]
    unique = []
    for t in sorted(trunks, key=lambda t: (t["foot"][1] - t["top"][1], t["foot"][0], t["foot"][2])):  # le plus haut d'abord
        if not any(np.hypot(*(t["foot"] - u["foot"])[[0, 2]]) < SAME_FOOT_M for u in unique):
            unique.append(t)
    owned, orphans = [[] for _ in unique], []
    tops = np.array([t["top"] for t in unique]).reshape(-1, 3)
    for vertices in crowns:
        distance = np.linalg.norm(tops - vertices.mean(axis=0), axis=1)
        if len(distance) and distance.min() <= float(spec["attachM"]):
            owned[int(distance.argmin())].append(vertices)
        else:
            orphans.append(vertices)

    palms = []
    for trunk, parts in zip(unique, owned):
        foot = trunk["foot"]
        if parts:
            leaves = np.concatenate(parts)
            high = max(leaves[:, 1].max(), trunk["top"][1])
            radius = np.percentile(np.hypot(*(leaves - trunk["top"])[:, [0, 2]].T), 95)
        else:
            high, radius = trunk["top"][1] + BARE_CROWN_M, 0.0
        palms.append({"x": foot[0], "y": foot[1], "z": foot[2], "heightM": high - foot[1], "crownRadiusM": radius, "orphan": False})
    if orphans:
        groups = [np.concatenate([orphans[i] for i in g]) for g in cards.merge_cards([(v, None) for v in orphans], ORPHAN_MERGE_M)]
        centres = np.array([[g[:, 0].mean(), g[:, 1].min(), g[:, 2].mean()] for g in groups])
        ground = cards.ground_below(View(original), {*spec["trunks"], *spec["crowns"]}, centres)
        for group, centre, level in zip(groups, centres, ground):
            y = centre[1] if np.isnan(level) else level
            palms.append({"x": centre[0], "y": y, "z": centre[2], "heightM": group[:, 1].max() - y,
                          "crownRadiusM": np.percentile(np.hypot(*(group - centre)[:, [0, 2]].T), 95), "orphan": True})
    palms.sort(key=lambda p: (round(float(p["x"]), 2), round(float(p["z"]), 2), round(float(p["heightM"]), 2)))
    return palms, removals


def instances(palms, spec, axis, clearance):
    out = []
    distance = cards.distance_to_axis(np.array([[p["x"], p["z"]] for p in palms]).reshape(-1, 2), axis)
    for i, (palm, d) in enumerate(zip(palms, distance)):
        if d < clearance:
            continue
        rnd = random.Random(SEED + i)
        out.append({"species": "sabal" if palm["heightM"] < float(spec["sabalBelowM"]) else "washingtonia", "variant": rnd.randrange(3),
                    "x": round(float(palm["x"]), 2), "y": round(float(palm["y"]), 2), "z": round(float(palm["z"]), 2),
                    "yawDeg": round(rnd.uniform(0, 360), 1), "heightM": round(float(palm["heightM"]), 2),
                    "rMaxM": round(float(max(1.0, d - clearance - ROAD_MARGIN_M)), 2)})
    return out


def rewrite(stage_dir, added):
    """Remplace les lignes `"origin":"palms"` de vegetation.json par `added` ; les autres lignes restent à l'octet près."""
    path = os.path.join(stage_dir, "vegetation.json")
    with open(path, "rb") as handle:
        text = handle.read().decode("utf-8")
    eol = "\r\n" if "\r\n" in text else "\n"
    lines = text.split(eol)
    marker = add_hotel_palms.MARKER % ORIGIN
    first = next(i for i, l in enumerate(lines) if l.strip() == '"trees": [')
    close = next(i for i in range(len(lines) - 1, first, -1) if lines[i].strip() == "]")
    kept = [l.rstrip(",") for l in lines[first + 1:close] if marker not in l]
    body = kept + [add_hotel_palms.line(tree, ORIGIN) for tree in added]
    new = lines[:first + 1] + [l + "," for l in body[:-1]] + body[-1:] + lines[close:]
    with open(path, "wb") as handle:
        handle.write(eol.join(new).encode("utf-8"))
    return len(kept)


def replace(original, stage_dir, spec, log=print):
    """Relevé, écriture de vegetation.json ; retourne (instances, retraits, palmiers relevés, arbres conservés)."""
    palms, removals = survey(original, spec)
    with open(os.path.join(stage_dir, "route.json"), encoding="utf-8") as handle:
        axis = cards.axis_godot(json.load(handle))
    with open(os.path.join(stage_dir, "vegetation.json"), encoding="utf-8") as handle:
        clearance = float(json.load(handle)["clearanceM"])
    added = instances(palms, spec, axis, clearance)
    kept = rewrite(stage_dir, added)
    log("palmiers : %d relevés (%d sans tronc), %d instances (%s), %d arbres inchangés, %d triangles à retirer" %
        (len(palms), sum(p["orphan"] for p in palms), len(added),
         ", ".join("%s %d" % (s, sum(t["species"] == s for t in added)) for s in ("washingtonia", "sabal")), kept, sum(removals.values())))
    return added, removals, palms, kept


def generate_factory(stage_dir, lot, log=print):
    """Générateur `generate(original, edits)` : retire les palmiers d'origine, écrit leurs instances. None sans clé."""
    if not lot.get("palms"):
        return None

    def generate(original, edits):
        removals = replace(original, stage_dir, lot["palms"], log)[1]
        for (mesh, prim), triangles in sorted(removals.items()):
            edits.remove_triangles(mesh, prim, np.arange(triangles))

    return generate


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--stage", required=True)
    parser.add_argument("--lot", required=True)
    parser.add_argument("--report")
    args = parser.parse_args(argv)
    with open(args.lot, encoding="utf-8") as handle:
        spec = json.load(handle)["palms"]
    original = glb_edit.OriginalGlb(sorted(glob.glob(os.path.join(args.stage, "*.glb")))[0])
    try:
        added, removals, palms, _ = replace(original, args.stage, spec)
    finally:
        original.close()
    if args.report:
        with open(args.report, "w", encoding="utf-8", newline="\n") as handle:
            json.dump({"palms": [{k: (v if k == "orphan" else round(float(v), 3)) for k, v in p.items()} for p in palms],
                       "instances": len(added), "trianglesRemoved": int(sum(removals.values()))}, handle, indent=1)
    return 0


if __name__ == "__main__":
    sys.exit(main())
