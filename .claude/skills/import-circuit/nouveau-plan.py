"""Instancie le plan d'import d'un circuit depuis modele-plan/ dans docs/plans/NN-import-<id>/.

    python -I .claude/skills/import-circuit/nouveau-plan.py --root <worktree> --id <id> --track <dossier du mod> [--layout <nom>]
"""
import argparse
import re
import subprocess
import sys
from pathlib import Path

TEMPLATE = Path(__file__).resolve().parent / "modele-plan"


def git(root, *arguments):
    return subprocess.run(["git", "-C", str(root), *arguments], capture_output=True, text=True,
                          encoding="utf-8", check=True).stdout


def next_number(root):
    """Plus grand numéro de plan sur toutes les branches locales et distantes, archives comprises, plus un."""
    numbers = [0]
    refs = git(root, "for-each-ref", "--format=%(refname)", "refs/heads", "refs/remotes").split()
    for ref in refs:
        names = git(root, "ls-tree", "--name-only", ref, "docs/plans/", "docs/plans/archives/").split()
        numbers += [int(m.group(1)) for m in (re.search(r"/(\d{2,3})-[^/]*$", n) for n in names) if m]
    for folder in (root / "docs/plans", root / "docs/plans/archives"):
        if folder.is_dir():
            numbers += [int(p.name.split("-")[0]) for p in folder.iterdir() if re.match(r"\d{2,3}-", p.name)]
    return max(numbers) + 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--id", required=True)
    parser.add_argument("--track", type=Path, required=True)
    parser.add_argument("--layout", default="")
    args = parser.parse_args()
    root, track = args.root.resolve(), args.track.resolve()
    if not re.fullmatch(r"[a-z0-9_]+", args.id):
        raise SystemExit("Identifiant : minuscules, chiffres et _ seulement.")
    if not track.is_dir():
        raise SystemExit(f"Mod absent : {track}")
    if (root / "content/stages" / args.id / "stage.json").is_file():
        raise SystemExit(f"content/stages/{args.id} existe déjà.")
    plans = root / "docs/plans"
    existing = sorted(plans.glob(f"[0-9][0-9]-import-{args.id.replace('_', '-')}"))
    if existing:
        raise SystemExit(f"Plan déjà créé : {existing[0]} (reprendre avec /import-circuit --reprendre {args.id})")
    number = f"{next_number(root):02d}"
    destination = plans / f"{number}-import-{args.id.replace('_', '-')}"
    values = {"{NN}": number, "{ID}": args.id, "{TRACK}": str(track), "{PLAN}": destination.name,
              "{LAYOUT}": args.layout or "au choix de l'inventaire"}
    destination.mkdir(parents=True)
    for source in sorted(TEMPLATE.glob("*.md")):
        text = source.read_text("utf-8")
        for key, value in values.items():
            text = text.replace(key, value)
        (destination / source.name).write_text(text, encoding="utf-8", newline="\n")
    print(destination.relative_to(root).as_posix())


if __name__ == "__main__":
    sys.exit(main())
