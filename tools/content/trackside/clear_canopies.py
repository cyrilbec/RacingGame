"""Couronnes hors des murs : aucune couronne de `vegetation.json` ne dépasse le mur le plus proche (`obstacles.json`).

    python -I tools/content/trackside/clear_canopies.py --stage content/stages/<id>

Dans l'ordre : l'arbre recule du mur (MAX_MOVE_M au plus, sans en franchir un) ; sinon `rMaxM` est réduit ; un feuillu qui
tomberait sous la demi-échelle devient un `washingtonia` ; sous l'échelle minimale du cœur, l'arbre est retiré.
À lancer après les scripts qui ajoutent des arbres. Idempotent ; les lignes non concernées ne changent pas."""
import argparse
import json
import math
import os
import re
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "assetto_corsa"))
sys.path.insert(0, os.path.join(HERE, ".."))  # glb_geometry

MARGIN_M = 0.2      # entre le bout du feuillage et le mur
MAX_MOVE_M = 4.0
MIN_SCALE, MAX_SCALE, MIN_HARD_SCALE = 0.5, 1.5, 0.3  # VegetationLayout (cœur)
NARROW = "washingtonia"
KEEP_SPECIES = ("washingtonia", "canary_palm", "sabal", "saw_palmetto", "scrub")


def load_models(library):
    """(essence, variante) -> (hauteur, rayon de couronne), extras du nœud LOD0."""
    models = {}
    for species in os.listdir(library):
        folder = os.path.join(library, species)
        if not os.path.isdir(folder):
            continue
        for name in os.listdir(folder):
            match = re.fullmatch(re.escape(species) + r"_v(\d+)\.glb", name)
            if not match:
                continue
            with open(os.path.join(folder, name), "rb") as handle:
                data = handle.read()
            document = json.loads(data[20:20 + struct.unpack_from("<I", data, 12)[0]])
            extras = next(n for n in document["nodes"] if n.get("name") == "LOD0").get("extras", {})
            if "heightM" in extras and "crownRadiusM" in extras:
                models[(species, int(match.group(1)))] = (float(extras["heightM"]), float(extras["crownRadiusM"]))
    return models


def scale_of(tree, models):
    height, crown = models[(tree["species"], tree["variant"])]
    scale = min(max(min(tree["heightM"] / height, tree["rMaxM"] / crown), MIN_SCALE), MAX_SCALE)
    if crown * scale > tree["rMaxM"]:
        scale = tree["rMaxM"] / crown if tree["rMaxM"] / crown >= MIN_HARD_SCALE else 0.0
    return scale


class Walls:
    """Boîtes minces d'`obstacles.json` vues de dessus (repère ISO : x = -z Godot, y = -x Godot)."""

    def __init__(self, boxes):
        flat = lambda key: np.array([[b[key]["x"], b[key]["y"]] for b in boxes], dtype=float).reshape(-1, 2)
        self.center, self.right, self.front = flat("center"), flat("right"), flat("front")
        self.half = np.array([[b["halfSize"]["x"], b["halfSize"]["z"]] for b in boxes], dtype=float).reshape(-1, 2)

    def nearest(self, p):
        """(distance, point le plus proche) ; (inf, None) sans mur."""
        if not len(self.center):
            return math.inf, None
        d = p - self.center
        u, v = (d * self.right).sum(axis=1), (d * self.front).sum(axis=1)
        cu, cv = np.clip(u, -self.half[:, 0], self.half[:, 0]), np.clip(v, -self.half[:, 1], self.half[:, 1])
        dist = np.hypot(u - cu, v - cv)
        i = int(dist.argmin())
        return float(dist[i]), self.center[i] + cu[i] * self.right[i] + cv[i] * self.front[i]

    def crossed(self, p, q):
        """Le segment p-q coupe l'axe long d'une boîte."""
        a = self.center - self.front * self.half[:, 1:]
        e = self.front * self.half[:, 1:] * 2
        d, w = q - p, a - p
        den = d[0] * e[:, 1] - d[1] * e[:, 0]
        with np.errstate(divide="ignore", invalid="ignore"):
            t = (w[:, 0] * e[:, 1] - w[:, 1] * e[:, 0]) / den
            u = (w[:, 0] * d[1] - w[:, 1] * d[0]) / den
        return bool(((t >= 0) & (t <= 1) & (u >= 0) & (u <= 1)).any())


def move_away(start, radius, walls):
    """Position reculée des murs, au plus près de `radius + MARGIN_M` de dégagement."""
    best, p = (walls.nearest(start)[0], start), start
    for _ in range(12):
        dist, closest = walls.nearest(p)
        if dist >= radius + MARGIN_M or closest is None or dist < 1e-6:
            break
        step = (p - closest) / dist * (radius + MARGIN_M - dist + 0.02)
        for factor in (1.0, 0.5, 0.25, 0.125):  # pas réduit : ne pas sauter le mur d'en face
            q = p + step * factor
            offset = q - start
            if np.linalg.norm(offset) > MAX_MOVE_M:
                q = start + offset / np.linalg.norm(offset) * MAX_MOVE_M
            if not walls.crossed(start, q) and walls.nearest(q)[0] > dist + 1e-3:
                break
        else:
            break
        p = q
        if walls.nearest(p)[0] > best[0]:
            best = (walls.nearest(p)[0], p)
    return best[1]


