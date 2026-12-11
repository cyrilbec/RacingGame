"""Contrôle la structure des plans de docs/plans/ (règles de docs/plans/README.md).

Usage : python -I tools/check_plans.py [--next-number]

--next-number : affiche le prochain numéro de plan libre (maximum des dossiers NN-… de
  docs/plans/ et docs/plans/archives/ sur toutes les branches locales et origin/main, plus un),
  sans rien contrôler. Faire `git fetch origin` avant.

- Plan actif : dossier docs/plans/NN-<chantier>/ avec index.md, contexte.md et un fichier
  prompt-NN.md par prompt. index.md porte la ligne « Orchestrateur » en tête, les « Règles
  communes » (5 lignes au plus), le prompt de lancement (2 lignes au plus) et la liste
  « ## Prompts » : « - [Prompt NN — Titre](prompt-NN.md) — À faire|Fait[ — note] ».
  Chaque prompt-NN.md commence par « # Prompt NN — Titre » (même titre que l'index) puis une
  ligne « Modèle ». Le statut n'existe que dans l'index.
- Chaque contrat-*.md
  est lié depuis l'index ; chaque ligne « Contrats à lire : » d'un prompt ne cite que des
  fichiers existants ; chaque contrat est cité par au moins un prompt ; prompt de 3 Ko au plus
  (avertissement).
- Contrats et code : identifiant en backticks (`Type`, `Type.Membre`) d'un contrat cité par un
  prompt « Fait », absent de src/*.cs : avertissement (noms de 4 lettres au moins).
- Coût : plan d'au moins 4 prompts dont plus de la moitié sont en Sonnet ou Opus sans
  justification entre parenthèses sur la ligne « Modèle » : avertissement.
- Ancien format (un seul fichier NN-<chantier>.md) : accepté avec un avertissement, contrôlé
  comme avant (titres « ## Prompt NN — Titre — statut » suivis d'une ligne « Modèle »).
- Archives (docs/plans/archives/) : ignorées, non contrôlées.

Sortie : une ligne par problème. Code de retour 1 s'il y a au moins une erreur.
"""

import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PLANS = ROOT / "docs" / "plans"
PROMPT_WARN_BYTES = 3072
CONTRATS_RE = re.compile(r"^Contrats à lire : (.+)$")
LINK_RE = re.compile(r"\]\(([^)]+\.md)\)")
IDENT_RE = re.compile(r"`([A-Z][A-Za-z0-9]*(?:\.[A-Za-z_][A-Za-z0-9_]*)?)`")

LEVELS = r"(low|medium|high|xhigh|max)"
MODELS = r"(Haiku|Sonnet|Opus)( \d\.\d)?"
DIR_RE = re.compile(r"^\d{2,3}-[a-z0-9-]+$")
FILE_RE = re.compile(r"^\d{2,3}-[a-z0-9-]+\.md$")
ORCH_RE = re.compile(rf"^Orchestrateur : ({MODELS}, thinking {LEVELS}|aucun\b.*)\s*$")
MODEL_RE = re.compile(rf"^Modèle : {MODELS}, thinking {LEVELS}\b")
LIST_RE = re.compile(r"^- \[Prompt (\d{2}) — (.+)\]\(prompt-(\d{2})\.md\) — (À faire|Fait)( — .+)?\s*$")
PROMPT_FILE_RE = re.compile(r"^prompt-(\d{2})\.md$")
PROMPT_TITLE_RE = re.compile(r"^# Prompt (\d{2}) — (.+?)\s*$")
OLD_PROMPT_RE = re.compile(r"^## Prompt (\d{2}) — (.+) — (À faire|Fait)\s*$")
ANY_PROMPT_RE = re.compile(r"^## Prompt (?!de lancement)")

errors = []
warnings = []


def rel(path):
    return path.relative_to(ROOT)


def err(path, line, msg):
    errors.append(f"ERREUR {rel(path)}:{line}: {msg}")


def warn(path, msg):
    warnings.append(f"AVERT {rel(path)}: {msg}")


def section(lines, title):
    """Lignes non vides de la section « ## title » (sous-titres compris), avec leur numéro."""
    out, inside = [], False
    for i, line in enumerate(lines, start=1):
        if line.startswith("## "):
            inside = line[3:].strip().startswith(title)
            continue
        if inside and line.strip():
            out.append((i, line))
    return out


def check_model_line(path, lines, start, num):
    j = start
    while j < len(lines) and not lines[j].strip():
        j += 1
    model_line = lines[j] if j < len(lines) else ""
    mm = MODEL_RE.match(model_line)
    if not mm:
        err(path, start, f"ligne « Modèle : <modèle>, thinking <niveau> » absente sous le prompt {num}")
        return None
    if mm.group(1) == "Opus" and "(" not in model_line:
        err(path, j + 1, f"Opus sans justification sur la ligne Modèle du prompt {num}")
    return mm.group(1), "(" in model_line


_SOURCE_TOKENS = None


