"""Inscrit un circuit importé dans les listes du dépôt vérifiées par la porte C14.

    python -I tools/content/assetto_corsa/register_stage.py <id> [--log <sortie headless>] [--root <dépôt>]

Ajoute, sans jamais modifier une entrée existante : l'identifiant et le nombre de spéciales de
FrontiereRejeuScenarios, l'empreinte de JsonContextScenarios, une section dans content/stages/README.md.
L'empreinte est celle qu'affiche le scénario « json » : sans --log, le script le lance lui-même.
Une inscription déjà présente est laissée telle quelle. Rien n'est écrit si l'une des trois est impossible.
"""
import argparse
import json
import math
import os
import re
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent))
import audit_stage  # noqa: E402

FRONTIER = "src/RacingGame.Physics.Headless/FrontiereRejeuScenarios.cs"
CONTEXT = "tests/RacingGame.Frontend.Tests/Donnees/JsonContextScenarios.cs"
README = "content/stages/README.md"
README_ANCHOR = "## Importer un circuit Assetto Corsa"


def one(pattern, text, name):
    match = re.search(pattern, text)
    if not match:
        raise SystemExit(f"{name} : motif introuvable ({pattern})")
    return match


def frontier(text, stage_id):
    ids = one(r'StageIdsReference = "([^"]*)"', text, FRONTIER)
    names = ids.group(1).split("|")
    if stage_id in names:
        return text
    names = sorted(names + [stage_id])
    text = text[:ids.start(1)] + "|".join(names) + text[ids.end(1):]
    count = one(r"StageCountReference = (\d+)", text, FRONTIER)
    return text[:count.start(1)] + str(len(names)) + text[count.end(1):]


def headless_output(root):
    command = ["dotnet", "run", "--project", "src/RacingGame.Physics.Headless", "-c", "Release", "--",
               "--vehicles", "content/vehicles"]
    result = subprocess.run(command, cwd=root, env=dict(os.environ, RG_ONLY="json"), capture_output=True)
    return result.stdout + result.stderr


def context(text, stage_id, output):
    if f'["stage:{stage_id}"]' in text:
        return text
    found = re.search(rf"stage:{re.escape(stage_id)} : empreinte non inscrite, observ\S* ([0-9A-F]{{40,64}})",
                      output().decode("utf-8", errors="replace"))
    if not found:
        raise SystemExit(f"Empreinte de stage:{stage_id} absente de la sortie du scénario « json ».")
    start = one(r"Expected = new\(", text, CONTEXT).end()
    end = one(r"\r?\n    \};", text[start:], CONTEXT)
    newline = "\r\n" if end.group(0).startswith("\r") else "\n"
    position = start + end.start()
    return text[:position] + f'{newline}        ["stage:{stage_id}"] = "{found.group(1)}",' + text[position:]


def metres(value):
    return f"{value:,.0f}".replace(",", " ") + " m"


def section(root, stage_id):
    directory = root / "content/stages" / stage_id
    stage = json.loads((directory / "stage.json").read_text("utf-8-sig"))
    frames = json.loads((directory / stage["route"]).read_text("utf-8-sig"))["frames"]
    timing, route = stage["timing"], audit_stage.Route(frames)
    start, finish = timing["startStationMeters"], timing["finishStationMeters"]
    # Même critère que la porte C03d : portes de départ et d'arrivée au même endroit.
    gap = math.dist(route.at(start), route.at(finish))
    loop = gap < max(25.0, (finish - start) * .005)
    checkpoints = ", ".join(metres(v) for v in timing.get("checkpointsMeters", [])) or "aucun"
    lines = [f"## {stage['displayName']}", "",
             f"{'Circuit fermé' if loop else 'Spéciale'} de {metres(frames[-1]['station'])}. Départ à "
             f"{metres(timing['startStationMeters'])}, passages : {checkpoints}, arrivée à "
             f"{metres(timing['finishStationMeters'])}."]
    attribution = directory / "attribution.json"
    if attribution.is_file():
        author = json.loads(attribution.read_text("utf-8-sig")).get("author", "inconnu")
        lines[-1] += f" Auteur du mod : {author}, licence à vérifier ([attribution]({stage_id}/attribution.json))."
    else:
        lines[-1] += f" Données : `{stage_id}/`."
    if (root / "tools/content/assetto_corsa/recipes" / f"{stage_id}.json").is_file():
        lines += ["", f"Commande (depuis la racine du dépôt ; options dans la recette [{stage_id}.json]"
                  f"(../../tools/content/assetto_corsa/recipes/{stage_id}.json)) :", "", "```powershell",
                  f"./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe {stage_id} -ImportGodot", "```"]
    return lines


def readme(text, root, stage_id):
    if f"{stage_id}/" in text:
        return text
    newline = "\r\n" if "\r\n" in text else "\n"
    position = one(re.escape(README_ANCHOR), text, README).start()
    return text[:position] + newline.join(section(root, stage_id) + ["", ""]) + text[position:]


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("stage", help="identifiant du circuit")
    parser.add_argument("--root", type=Path, default=audit_stage.ROOT)
    parser.add_argument("--log", type=Path, help="sortie du headless déjà obtenue (sinon le scénario « json » est lancé)")
    args = parser.parse_args(argv)
    if not re.fullmatch(r"[a-z0-9_-]+", args.stage):
        raise SystemExit(f"Identifiant invalide : {args.stage}")
    if not (args.root / "content/stages" / args.stage / "stage.json").is_file():
        raise SystemExit(f"Circuit absent : content/stages/{args.stage}")
    output = args.log.read_bytes if args.log else lambda: headless_output(args.root)
    edits = {FRONTIER: lambda t: frontier(t, args.stage), CONTEXT: lambda t: context(t, args.stage, output),
             README: lambda t: readme(t, args.root, args.stage)}
    pending = {}
    for name, edit in edits.items():
        before = (args.root / name).read_bytes().decode("utf-8")
        after = edit(before)
        if after != before:
            pending[name] = after
    for name, text in pending.items():
        (args.root / name).write_bytes(text.encode("utf-8"))
        print(f"inscrit : {name}")
    audit = audit_stage.Audit({})
    audit_stage.check_registration(audit, args.root, args.stage)
    return 1 if audit.failed else 0


if __name__ == "__main__":
    sys.exit(main())
