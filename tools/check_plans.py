"""Contrôle la structure des plans de docs/plans/ (règles de AGENTS.md, section « Plans »).

Usage : python -I tools/check_plans.py

- Plans actifs (docs/plans/NN-<chantier>.md) : ligne « Orchestrateur » en tête ; chaque
  « ## Prompt NN — Titre — statut » a un numéro unique, un statut « À faire » ou « Fait »,
  et une ligne « Modèle » juste après. Un plan sans prompt numéroté (plan à lots) reçoit
  un avertissement, sa structure n'est pas contrôlée.
- Archives (docs/plans/archives/) : mêmes noms et numéros uniques ; aucun prompt « À faire ».
  Les archives antérieures à la règle « Orchestrateur » ne sont pas contrôlées sur ce point.

Sortie : une ligne par problème. Code de retour 1 s'il y a au moins une erreur.
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PLANS = ROOT / "docs" / "plans"
ARCHIVES = PLANS / "archives"

NAME_RE = re.compile(r"^\d{2}-[a-z0-9-]+\.md$")
ORCH_RE = re.compile(r"^Orchestrateur : (Haiku|Sonnet|Opus)( \d\.\d)?, thinking (low|medium|high|xhigh|max)\s*$")
PROMPT_RE = re.compile(r"^## Prompt (\d{2}) — (.+) — (À faire|Fait)\s*$")
ANY_PROMPT_RE = re.compile(r"^## Prompt (?!de lancement)")
MODEL_RE = re.compile(r"^Modèle : (Haiku|Sonnet|Opus)( \d\.\d)?, thinking (low|medium|high|xhigh|max)\b")

errors = []
warnings = []


def err(path, line, msg):
    errors.append(f"ERREUR {path.relative_to(ROOT)}:{line}: {msg}")


def warn(path, msg):
    warnings.append(f"AVERT {path.relative_to(ROOT)}: {msg}")


def check_file(path, archived, numbers):
    lines = path.read_text(encoding="utf-8").splitlines()
    if not NAME_RE.match(path.name):
        err(path, 1, "nom attendu NN-<chantier>.md (deux chiffres, minuscules, sans espaces)")
    m = re.match(r"^(\d{2})-", path.name)
    if m:
        if m.group(1) in numbers:
            err(path, 1, f"numéro de plan {m.group(1)} déjà utilisé par {numbers[m.group(1)].name}")
        numbers[m.group(1)] = path

    if not archived and not any(ORCH_RE.match(l) for l in lines[:5]):
        err(path, 1, "ligne « Orchestrateur : <modèle>, thinking <niveau> » absente en tête")

    prompt_numbers = {}
    for i, line in enumerate(lines, start=1):
        if not ANY_PROMPT_RE.match(line):
            continue
        m = PROMPT_RE.match(line)
        if not m:
            err(path, i, "titre de prompt mal formé (attendu : « ## Prompt NN — Titre — À faire » ou « Fait »)")
            continue
        num, status = m.group(1), m.group(3)
        if num in prompt_numbers:
            err(path, i, f"numéro de prompt {num} déjà utilisé (ligne {prompt_numbers[num]})")
        prompt_numbers[num] = i
        if archived:
            if status == "À faire":
                err(path, i, "prompt « À faire » dans une archive : plan archivé partiellement fait")
            continue
        j = i
        while j < len(lines) and not lines[j].strip():
            j += 1
        model_line = lines[j] if j < len(lines) else ""
        mm = MODEL_RE.match(model_line)
        if not mm:
            err(path, i, f"ligne « Modèle : <modèle>, thinking <niveau> » absente sous le prompt {num}")
        elif mm.group(1) == "Opus" and "(" not in model_line:
            err(path, j + 1, f"Opus sans justification sur la ligne Modèle du prompt {num}")

    if not archived and not prompt_numbers:
        warn(path, "aucun prompt numéroté (plan à lots) : structure des prompts non contrôlée")
    if not archived and prompt_numbers and all(
        PROMPT_RE.match(l).group(3) == "Fait" for l in lines if PROMPT_RE.match(l)
    ):
        warn(path, "tous les prompts sont « Fait » : prêt à archiver (checklist de fin de plan)")


def main():
    numbers = {}
    active = sorted(p for p in PLANS.glob("*.md") if p.name != "_modele.md")
    archived = sorted(ARCHIVES.glob("*.md"))
    for p in active:
        check_file(p, archived=False, numbers=numbers)
    for p in archived:
        check_file(p, archived=True, numbers=numbers)

    for line in warnings + errors:
        print(line)
    print(f"{len(active)} plan(s) actif(s), {len(archived)} archive(s) : "
          f"{len(errors)} erreur(s), {len(warnings)} avertissement(s).")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
