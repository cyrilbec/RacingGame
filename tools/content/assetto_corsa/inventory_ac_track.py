"""Inventaire en lecture seule d'un mod de circuit Assetto Corsa, avant import, et recette proposée.

    python -I tools/content/assetto_corsa/inventory_ac_track.py <dossier_du_mod> [--layout <nom>] [--id <id>]
        [--json <rapport.json>] [--recipe <recette proposée.json>]

Sans --layout, liste les layouts classés par préférence et analyse le premier. Pour chaque .kn5 du layout :
taille, maillages physiques par clé, écart vertical à la chaussée. Signale les clés de surface inconnues,
les fichiers à écarter, les modèles absents ou tournés, l'axe IA et les portes de chrono.
"""
import argparse
import json
import re
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent))
import import_ac_track as ac  # noqa: E402

# Layouts : le tracé routier complet d'abord ; les variantes ci-dessous passent derrière.
PREFERRED = re.compile(r"(?i)^(gp|full|grandprix|raceday|sportscar|road|international)$|_imsa$|_gp$")
AVOIDED = re.compile(r"(?i)drift|moto|short|left|reverse|oval|nascar|drag|club|test|trackday")
# Fichiers sans rôle dans un package (retours des imports précédents) : avions, sons, personnages animés.
DISCARD = re.compile(r"(?i)^(heli_|blimp|plane|airliner|audio|official_(talking|walking|sitting))|marshals_(talking|looking)")
FAR_BELOW_M = 30.0
# Nom d'une clé inconnue -> correspondance proposée ; sinon classement par frottement.
HINTS = [(re.compile(r"(?i)^PIT"), ("Asphalt", 1)), (re.compile(r"(?i)OFF|OUT"), ("Asphalt", 7)),
         (re.compile(r"(?i)CARPET|ASTRO|PAINT|CONC"), ("Asphalt", 2))]


def rank_layouts(track, layouts):
    def score(name):
        data = track / name / "ai" / "fast_lane.ai"
        return (bool(AVOIDED.search(name)), not PREFERRED.search(name), -(data.stat().st_size if data.exists() else 0), name)
    return sorted(layouts, key=score)


def mesh_examples(models, keys, table, mapping, limit=4):
    """Noms de maillages des clés inconnues ou écartées : de quoi décider de leur surface."""
    examples = {key: [] for key in keys}
    for path, _ in models:
        try:
            with ac.Kn5(path, lambda name: False) as model:
                for node, _ in model.walk():
                    key = ac.physical_key(node.name, table, mapping) if node.kind == 2 else None
                    if key in examples and len(examples[key]) < limit:
                        examples[key].append(node.name)
        except ValueError:
            continue
    return examples


class Quiet(ac.Report):
    def info(self, text):
        self.lines.append(text)

    def warn(self, text):
        self.warnings.append(text)


