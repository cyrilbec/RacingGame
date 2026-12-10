"""Build a versioned trackside physics sidecar from geometry and persistent author decisions."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
import math
from pathlib import Path
import re
import sys

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from pilot_inventory import array, asset_bounds, detect, label_components, placement_row, read, signature, vec

UP = np.array([0., 0., 1.])


def require(condition, message):
    if not condition:
        raise ValueError(message)


def ranges(ids):
    """Zero-based contiguous runs of source triangles or placement indices, [first, count]."""
    out = []
    for value in sorted(map(int, ids)):
        if out and value == sum(out[-1]):
            out[-1][1] += 1
        else:
            out.append([value, 1])
    return out


def part_ref(info, triangles, mode):
    src = info["source"]
    return {"file": src["file"], "node": src["node"], "nodeName": src["nodeName"], "mesh": src["mesh"],
            "primitive": src["primitive"], "material": src["material"], "triangles": ranges(triangles), "mode": mode}


def placement_visual(rows):
    file = rows[0]["source"]["file"]
    require(all(row["source"]["file"] == file for row in rows), "sources de placement incompatibles")
    return {"file": file, "indices": ranges([row["source"]["index"] for row in rows]), "mode": "replace"}


def shape(center, forward, half):
    return {"positionMeters": vec(center), "forward": vec(forward), "up": vec(UP), "halfSizeMeters": vec(half)}


def panel(directory, row, boxes):
    start = array(row["positionMeters"])
    yaw = math.radians(row["yawDegGodot"])
    normal = np.array([-math.cos(yaw), -math.sin(yaw), 0])
    left = np.cross(UP, normal)
    lo, hi = asset_bounds(directory, row["source"]["asset"])
    lo *= row["scale"]
    hi *= row["scale"]
    middle = (lo + hi) / 2
    center = start + middle[2] * normal + middle[0] * left + middle[1] * UP
    half = ((hi - lo) / 2)[[2, 0, 1]]
    require(not row["obstacles"] and not row["glb"] and not boxes.blocked(center),
            "panneau masqué, collision ou double rendu à résoudre")
    return shape(center, normal, half), [placement_visual([row])], [], []


def cone(rule, entry, boxes):
    info, coords, faces = entry
    _, weld = np.unique(np.rint(coords / .002).astype(np.int64), axis=0, return_inverse=True)
    labels = label_components(faces, weld.reshape(-1))
    anchor = array(rule["anchorMeters"])
    selected = []
    for label in np.unique(labels):
        triangles = np.flatnonzero(labels == label)
        points = coords[np.unique(faces[triangles])]
        lo, hi = points.min(0), points.max(0)
        center = (lo + hi) / 2
        if np.linalg.norm(center - anchor) < .02:
            selected.append((triangles, center, (hi - lo) / 2))
    require(len(selected) == 1, "composante du plot absente ou ambiguë à 2 cm")
    triangles, center, half = selected[0]
    require(not boxes.nearby(center, np.linalg.norm(half)) and not boxes.blocked(center), "plot derrière une collision")
    return shape(center, [1, 0, 0], half), [part_ref(info, triangles, "replace")], [], []


def rigid(index, entries, boxes):
    n, _, thickness, length = boxes.face(index)
    witnesses = []
    center = boxes.centers[index]
    for info, v, faces in entries:
        require(info["family"] == "rigid", "famille GLB incohérente pour le témoin")
        # A visible vertical concrete patch follows the box at several longitudinal positions.
        local = (v - center) @ boxes.axes[index].T
        hit = (abs(local[:, 0]) <= thickness + .25) & (abs(local[:, 2]) <= length)
        road, _ = boxes.road_frame(center)
        hit &= abs(v[:, 2] - road[2]) < 2
        require(hit.sum() >= 3 and np.ptp(local[hit, 2]) > length and np.ptp(v[hit, 2]) > .3,
                "surface témoin insuffisante")
        witnesses.append(part_ref(info, np.flatnonzero(hit[faces].any(1)), "retain"))
    require(bool(witnesses), "témoin visuel manquant")
    return shape(center, n, [thickness, length, boxes.half[index, 1]]), witnesses, [index], []


def tire(segment, entries, boxes, placements):
    index = segment["obstacle"]
    require(segment["coversBox"], "rangée de pneus incomplète le long du solide")
    n, along, _, length = boxes.face(index)
    base = boxes.centers[index]
    rows = [placements[k] for k in segment["placements"]]
    half = array(segment["halfSizeMeters"])
    face = array(segment["positionMeters"])
    depth, stroke = 2 * half[0], segment["strokeMeters"]
    front = (face - base) @ n
    rear, bottom, top = front - depth, face[2] - half[2], face[2] + half[2]
    require(.15 < stroke < 2 and not set(boxes.blocked(face + .3 * n)) - {index},
            "course incohérente ou approche obstruée")
    visual = [placement_visual(rows)]
    for info, coords, faces in entries:
        require(info["family"] == "tireBarrier", "famille GLB incohérente pour le segment")
        offsets = coords - base
        local = np.stack((offsets @ n, offsets @ along, coords[:, 2]), axis=1)
        low, high = [rear - .12, -length, bottom - .12], [front + .12, length, top + .12]
        tri = local[faces]
        overlap = ((tri.max(1) >= low) & (tri.min(1) <= high)).all(1)
        require(overlap.any(), "aucun triangle dans l’isolat demandé")
        visual.append(part_ref(info, np.flatnonzero(overlap), "clip"))
    require(len(visual) > 1, "correspondance GLB du segment absente")
    geom = shape(face, n, [depth / 2, length, (top - bottom) / 2])
    geom.update({"strokeMeters": stroke, "backstopFaceMeters": vec(face - stroke * n),
                 "clipCenterMeters": vec(face - depth / 2 * n), "clipHalfSizeMeters": vec([depth / 2 + .12, length, (top - bottom) / 2 + .12])})
    return geom, visual, [], [index]


def materialize(directory, rule, family, source, boxes, meshes, placements, segments):
    target = rule["target"]
    witnesses = [meshes[ref] for ref in rule.get("glb", [])]
    if target in segments and family == "tireBarrier":
        geom, visual, keep, replace = tire(source, witnesses, boxes, placements)
    elif target.startswith("obstacle:") and family == "rigid":
        geom, visual, keep, replace = rigid(int(target.split(":")[1]), witnesses, boxes)
    elif target in placements and family == "mobile":
        geom, visual, keep, replace = panel(directory, source, boxes)
    elif target in meshes and family == "mobile":
        geom, visual, keep, replace = cone(rule, meshes[target], boxes)
    else:
        raise ValueError("association géométrique non prise en charge")
    return {"id": rule["id"], "family": family, "profile": rule["profile"], **geom, "visuals": visual,
            "retainObstacles": keep, "replaceObstacles": replace, "stationMeters": boxes.road_frame(array(geom["positionMeters"]))[1]}


def validate_profile(profile):
    json.dumps(profile, allow_nan=False)
    kind = profile["family"]
    require(kind in ("rigid", "mobile", "tireBarrier"), "famille inconnue")
    if kind == "rigid":
        require(profile["response"] == "existing", "réponse rigide invalide")
    elif kind == "tireBarrier":
        curve = profile["forceCurve"]
        require(len(curve) >= 2 and curve[0] == [0, 0] and curve[-1][0] == 1 and
                all(0 <= a[0] < b[0] <= 1 and 0 <= a[1] < b[1] for a, b in zip(curve, curve[1:])),
                "courbe non monotone")
        require(all(profile[k] > 0 for k in ("compressionNsPerM", "returnNsPerM", "recoverySeconds")), "dissipation invalide")
    else:
        require(profile["massKg"] > 0 and min(profile["inertiaKgM2"]) > 0 and len(profile["inertiaKgM2"]) == 3 and
                0 <= profile["restitution"] <= 1 and profile["groundFriction"] >= 0 and profile["rollingResistance"] >= 0 and
                all(profile[k] > 0 for k in ("sleepSpeedMps", "sleepAngularRadPerSec", "sleepSeconds")), "profil mobile invalide")
        if "breakForceN" in profile:
            parts = profile["pieces"]
            require(profile["breakForceN"] > 0 and profile["forceWindowSeconds"] > 0 and 1 <= len(parts) <= 8 and
                    len({p["id"] for p in parts}) == len(parts) and
                    all(p["massKg"] > 0 and len(p["halfSizeMeters"]) == 3 and min(p["halfSizeMeters"]) > 0 and
                        len(p["offsetMeters"]) == 3 for p in parts) and
                    math.isclose(sum(p["massKg"] for p in parts), profile["massKg"]), "rupture ou pièces invalides")


def apply_corrections(directory, rules, profiles, boxes, meshes, placements, segments):
    objects, issues, excluded, overrides, added = [], [], set(), {}, {}
    candidates = {**{k: row for k, (row, _, _) in meshes.items()}, **placements, **segments}
    for index, box in enumerate(boxes.records):
        candidates[f"obstacle:{index}"] = {"family": "rigid", "signature": signature(box)}
    for rule in rules:
        try:
            op, key = rule["op"], rule["target"]
            if op == "add":
                require(key not in candidates and key not in added, "identifiant candidat en double")
                raw = rule["source"]
                if raw not in candidates:
                    match = re.fullmatch(r"(dressing|trackside):(\d+)", raw)
                    require(match is not None, "source d’ajout absente")
                    name, index = match[1], int(match[2])
                    record = read(directory / (name + ".json"))["instances"][index]
                    source = placement_row(name, index, record, rule["family"], boxes)
                    # Check actual same-family GLB vertices before accepting a placement-only object.
                    pos = array(source["positionMeters"])
                    for ref, (candidate, points, _) in meshes.items():
                        if candidate["family"] == rule["family"] and np.any(((points - pos) ** 2).sum(1) <= .75 ** 2):
                            source["glb"].append(ref)
                    source["reason"] = "ajout d’auteur vérifié par la géométrie du placement"
                    placements[raw] = candidates[raw] = source
                source = candidates[raw]
                added[key] = raw
                candidates[key] = dict(source)
            elif op == "exclude":
                require(key in candidates, "candidat absent")
                excluded.add(key)
            elif op == "reclassify":
                require(key in candidates and rule["family"] in ("rigid", "tireBarrier", "mobile"), "reclassement invalide")
                overrides[key] = rule["family"]
            else:
                require(op == "link", "opération inconnue")
        except (KeyError, ValueError, TypeError, IndexError, OSError) as error:
            issues.append(f"{rule.get('target')}: {error}")
    for rule in rules:
        if rule.get("op") != "link" or rule.get("target") in excluded or added.get(rule.get("target")) in excluded:
            continue
        try:
            key = rule["target"]
            raw = added.get(key, key)
            source = candidates[raw]
            kind = overrides.get(key, source["family"])
            require(re.fullmatch(r"[a-z0-9][a-z0-9_-]*", rule["id"]) is not None, "identifiant invalide")
            require(bool(rule["reason"].strip()), "justification de liaison absente")
            profile = profiles[rule["profile"]]
            validate_profile(profile)
            require(profile["family"] == kind, "profil incompatible")
            if raw in segments:
                fingerprint = signature(boxes.records[source["obstacle"]])
            elif raw in meshes:
                fingerprint = signature(source["source"])
            else:
                fingerprint = source["signature"]
            require(rule["signature"] == fingerprint, "source modifiée")
            obj = materialize(directory, dict(rule, target=raw), kind, source, boxes, meshes, placements, segments)
            require(min(obj["halfSizeMeters"].values()) > 0, "géométrie dégénérée")
            json.dumps(obj, allow_nan=False)
            objects.append(obj)
        except (KeyError, ValueError, TypeError, IndexError, OSError) as error:
            issues.append(f"{rule.get('target')}: {error}")
    ids = Counter(o["id"] for o in objects)
    claimed = Counter(i for o in objects for i in o["replaceObstacles"] + o["retainObstacles"])
    def claims(obj):
        for visual in obj["visuals"]:
            for start, count in visual.get("indices", visual.get("triangles", [])):
                for i in range(start, start + count):
                    yield (visual["file"], visual.get("node"), visual.get("primitive"), i)
    visuals = Counter(item for o in objects for item in claims(o))
    valid = []
    for obj in objects:
        if ids[obj["id"]] > 1 or any(claimed[i] > 1 for i in obj["replaceObstacles"] + obj["retainObstacles"]) or any(
                visuals[item] > 1 for item in claims(obj)):
            issues.append(f"{obj['id']}: identité ou source revendiquée plusieurs fois")
        else:
            valid.append(obj)
    return sorted(valid, key=lambda x: x["id"]), issues


def encode(value, compact=False):
    return (json.dumps(value, ensure_ascii=False, allow_nan=False, sort_keys=True,
                       indent=None if compact else 2, separators=(",", ":") if compact else None) + "\n").encode()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stage", type=Path, required=True)
    parser.add_argument("--corrections", type=Path, required=True)
    parser.add_argument("--inventory", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    directory = args.stage
    config = read(args.corrections)
    require(config["schemaVersion"] == 1 and config["stage"] == directory.name, "version ou circuit incohérent")
    boxes, meshes, placements, segments = detect(directory)
    profiles = config["profiles"]
    active, issues = apply_corrections(directory, config["corrections"], profiles, boxes, meshes, placements, segments)
    stage = read(directory / "stage.json")
    sources = {}
    for name in (stage["visual"], stage.get("obstacles"), "trackside.json", "dressing.json"):
        if name and (directory / name).is_file():
            digest = hashlib.sha256()
            with (directory / name).open("rb") as stream:
                for block in iter(lambda: stream.read(1024 * 1024), b""):
                    digest.update(block)
            sources[name] = digest.hexdigest()
    manifest = {"schemaVersion": 1, "stage": config["stage"], "frame": "ISO8855", "sourcesSha256": sources,
                "profiles": {key: profiles[key] for key in sorted({o["profile"] for o in active})}, "objects": active}
    outputs = [args.output] + ([args.inventory] if args.inventory else [])
    require(len({p.resolve() for p in outputs}) == len(outputs) and all(
        p.suffix.lower() == ".json" and p.resolve() not in {args.corrections.resolve(), (directory / "stage.json").resolve(),
        (directory / stage["route"]).resolve(), *((directory / file).resolve() for file in sources)} for p in outputs),
        "les sorties doivent être des fichiers JSON distincts des sources")
    args.output.write_bytes(encode(manifest))
    if args.inventory:
        references = defaultdict(lambda: {"placements": [], "glb": [], "segments": []})
        for category, data in (("placements", placements), ("glb", {k: v[0] for k, v in meshes.items()}), ("segments", segments)):
            for key, row in data.items():
                for i in ([row["obstacle"]] if category == "segments" else row["obstacles"]):
                    references[i][category].append(key)
        solids = [{"family": "rigid", "source": {"file": stage["obstacles"], "index": i}, "geometry": box,
                   **references[i], "reason": "boîte physique importée, correspondances candidates à vérifier"} for i, box in enumerate(boxes.records)]
        inventory = {"glb": {k: v[0] for k, v in meshes.items()}, "placements": placements, "segments": segments,
                     "obstacles": solids, "active": [o["id"] for o in active], "issues": issues}
        args.inventory.write_bytes(encode(inventory, compact=True))
    for issue in issues:
        print("AVERT", issue)
    print(f"{len(meshes)} primitives candidates, {len(placements)} placements, {len(segments)} segments candidats, {len(active)} actifs")
    return int(bool(issues))


if __name__ == "__main__":
    sys.exit(main())