def clear(trees, models, walls):
    """Rend (arbres alignés sur l'entrée, bilan) : inchangé = même objet, corrigé = copie, retiré = None."""
    out, report = [], {"moved": 0, "shrunk": 0, "replaced": 0, "removed": 0}
    for rank, tree in enumerate(trees):
        scale = scale_of(tree, models)
        radius = models[(tree["species"], tree["variant"])][1] * scale
        start = np.array([-tree["z"], -tree["x"]], dtype=float)
        if scale <= 0 or walls.nearest(start)[0] >= radius:
            out.append(tree)
            continue
        fixed = dict(tree)
        p = move_away(start, radius, walls)
        if not np.allclose(p, start):
            fixed["x"], fixed["z"] = round(float(-p[1]), 2), round(float(-p[0]), 2)
            report["moved"] += 1
        room = walls.nearest(np.array([-fixed["z"], -fixed["x"]], dtype=float))[0]
        if radius + MARGIN_M > room:
            allowed = math.floor(max(room - MARGIN_M, 0.0) * 100) / 100
            fixed["rMaxM"] = min(fixed["rMaxM"], allowed)
            report["shrunk"] += 1
            crown = models[(fixed["species"], fixed["variant"])][1]
            if fixed["species"] not in KEEP_SPECIES and fixed["rMaxM"] / crown < MIN_SCALE:
                fixed["species"], fixed["variant"] = NARROW, rank % 3
                report["replaced"] += 1
            if scale_of(fixed, models) <= 0:
                report["removed"] += 1
                fixed = None
        out.append(fixed)
    return out, report


def rewrite(text, trees, fixed_by_line):
    """Remplace dans `text` les valeurs des arbres corrigés (un arbre par ligne) ; None : ligne retirée."""
    lines, rank, out = text.split("\n"), 0, []
    for line in lines:
        if '"species"' not in line:
            out.append(line)
            continue
        old, new = trees[rank], fixed_by_line[rank]
        rank += 1
        if new is None:
            continue
        for key in ("species", "variant", "x", "y", "z", "rMaxM"):
            if new[key] != old[key]:
                line = re.sub(r'("%s":\s*)("[^"]*"|[-0-9.eE+]+)' % key, lambda m: m.group(1) + json.dumps(new[key]), line, count=1)
        out.append(line)
    if rank != len(trees):
        raise ValueError("vegetation.json : un arbre par ligne attendu")
    return re.sub(r",(\s*\])", r"\1", "\n".join(out))  # dernier arbre retiré


def follow_ground(stage, replaced, old, new):
    """Un arbre reculé suit la pente du sol (écart de hauteur ignoré au-delà de 2 m : marche, toit, vide)."""
    from extract_card_trees import Glb, ground_below
    moved = [(a, b) for a, b in zip(old, new) if b is not None and (a["x"], a["z"]) != (b["x"], b["z"])]
    if not moved:
        return
    glb = Glb(os.path.join(stage, next(n for n in os.listdir(stage) if n.endswith(".glb"))))
    before = ground_below(glb, replaced, [(a["x"], a["y"], a["z"]) for a, _ in moved])
    after = ground_below(glb, replaced, [(b["x"], b["y"], b["z"]) for _, b in moved])
    for (_, b), g0, g1 in zip(moved, before, after):
        if np.isfinite(g0) and np.isfinite(g1) and abs(g1 - g0) <= 2.0:
            b["y"] = round(float(b["y"] + g1 - g0), 2)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stage", required=True)
    args = parser.parse_args(argv)
    path = os.path.join(args.stage, "vegetation.json")
    with open(path, "rb") as handle:
        text = handle.read().decode("utf-8")
    document = json.loads(text)
    with open(os.path.join(args.stage, "obstacles.json"), encoding="utf-8") as handle:
        walls = Walls(json.load(handle))
    models = load_models(os.path.join(args.stage, "..", "..", "vegetation"))
    trees = document["trees"]
    aligned, report = clear(trees, models, walls)
    follow_ground(args.stage, document.get("replacesMaterials", []), trees, aligned)
    if any(a is not b for a, b in zip(trees, aligned)):
        with open(path, "wb") as handle:
            handle.write(rewrite(text, trees, aligned).encode("utf-8"))
    print("couronnes : %d reculés, %d réduits, %d remplacés, %d retirés" % tuple(report.values()))
    return 0


if __name__ == "__main__":
    sys.exit(main())
