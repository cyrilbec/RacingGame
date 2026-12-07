"""Empreinte des imports Unreal (Python standard, hors éditeur) : ce qui détermine le contenu de Content/Imported.

Usage : python -I tools/unreal/rg_stamp.py check|write|clear [--stage <id>...] [--vehicle <id>...]
check : affiche « stage <id> » ou « vehicle <id> » pour chaque import périmé (empreinte absente ou différente) ;
code 2 si l'empreinte est incalculable (hôte non publié). Empreintes : Content/Imported/Stamps/, copiées avec Content/.

Entrées : scripts d'import (import_content.py et les rg_*.py qu'il importe), description publiée par l'hôte (rg_scene) et
assets binaires de content/. Les manifestes JSON ne sont pas hachés : l'import ne les lit que par la description.
"""
import argparse
import hashlib
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rg_scene  # noqa: E402

VERSION = 1
STAMPS = os.path.join(rg_scene.DEPOT, "src", "clients", "RacingGame.Client.Unreal", "Content", "Imported", "Stamps")
ASSETS = {".glb", ".png", ".jpg", ".jpeg", ".tga", ".hdr", ".exr", ".dds"}


def scripts():
    """import_content.py et la fermeture de ses imports rg_* (build_materials.py n'en fait pas partie)."""
    found, stack = set(), ["import_content"]
    while stack:
        name = stack.pop()
        if name in found:
            continue
        found.add(name)
        with open(os.path.join(HERE, name + ".py"), encoding="utf-8") as f:
            stack.extend(re.findall(r"^\s*(?:import|from)\s+(rg_\w+)", f.read(), re.M))
    return [os.path.join(HERE, name + ".py") for name in sorted(found)]


def assets(folder):
    for root, folders, files in os.walk(folder):
        folders[:] = sorted(d for d in folders if d != "audio")
        for name in sorted(files):
            if os.path.splitext(name)[1].lower() in ASSETS:
                yield os.path.join(root, name)


def add_file(digest, path):
    digest.update(os.path.relpath(path, rg_scene.DEPOT).replace(os.sep, "/").encode("utf-8") + b"\0")
    with open(path, "rb") as f:
        if path.endswith(".py"):
            # Fins de ligne neutralisées : CRLF ou LF selon l'arbre, pour un même script.
            digest.update(f.read().replace(b"\r\n", b"\n"))
        while block := f.read(1 << 20):
            digest.update(block)


def fingerprint(kind, identifier, shared):
    """shared : cache des empreintes des bibliothèques communes (végétation, bord de piste), hachées une fois par appel."""
    digest = hashlib.sha1(f"{VERSION}\0{kind}\0{identifier}\0".encode("utf-8"))
    for path in scripts():
        add_file(digest, path)
    description = rg_scene.describe_stage(identifier) if kind == "stage" else rg_scene.describe_vehicle(identifier)
    digest.update(json.dumps(description, sort_keys=True).replace(json.dumps(rg_scene.DEPOT)[1:-1], "<depot>").encode("utf-8"))
    for path in assets(os.path.join(rg_scene.CONTENT, kind + "s", identifier)):
        add_file(digest, path)
    if kind == "stage":
        for library, used in (("vegetation", description.get("plants") or description.get("replacedMaterials")),
                              ("trackside", description.get("trackside"))):
            if used:
                if library not in shared:
                    inner = hashlib.sha1()
                    for path in assets(os.path.join(rg_scene.CONTENT, library)):
                        add_file(inner, path)
                    shared[library] = inner.digest()
                digest.update(shared[library])
    return digest.hexdigest()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["check", "write", "clear"])
    parser.add_argument("--stage", nargs="*", default=[])
    parser.add_argument("--vehicle", nargs="*", default=[])
    args = parser.parse_args()
    if args.action != "clear" and not os.path.isfile(rg_scene.DLL):
        print("hôte non publié : " + rg_scene.DLL, file=sys.stderr)
        return 2
    shared = {}
    for kind, identifier in [("stage", s) for s in args.stage] + [("vehicle", v) for v in args.vehicle]:
        path = os.path.join(STAMPS, f"{kind}_{identifier}.sha1")
        if args.action == "clear":
            if os.path.isfile(path):
                os.remove(path)
            continue
        current = fingerprint(kind, identifier, shared)
        if args.action == "write":
            os.makedirs(STAMPS, exist_ok=True)
            with open(path, "w", encoding="ascii") as f:
                f.write(current)
        else:
            previous = None
            if os.path.isfile(path):
                with open(path, encoding="ascii") as f:
                    previous = f.read().strip()
            if previous != current:
                print(f"{kind} {identifier}")
    return 0


sys.exit(main())
