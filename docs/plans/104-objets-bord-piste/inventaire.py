"""Compte les instances de décor et les données de collision sans ouvrir les ressources binaires."""
from collections import Counter
import json
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


root = Path(__file__).resolve().parents[3] / "content" / "stages"
for directory in sorted(root.iterdir()):
    if not directory.is_dir():
        continue
    print(directory.name)
    manifest = directory / "stage.json"
    if not manifest.is_file():
        print("  stage.json absent")
        continue
    stage = read(manifest)
    for filename in ("trackside.json", "dressing.json"):
        path = directory / filename
        if not path.is_file():
            print(f"  {filename} absent")
            continue
        instances = read(path)["instances"]
        counts = Counter(item["asset"] for item in instances)
        fields = sorted({key for item in instances for key in item})
        print(f"  {filename} ({len(instances)})", dict(sorted(counts.items())), fields)
    for key in ("obstacles", "scenery"):
        if key not in stage:
            print(f"  {key} absent du manifeste")
            continue
        items = read(directory / stage[key])
        layouts = Counter(tuple(sorted(item)) for item in items)
        print(f"  {stage[key]} ({len(items)})", dict(layouts))
