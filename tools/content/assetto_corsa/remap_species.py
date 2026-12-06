"""Remplacement d'essences dans la flore d'un circuit (plan 67, contrat-lieux.md).

python -I tools/content/assetto_corsa/remap_species.py --stage content/stages/<id> --config tools/content/assetto_corsa/vegetation/<id>.json

La cle `remap` de la configuration est appliquee a content/stages/<id>/vegetation.json, reecrit en place.
Idempotent. Sans cle `remap`, rien ne change.
"""
import argparse
import copy
import json
import os
import random
import sys

REMAP_SEED = 67
HEIGHT_LOW, HEIGHT_HIGH = 0.6, 1.25
# Hauteurs types (m) des essences cibles (contrat-essences.md). `scrub` : hauteur inchangee.
TYPE_HEIGHT_M = {"live_oak": 14.6, "washingtonia": 17.0, "sabal": 8.7, "canary_palm": 13.0,
                 "ficus": 14.0, "jacaranda": 12.0, "eucalyptus": 22.0,
                 "loblolly_pine": 26.0, "laurel_oak": 18.0, "slender_oak": 15.0, "tulip_poplar": 28.0,
                 "sweetgum": 22.0, "hickory": 24.0, "slash_pine": 24.0,
                 "plane_tree": 28.0, "lombardy_poplar": 26.0, "italian_cypress": 20.0}
# Variantes par essence (registre : cle `variants`, absente = 3) ; les trois essences d'Emilie-Romagne en ont 5.
VARIANTS = {"plane_tree": 5, "lombardy_poplar": 5, "italian_cypress": 5}
KEEP_HEIGHT = {"scrub"}


def pick_rule(tree, rules):
    for rule in rules:
        if tree["species"] not in rule["from"]:
            continue
        if "maxHeightM" in rule and tree["heightM"] > rule["maxHeightM"]:
            continue
        return rule
    return None


def draw_species(rule, rng):
    names = [name for name, _ in rule["to"]]
    weights = [float(weight) for _, weight in rule["to"]]
    pick = rng.random() * sum(weights)
    cumulative = 0.0
    for name, weight in zip(names, weights):
        cumulative += weight
        if pick < cumulative:
            return name
    return names[-1]


def remap_trees(trees, rules, seed):
    """Renvoie une nouvelle liste ; l'arbre de rang i tire son essence avec Random(seed * 1_000_003 + i)."""
    out = []
    for rank, source in enumerate(trees):
        tree = copy.deepcopy(source)
        rule = pick_rule(tree, rules)
        if rule is None:
            out.append(tree)
            continue
        rng = random.Random(seed * 1_000_003 + rank)
        species = draw_species(rule, rng)
        tree["species"] = species
        tree["variant"] = rng.randrange(VARIANTS.get(species, 3))  # tire de nouveau, meme tirage : le client exige une variante
        if species not in KEEP_HEIGHT:
            if species not in TYPE_HEIGHT_M:
                raise ValueError(f"hauteur type inconnue pour {species}")
            ref = TYPE_HEIGHT_M[species]
            tree["heightM"] = round(min(max(tree["heightM"], HEIGHT_LOW * ref), HEIGHT_HIGH * ref), 2)
        out.append(tree)
    return out


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--stage", required=True, help="dossier du circuit (content/stages/<id>)")
    parser.add_argument("--config", required=True, help="configuration JSON portant la cle remap")
    args = parser.parse_args(argv)

    with open(args.config, encoding="utf-8") as stream:
        config = json.load(stream)
    if "remap" not in config:
        print("aucune cle remap : rien a faire")
        return 0
    path = os.path.join(args.stage, "vegetation.json")
    with open(path, encoding="utf-8") as stream:
        document = json.load(stream)
    trees = remap_trees(document["trees"], config["remap"], REMAP_SEED)
    head = {key: value for key, value in document.items() if key != "trees"}
    # Meme mise en forme que extract_card_trees.py : un arbre par ligne.
    lines = ",\n".join("    " + json.dumps(t, separators=(", ", ": ")) for t in trees)
    text = json.dumps(head, indent=2)[:-2] + ',\n  "trees": [\n' + lines + "\n  ]\n}\n"
    with open(path, "w", encoding="utf-8", newline="\n") as stream:
        stream.write(text)
    print(f"remap : {len(trees)} arbres traites ({path})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
