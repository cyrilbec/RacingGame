"""Non-régression de l'importeur : réimporte chaque circuit de recipes/ et compare aux données livrées.

    python -I tools/content/assetto_corsa/check_recipes.py [<id> ...] [--tracks <dossier ac_tracks>] [--visual]

Compare terrain.bin (octet pour octet), route.json et obstacles.json (contenu), le chrono et
tirePatchFollowsSlope de stage.json. --visual exporte aussi le décor et compare les noms des nœuds du GLB
(plus long, plusieurs centaines de Mio par circuit). Écrit dans artifacts/ac-reimport/. Code 1 au premier écart ;
un mod absent est signalé et ignoré ; aucun circuit comparé : code 1.
"""
import argparse
import json
import subprocess
import sys
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from glb_geometry import GlbGeometry  # noqa: E402

ROOT = HERE.parents[2]


def default_tracks():
    common = subprocess.run(["git", "-C", str(ROOT), "rev-parse", "--path-format=absolute", "--git-common-dir"],
                            capture_output=True, text=True, check=True).stdout.strip()
    main_root = Path(common).parent
    return main_root.parent / f"{main_root.name}-ressources" / "ac_tracks"


def load(path):
    return json.loads(path.read_text("utf-8-sig"))


def node_names(path):
    return Counter(node.get("name", "") for node, _ in GlbGeometry(path).mesh_nodes.values())


def compare(recipe, tracks, visual):
    stage_id = recipe["id"]
    shipped = ROOT / "content/stages" / stage_id
    track = Path(recipe["track"]) if Path(recipe["track"]).is_absolute() else tracks / recipe["track"]
    if not track.is_dir():
        print(f"IGNORE {stage_id} : mod absent ({track})")
        return None
    output = ROOT / "artifacts/ac-reimport" / stage_id
    output.mkdir(parents=True, exist_ok=True)
    command = [sys.executable, "-I", str(HERE / "import_ac_track.py"), str(track), "--id", stage_id,
               "--output", str(output), "--mode", recipe.get("mode", "auto")]
    for key, option in (("layout", "--layout"), ("name", "--name"), ("exclude", "--exclude"),
                        ("visualKeepPhysical", "--visual-keep-physical")):
        if recipe.get(key):
            command += [option, recipe[key]]
    if recipe.get("surfaceMap"):
        command += ["--surface-map", str(HERE / recipe["surfaceMap"])]
    if recipe.get("followSlope"):
        command.append("--tire-follows-slope")
    if not visual:
        command.append("--no-textures")
    elif recipe.get("maxTexture"):
        command += ["--max-texture", str(recipe["maxTexture"])]
    with (output / "import.log").open("w", encoding="utf-8") as log:
        if subprocess.run(command, stdout=log, stderr=subprocess.STDOUT, env=None).returncode:
            print(f"FAIL   {stage_id} : import en échec ({output / 'import.log'})")
            return False
    differences = []
    if (output / "terrain.bin").read_bytes() != (shipped / "terrain.bin").read_bytes():
        differences.append("terrain.bin")
    for name in ("route.json", "obstacles.json"):
        if load(output / name) != load(shipped / name):
            differences.append(name)
    new, old = load(output / "stage.json"), load(shipped / "stage.json")
    for key in ("timing", "tirePatchFollowsSlope"):
        if new.get(key) != old.get(key):
            differences.append(f"stage.json:{key}")
    if visual and (shipped / old["visual"]).is_file():
        before, after = node_names(shipped / old["visual"]), node_names(output / new["visual"])
        if before != after:
            differences.append(f"GLB : {sum((before - after).values())} nœud(s) perdu(s), "
                               f"{sum((after - before).values())} ajouté(s)")
    print(f"{'FAIL  ' if differences else 'PASS  '} {stage_id} : " + (", ".join(differences) or "identique au package livré"))
    return not differences


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("ids", nargs="*")
    parser.add_argument("--tracks", type=Path)
    parser.add_argument("--visual", action="store_true")
    args = parser.parse_args(argv)
    tracks = args.tracks or default_tracks()
    results = []
    for path in sorted((HERE / "recipes").glob("*.json")):
        if args.ids and path.stem not in args.ids:
            continue
        if not (ROOT / "content/stages" / path.stem / "stage.json").is_file():
            print(f"IGNORE {path.stem} : package pas encore livré")
            continue
        results.append(compare(load(path), tracks, args.visual))
    compared = [r for r in results if r is not None]
    print(f"{sum(compared)}/{len(compared)} circuit(s) identique(s)")
    return 0 if compared and all(compared) else 1


if __name__ == "__main__":
    sys.exit(main())