def inventory(track, layout, stage_id):
    layouts = ac.list_layouts(track)
    ranked = rank_layouts(track, layouts)
    if not layout and ranked and not (track / "data").is_dir():
        layout = ranked[0]
    report = Quiet()
    data_dir, ai_dir, models_ini, ui_dir, layout = ac.find_layout(track, layout, report)
    declared = []
    if models_ini.exists():
        ini = ac.read_ini(models_ini)
        declared = [ini.get(s, "FILE") for s in ini.sections() if s.startswith("MODEL") and ini.has_option(s, "FILE")]
    models = ac.model_files(track, models_ini, report)
    table, mapping = ac.load_surfaces(data_dir, None, report)
    files, markers, unknown, dropped, road_heights = [], {}, {}, set(), []
    for path, offset in models:
        local = Quiet()
        pieces, walls, found, strange, ignored = ac.collect_geometry([(path, offset)], table, mapping, local)
        markers.update(found)
        unknown.update(strange)
        dropped.update(ignored)
        keys = {}
        for key, _, triangles in pieces + walls:
            keys[key] = keys.get(key, 0) + len(triangles)
        points = [t.reshape(-1, 3) for _, _, t in pieces]
        height = float(np.median(np.concatenate(points)[:, 2])) if points else None
        for key, _, triangles in pieces:
            if key in ("ROAD", "PITLANE"):
                road_heights.append(triangles.reshape(-1, 3)[:, 2])
        files.append({"file": path.name, "mebibytes": round(path.stat().st_size / 2**20, 1),
                      "physical": keys, "medianHeight": None if height is None else round(height, 1),
                      "unreadable": any(w.startswith(f"{path.name} ignoré") for w in local.warnings)})
    road = float(np.median(np.concatenate(road_heights))) if road_heights else None
    exclude = {}
    for entry in files:
        if DISCARD.search(entry["file"]):
            exclude[entry["file"]] = "avion, son ou personnage animé"
        elif road is not None and entry["medianHeight"] is not None and entry["medianHeight"] < road - FAR_BELOW_M:
            exclude[entry["file"]] = f"maillages physiques {road - entry['medianHeight']:.0f} m sous la chaussée"
    surfaces = {}
    for key in sorted(set(unknown) | dropped):
        guess = next((value for pattern, value in HINTS if pattern.search(key)), None)
        if guess is None and key in dropped:
            continue  # clé non déclarée sans nom évocateur : à examiner, jamais ajoutée seule
        surfaces[key] = list(guess or (("Asphalt", 2) if unknown.get(key, 1.0) >= .85 else ("Grass", 6)))
    axis = next((p.name for p in (ai_dir / "fast_lane.ai", data_dir / "ideal_line.ai") if p.exists()), None)
    info = {}
    ui_file = ui_dir / "ui_track.json"
    if ui_file.exists():
        try:
            info = json.loads(ui_file.read_text("utf-8-sig", errors="replace"), strict=False)
        except json.JSONDecodeError:
            report.warn("ui_track.json illisible.")
    result = {"track": track.name, "layout": layout, "layouts": ranked, "name": info.get("name") or track.name,
              "author": info.get("author", "inconnu"), "axis": axis,
              "timeGates": sorted(k for k in markers if k.startswith("AC_TIME")),
              "files": files, "missingModels": [f for f in declared if not (track / f).exists()],
              "unknownSurfaceKeys": unknown, "droppedMeshKeys": sorted(dropped), "excludeCandidates": exclude,
              "surfaceCandidates": surfaces,
              "meshExamples": mesh_examples(models, set(unknown) | dropped, table, mapping), "extension": (track / "extension").is_dir(),
              "warnings": report.warnings}
    recipe = {"id": stage_id, "track": track.name, "layout": layout, "name": result["name"]}
    if exclude:
        recipe["exclude"] = "^(" + "|".join(re.escape(name) for name in exclude) + ")$"
    if surfaces:
        recipe["surfaceMap"] = f"surface-maps/{stage_id}.json"
    return result, recipe


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("track", type=Path)
    parser.add_argument("--layout", default="")
    parser.add_argument("--id")
    parser.add_argument("--json", type=Path)
    parser.add_argument("--recipe", type=Path, help="écrit la recette proposée (et sa table de surfaces à côté du dossier recipes/)")
    args = parser.parse_args(argv)
    track = args.track.resolve()
    if not track.is_dir():
        raise SystemExit(f"Dossier introuvable : {track}")
    stage_id = args.id or re.sub(r"[^a-z0-9_-]+", "_", track.name.lower()).strip("_")
    result, recipe = inventory(track, args.layout, stage_id)
    print(f"{result['name']} ({result['author']}) ; layout retenu : {result['layout'] or '(racine)'} ; "
          f"classement : {', '.join(result['layouts']) or '-'}")
    print(f"axe IA : {result['axis'] or 'ABSENT'} ; portes : {len(result['timeGates'])} ; "
          f"modèles : {len(result['files'])}, absents : {', '.join(result['missingModels']) or 'aucun'}")
    for entry in result["files"]:
        if entry["physical"] or entry["unreadable"]:
            keys = ", ".join(f"{k} {v}" for k, v in sorted(entry["physical"].items()))
            print(f"  {entry['file']} ({entry['mebibytes']} Mio, z {entry['medianHeight']}) : "
                  f"{'ILLISIBLE' if entry['unreadable'] else keys}")
    print(f"clés inconnues : {result['unknownSurfaceKeys'] or 'aucune'}")
    print(f"clés écartées : {', '.join(result['droppedMeshKeys']) or 'aucune'}")
    for key, names in sorted(result["meshExamples"].items()):
        print(f"  clé {key} : {', '.join(names)}")
    for name, reason in result["excludeCandidates"].items():
        print(f"à écarter : {name} ({reason})")
    for warning in result["warnings"][:15]:
        print(f"AVERTISSEMENT : {warning[:200]}")
    print("recette proposée : " + json.dumps(recipe, ensure_ascii=False))
    if args.json:
        args.json.parent.mkdir(parents=True, exist_ok=True)
        ac.write_json(args.json, result)
    if args.recipe:
        args.recipe.parent.mkdir(parents=True, exist_ok=True)
        ac.write_json(args.recipe, recipe)
        if result["surfaceCandidates"]:
            target = args.recipe.parent.parent / recipe["surfaceMap"]
            target.parent.mkdir(parents=True, exist_ok=True)
            ac.write_json(target, result["surfaceCandidates"])


if __name__ == "__main__":
    main()
