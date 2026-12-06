"""Controle de la flore des circuits (plan 67, contrat-lieux.md).

Pour chaque circuit du tableau ALLOWED, toute essence de content/stages/<id>/vegetation.json et des
fichiers tools/content/trackside/dressing/<id>*.json doit etre autorisee pour ce circuit et presente dans
content/vegetation/species.json.

python -I tools/content/check_flore.py [--stage <id>] [--root <racine>]

Sortie : une ligne par circuit (OK <id> <n> arbres | ECHEC ...) ; en cas d'echec, lignes `circuit : essence : nombre`.
Code 0 si tout est conforme, 1 sinon.
"""
import argparse
import glob
import json
import os
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))

ALLOWED = {
    "sebring": ["live_oak", "laurel_oak", "slender_oak", "slash_pine", "sabal", "saw_palmetto", "scrub"],
    "daytona": ["live_oak", "laurel_oak", "slender_oak", "slash_pine", "sabal", "saw_palmetto", "scrub"],
    "long_beach": ["washingtonia", "canary_palm", "ficus", "jacaranda", "eucalyptus", "live_oak", "scrub"],
    "road_atlanta": ["loblolly_pine", "laurel_oak", "slender_oak", "tulip_poplar", "sweetgum", "hickory", "scrub"],
    "imola_2024": ["plane_tree", "lombardy_poplar", "italian_cypress", "slender_oak", "scrub"],
}


def load_json(path):
    with open(path, encoding="utf-8") as stream:
        return json.load(stream)


def count_species(node, counter):
    """Compte les essences : valeur de cle « species » (texte) ou liste d'entrees [essence, poids, ...]."""
    if isinstance(node, dict):
        for key, value in node.items():
            if key == "species":
                if isinstance(value, str):
                    counter[value] += 1
                elif isinstance(value, list):
                    for entry in value:
                        if isinstance(entry, list) and entry and isinstance(entry[0], str):
                            counter[entry[0]] += 1
                        elif isinstance(entry, str):
                            counter[entry] += 1
            count_species(value, counter)
    elif isinstance(node, list):
        for item in node:
            count_species(item, counter)
    return counter


def check_circuit(root, circuit, registry):
    counter = Counter()
    trees = 0
    vegetation = os.path.join(root, "content", "stages", circuit, "vegetation.json")
    if os.path.isfile(vegetation):
        document = load_json(vegetation)
        for tree in document.get("trees", []):
            counter[tree["species"]] += 1
            trees += 1
    for path in sorted(glob.glob(os.path.join(root, "tools", "content", "trackside", "dressing", f"{circuit}*.json"))):
        count_species(load_json(path), counter)

    problems = Counter()
    for species, number in counter.items():
        if species not in ALLOWED[circuit]:
            problems[species] += number
        elif species not in registry:
            problems[species] += number
    if problems:
        lines = [f"ECHEC {circuit} : {sum(problems.values())} occurrence(s) hors liste"]
        lines += [f"{circuit} : {species} : {number}" for species, number in sorted(problems.items())]
        return False, lines
    return True, [f"OK {circuit} {trees} arbres"]


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--stage", help="ne verifier que ce circuit")
    parser.add_argument("--root", default=DEFAULT_ROOT, help="racine du depot (defaut : celle de ce script)")
    args = parser.parse_args(argv)

    circuits = [args.stage] if args.stage else list(ALLOWED)
    if any(c not in ALLOWED for c in circuits):
        print(f"circuit inconnu : {args.stage}", file=sys.stderr)
        return 1

    registry_path = os.path.join(args.root, "content", "vegetation", "species.json")
    registry = {entry["id"] for entry in load_json(registry_path)["species"]}

    ok = True
    for circuit in circuits:
        passed, lines = check_circuit(args.root, circuit, registry)
        ok = ok and passed
        for line in lines:
            print(line)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
