"""Convertit les materials_look.json de la version 1 vers le vocabulaire générique (version 2).

Usage : python -I tools/content/migrate_materials_look.py [fichier ...]
Sans argument : tous les content/stages/*/materials_look.json. Un fichier déjà en version 2 n'est pas réécrit.
"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
KEPT = ("hiddenNodes", "road", "families", "look", "multilayer", "underpasses")
CONVERTED = ("version", "opaque", "fullDetail", "walls", "streaks", "slabs", "soil", "roadLook", "familiesMinQuality", "grass",
             "vegetation", "water", "flagNodes", "fountainJets", "lights", "underpassCasters")


def take(source, keys, where):
    """Copie des clés connues présentes ; une clé inconnue arrête la conversion plutôt que d'être perdue."""
    unknown = sorted(set(source) - set(keys))
    if unknown:
        raise ValueError(f"{where} : clé(s) non convertie(s) {', '.join(unknown)}")
    return {k: source[k] for k in keys if k in source}


def convert(old):
    take(old, KEPT + CONVERTED, "racine")
    new = {"version": 2}
    new.update({k: old[k] for k in old if k in KEPT})
    grass = take(old.get("grass", {}), ("style", "tint", "maxLuma", "backlight", "matte", "names"), "grass")
    walls = take(old.get("walls", {}), ("match", "posters", "albedoMax", "jointSpacing", "top", "wear"), "walls")
    soil = take(old.get("soil", {}), ("match", "overrides"), "soil")
    streaks = take(old.get("streaks", {}), ("match", "strength"), "streaks")
    slabs = take(old.get("slabs", {}), ("tint", "cells"), "slabs")
    vegetation = take(old.get("vegetation", {}), ("alphaFloor", "haut"), "vegetation")

    materials = []
    if old.get("opaque"):
        materials.append({"match": old["opaque"], "alphaMode": "Opaque"})
    if grass.get("matte"):
        materials.append({"match": grass["matte"], "roughnessFactor": 1, "specularFactor": 0})
    if walls.get("posters"):
        materials.append({"match": walls["posters"], "anisotropic": True})
    if old.get("underpassCasters"):
        materials.append({"match": old["underpassCasters"], "shadows": "TwoSided"})

    quality = "High" if old.get("familiesMinQuality") == "Haut" else "Ultra"
    layers = []
    if streaks.get("match"):
        layer = {"kind": "Streaks", "match": streaks["match"], "minQuality": quality}
        layer.update({k: streaks[k] for k in ("strength",) if k in streaks})
        layers.append(layer)
    if walls.get("match"):
        layer = {"kind": "WallBlocks", "match": walls["match"], "minQuality": quality}
        layer.update({k: walls[k] for k in ("albedoMax", "jointSpacing", "top", "wear") if k in walls})
        layers.append(layer)
    if "familiesMinQuality" in old and not (streaks.get("match") or walls.get("match")):
        raise ValueError("familiesMinQuality sans coulures ni murs : aucun calque ne peut le porter")
    for name, cells in slabs.get("cells", {}).items():
        layers.append({"kind": "SlabTint", "match": [name], "tint": slabs.get("tint", 0), "cells": cells})
    for name, values in soil.get("overrides", {}).items():
        layers.append({"kind": "SoilDetail", "match": [name],
                       **take(values, ("tile", "relief", "pebble", "tintScale"), f"soil.overrides.{name}")})
    for name, values in old.get("roadLook", {}).items():
        layers.append({"kind": "RoadTone", "match": [name], **take(values, ("albedo", "roughness"), f"roadLook.{name}")})

    if materials:
        new["materials"] = materials
    if layers:
        new["layers"] = layers
    if soil.get("match"):
        new["soil"] = {"match": soil["match"]}
    ground = {}
    if "style" in grass:
        ground["style"] = {0: "Classic", 2: "Varied"}[grass["style"]]
    ground.update({k: grass[k] for k in ("tint", "maxLuma", "backlight", "names") if k in grass})
    if ground:
        new["ground"] = ground
    look = {}
    if "alphaFloor" in vegetation:
        look["alphaCutoffFloor"] = vegetation["alphaFloor"]
    if "haut" in vegetation:
        look["haut"] = vegetation["haut"]
    if look:
        new["vegetation"] = look
    if old.get("water"):
        new["water"] = [{"kind": {"sea": "Sea", "pool": "Pool", "fountain": "Fountain"}[e["kind"]], "match": e["match"]}
                        for e in old["water"]]
    nodes = [{"kind": kind, "nodes": old[key]} for key, kind in (("flagNodes", "WindSway"), ("fullDetail", "KeepFullDetail"))
             if old.get(key)]
    if nodes:
        new["nodes"] = nodes
    if old.get("fountainJets"):
        new["emitters"] = [{"kind": "WaterJet", **take(e, ("at", "height", "lean"), "fountainJets")} for e in old["fountainJets"]]
    if old.get("lights"):
        new["lights"] = [{"kind": "Point", **take(e, ("position", "color", "range", "energy"), "lights")} for e in old["lights"]]
    return new


def compact(value):
    return json.dumps(value, ensure_ascii=False)


def render(document):
    """Une ligne par clé simple et par entrée de liste ; les objets sur plusieurs entrées sont dépliés d'un niveau."""
    blocks = []
    for key, value in document.items():
        if isinstance(value, list):
            body = ",\n".join("    " + compact(entry) for entry in value)
            blocks.append(f"  {compact(key)}: [\n{body}\n  ]")
        elif isinstance(value, dict) and any(isinstance(v, dict) for v in value.values()):
            body = ",\n".join(f"    {compact(k)}: {compact(v)}" for k, v in value.items())
            blocks.append(f"  {compact(key)}: {{\n{body}\n  }}")
        else:
            blocks.append(f"  {compact(key)}: {compact(value)}")
    return "{\n" + ",\n".join(blocks) + "\n}\n"


def main(argv):
    paths = [Path(a) for a in argv] or sorted((ROOT / "content/stages").glob("*/materials_look.json"))
    failed = 0
    for path in paths:
        raw = path.read_bytes()
        try:
            old = json.loads(raw.decode("utf-8-sig"))
            if old.get("version") == 2:
                print(f"{path} : déjà en version 2")
                continue
            text = render(convert(old))
        except (ValueError, KeyError) as error:
            print(f"{path} : non converti ({error})")
            failed += 1
            continue
        if b"\r\n" in raw:
            text = text.replace("\n", "\r\n")
        path.write_bytes(text.encode("utf-8"))
        print(f"{path} : converti en version 2")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
