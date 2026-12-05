"""Comptes par famille de Long Beach : regles actuelles puis fragment p11, sur l'inventaire (python -I p11.comptes.py)."""
import collections, csv, json, pathlib, re, sys

here = pathlib.Path(__file__).resolve().parent
base = json.loads((here.parents[3] / "content/stages/long_beach/materials_look.json").read_text(encoding="utf-8"))
frag = json.loads((here / "p11.materials_look.json").read_text(encoding="utf-8"))
rules = [(r["family"], re.compile(r["match"])) for r in base["families"]]
rules += [(r["family"], re.compile(r["match"])) for r in frag["families"] if r not in base["families"]]
rows = csv.DictReader(open(r"C:\Projets\RacingGame-ressources\references\long_beach\inventaire.tsv", encoding="utf-8"), delimiter="\t")
found = collections.defaultdict(list)
for row in rows:
    family = next((f for f, m in rules if m.search(row["materiau"])), None)
    # Hors vitrage et grillage, le client ne convertit que les materiaux opaques.
    if family and (family in ("vitrage", "grillage") or row["alpha_mode"] == "OPAQUE"):
        found[family].append(row["materiau"])
counts = {f: len(v) for f, v in sorted(found.items())}
print(counts)
if "-v" in sys.argv:
    for f in ("vitrage", "toile", "tole", "beton", "crepi"):
        print(f, found[f])
expected = {'beton': 41, 'crepi': 202, 'metal': 13, 'pneus': 20, 'toile': 16, 'tole': 14, 'vitrage': 57}
sys.exit(0 if not expected or counts == expected else 1)