def source_tokens():
    """Mots (identifiants) présents dans les .cs de src/, calculés une fois."""
    global _SOURCE_TOKENS
    if _SOURCE_TOKENS is None:
        _SOURCE_TOKENS = set()
        for f in (ROOT / "src").rglob("*.cs"):
            if {"bin", "obj"} & set(f.parts):
                continue
            text = f.read_text(encoding="utf-8", errors="ignore")
            _SOURCE_TOKENS.update(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", text))
    return _SOURCE_TOKENS


def check_contract_identifiers(path, listed, files):
    """Avertit si un identifiant d'un contrat cité par un prompt « Fait » est absent de src/."""
    seen = set()
    for num, (_, _, status) in listed.items():
        if status != "Fait" or num not in files:
            continue
        for pl in files[num].read_text(encoding="utf-8").splitlines():
            cm = CONTRATS_RE.match(pl)
            if not cm:
                continue
            for target in LINK_RE.findall(cm.group(1)):
                contract = path / target
                if not contract.exists() or contract in seen:
                    continue
                seen.add(contract)
                for tok in IDENT_RE.findall(contract.read_text(encoding="utf-8")):
                    name = tok.split(".")[-1]
                    if len(name) >= 4 and name not in source_tokens():
                        warn(contract, f"identifiant « {tok} » absent de src/ (prompt {num} « Fait ») : renommé, ou prévu plus tard ?")


def register_number(path, name, numbers):
    m = re.match(r"^(\d{2,3})-", name)
    if m:
        if m.group(1) in numbers:
            err(path, 1, f"numéro de plan {m.group(1)} déjà utilisé par {numbers[m.group(1)].name}")
        numbers[m.group(1)] = path


def check_dir(path, archived, numbers):
    if not DIR_RE.match(path.name):
        err(path, 1, "nom attendu NN-<chantier> (deux ou trois chiffres, minuscules, sans espaces)")
    register_number(path, path.name, numbers)
    index = path / "index.md"
    if not index.exists():
        err(path, 1, "index.md absent")
        return
    lines = index.read_text(encoding="utf-8").splitlines()
    if not (path / "contexte.md").exists():
        warn(path, "contexte.md absent")

    if not archived:
        if not any(ORCH_RE.match(l) for l in lines[:5]):
            err(index, 1, "ligne « Orchestrateur : <modèle>, thinking <niveau> » ou « Orchestrateur : aucun » absente en tête")
        rules = [l for l in section(lines, "Règles communes") if l[1].startswith("- ")]
        if len(rules) > 5:
            err(index, rules[0][0], f"règles communes : {len(rules)} lignes, 5 au plus")
        launch = section(lines, "Prompt de lancement")
        if len(launch) > 2:
            err(index, launch[0][0], f"prompt de lancement : {len(launch)} lignes, 2 au plus")
    for i, line in enumerate(lines, start=1):
        if ANY_PROMPT_RE.match(line):
            err(index, i, "prompt rédigé dans l'index : il va dans prompt-NN.md")

    if not archived:
        index_text = "\n".join(lines)
        for extra in sorted(path.glob("contrat-*.md")):
            if f"]({extra.name})" not in index_text:
                err(extra, 1, "fichier non lié depuis index.md")

    listed = {}
    order, deps = [], {}
    for i, line in section(lines, "Prompts"):
        m = LIST_RE.match(line)
        if not m:
            err(index, i, "entrée mal formée (attendu : « - [Prompt NN — Titre](prompt-NN.md) — À faire|Fait[ — note] »)")
            continue
        num, title, file_num, status = m.group(1), m.group(2), m.group(3), m.group(4)
        if num != file_num:
            err(index, i, f"prompt {num} lié à prompt-{file_num}.md")
        if num in listed:
            err(index, i, f"numéro de prompt {num} déjà listé (ligne {listed[num][0]})")
        listed[num] = (i, title, status)
        order.append(num)
        dm = re.search(r"dépend de ([\d, ]+)", m.group(5) or "")
        deps[num] = (i, re.findall(r"\d{2}", dm.group(1)) if dm else [])
        if archived and status == "À faire":
            err(index, i, "prompt « À faire » dans une archive : plan archivé partiellement fait")

    cited = set()
    files = {}
    models = []
    for f in sorted(path.glob("prompt-*.md")):
        m = PROMPT_FILE_RE.match(f.name)
        if not m:
            err(f, 1, "nom attendu prompt-NN.md")
            continue
        files[m.group(1)] = f
    for num, (i, title, _) in listed.items():
        f = files.get(num)
        if f is None:
            err(index, i, f"prompt-{num}.md absent")
            continue
        plines = f.read_text(encoding="utf-8").splitlines()
        m = PROMPT_TITLE_RE.match(plines[0] if plines else "")
        if not m or m.group(1) != num:
            err(f, 1, f"titre attendu « # Prompt {num} — Titre »")
        elif m.group(2) != title:
            err(f, 1, f"titre différent de l'index (« {title} »)")
        if not archived:
            models.append(check_model_line(f, plines, 1, num))
            if f.stat().st_size > PROMPT_WARN_BYTES:
                warn(f, f"prompt de {f.stat().st_size} octets (> {PROMPT_WARN_BYTES}) : sortir les valeurs dans un contrat ou le scinder")
            for k, pl in enumerate(plines, start=1):
                cm = CONTRATS_RE.match(pl)
                if not cm:
                    continue
                for target in LINK_RE.findall(cm.group(1)):
                    cited.add((f.parent / target).resolve())
                    if not (f.parent / target).exists():
                        err(f, k, f"contrat cité introuvable : {target}")
    if not archived:
        for c in sorted(path.glob("contrat-*.md")):
            if c.resolve() not in cited:
                err(c, 1, "contrat cité par aucun prompt (ligne « Contrats à lire : »)")
    for num, f in files.items():
        if num not in listed:
            err(f, 1, "prompt absent de la liste « ## Prompts » de l'index")

    if not archived:
        if not listed:
            err(index, 1, "liste « ## Prompts » vide ou absente")
        elif all(s == "Fait" for _, _, s in listed.values()):
            warn(path, "tous les prompts sont « Fait » : prêt à archiver (checklist de fin de plan)")
    if not archived:
        heavy = sum(1 for m in models if m and m[0] != "Haiku" and not m[1])
        if len(models) >= 4 and heavy * 2 > len(models):
            warn(path, f"{heavy}/{len(models)} prompts en Sonnet/Opus sans justification : contrat complet et fichiers de départ pour descendre en Haiku, ou justifier entre parenthèses")
        check_contract_identifiers(path, listed, files)
        for num, (i, ds) in deps.items():
            for d in ds:
                if d not in listed:
                    err(index, i, f"prompt {num} dépend de {d}, absent de la liste")
                elif order.index(d) > order.index(num):
                    err(index, i, f"prompt {num} dépend de {d}, listé après lui")
        acquis = [l for _, l in section(lines, "Acquis")]
        for num, (_, _, status) in listed.items():
            if status == "Fait" and not any(re.match(rf"^- Prompt {num}\b", l) for l in acquis):
                err(index, listed[num][0], f"prompt {num} « Fait » sans ligne « - Prompt {num} : » dans « Acquis »")


def check_file(path, archived, numbers):
    lines = path.read_text(encoding="utf-8").splitlines()
    if not FILE_RE.match(path.name):
        err(path, 1, "nom attendu NN-<chantier>.md (deux ou trois chiffres, minuscules, sans espaces)")
    register_number(path, path.name, numbers)
    if archived:
        for i, line in enumerate(lines, start=1):
            m = OLD_PROMPT_RE.match(line)
            if m and m.group(3) == "À faire":
                err(path, i, "prompt « À faire » dans une archive : plan archivé partiellement fait")
        return

    warn(path, "ancien format en un seul fichier : passer au dossier NN-<chantier>/ (AGENTS.md)")
    if not any(ORCH_RE.match(l) for l in lines[:5]):
        err(path, 1, "ligne « Orchestrateur » absente en tête")
    seen = {}
    for i, line in enumerate(lines, start=1):
        if not ANY_PROMPT_RE.match(line):
            continue
        m = OLD_PROMPT_RE.match(line)
        if not m:
            err(path, i, "titre de prompt mal formé (attendu : « ## Prompt NN — Titre — À faire » ou « Fait »)")
            continue
        if m.group(1) in seen:
            err(path, i, f"numéro de prompt {m.group(1)} déjà utilisé (ligne {seen[m.group(1)]})")
        seen[m.group(1)] = i
        check_model_line(path, lines, i, m.group(1))


def next_number():
    def git(*args):
        return subprocess.run(["git", "-C", str(ROOT), *args], capture_output=True, text=True, encoding="utf-8").stdout.split()
    refs = git("for-each-ref", "--format=%(refname:short)", "refs/heads") + ["origin/main"]
    best = 0
    for ref in refs:
        for name in git("ls-tree", "--name-only", ref, "docs/plans/", "docs/plans/archives/"):
            m = re.match(r"^(\d{2,3})-", name.rsplit("/", 1)[-1])
            if m:
                best = max(best, int(m.group(1)))
    print(f"{best + 1:02d}")
    return 0


def main():
    if "--next-number" in sys.argv[1:]:
        return next_number()
    numbers = {}
    active_dirs = sorted(p for p in PLANS.iterdir() if p.is_dir() and p.name not in ("archives", "_modele", "etudes"))
    active_files = sorted(PLANS.glob("[0-9]*.md"))
    for p in active_dirs:
        check_dir(p, archived=False, numbers=numbers)
    for p in active_files:
        check_file(p, archived=False, numbers=numbers)

    for line in warnings + errors:
        print(line)
    print(f"{len(active_dirs) + len(active_files)} plan(s) actif(s) : "
          f"{len(errors)} erreur(s), {len(warnings)} avertissement(s).")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
