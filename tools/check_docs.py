"""Contrôle les documents Markdown du dépôt (liens, ancres, chemins, symboles, historique).

Usage : python -I tools/check_docs.py [--root <dépôt>]

- Erreurs (bloquantes) : lien, ancre, chemin, symbole, fichier-ligne, titre-historique.
- Avertissements : section (plus de 800 mots entre deux titres), ligne (plus de 150 mots),
  historique (plus de 5 marqueurs de changement dans un fichier).
- Analysé : les .md du dépôt, sauf docs/plans/, ressources/, fmod/, Godot_exe/, artifacts/, .vs/,
  .git/, .claude/ et les dossiers bin/, obj/, .godot/ à toute profondeur. Blocs ``` ignorés.
- Symboles : mots (identifiants) des fichiers de src/ et tools/ (voir contrat-check-docs.md).
- Exceptions : tools/check_docs_exceptions.txt, une ligne « <code> <motif> » (motif = sous-chaîne
  du jeton), précédée d'un commentaire qui donne la raison. Ligne mal formée : code de retour 2.

Sortie : une ligne par problème (ERREUR / AVERT), puis les totaux par code.
Code de retour 1 s'il y a au moins une erreur, 0 sinon.
"""

import os
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
EXCLUDED_TOP = {"ressources", "fmod", "Godot_exe", "artifacts", ".vs", ".git", ".claude"}
EXCLUDED_ANY = {"bin", "obj", ".godot"}
EXCLUDED_PREFIX = ("docs", "plans")
CODE_DIRS = ("src", "tools")
CODE_EXT = (".cs", ".cpp", ".h", ".ush", ".ini", ".gd", ".gdshader", ".json", ".ps1", ".py", ".tscn", ".tres", ".csproj", ".props")
CODE_MAX_BYTES = 3 * 1024 * 1024
PATH_EXT = (".cs", ".md", ".json", ".ps1", ".py", ".gd", ".gdshader", ".tscn", ".txt", ".csproj")
FILE_LINE_RE = re.compile(r"[\w.-]+\.(?:cs|gd|gdshader|ps1|py):\d+")
LINK_RE = re.compile(r"\[[^\]]*\]\(([^)]+)\)")
SPAN_RE = re.compile(r"`([^`]+)`")
SYMBOL_RE = re.compile(r"[A-Z][A-Za-z0-9]*[A-Z][A-Za-z0-9]*(?:\.[A-Za-z_][A-Za-z0-9_]*)*")
HEADING_RE = re.compile(r"^(#{1,6})\s+(.*\S)\s*$")
HISTORY_TITLE_RE = re.compile(r"(?i)\b(?:plan|prompt)\s+\d+")
MARKER_RE = re.compile(
    r"(?i)\b(?:plan|prompt)\s+\d+|\bretiré(?:e|s|es)?\b|\bsupprimé(?:e|s|es)?\b"
    r"|désormais|n'est plus|ne sont plus|\b\d{4}-\d{2}-\d{2}\b"
)
DATE_RE = re.compile(r"\d{4}-\d{2}-\d{2}")
EXC_CODES = {"lien", "ancre", "chemin", "symbole", "fichier-ligne", "titre-historique",
             "section", "ligne", "historique"}
ERROR_CODES = ("lien", "ancre", "chemin", "symbole", "fichier-ligne", "titre-historique")
WARN_CODES = ("section", "ligne", "historique")
SECTION_MAX_WORDS = 800
LINE_MAX_WORDS = 150
HISTORY_MAX_MARKERS = 5


class ExceptionFileError(ValueError):
    pass


def read(path):
    return path.read_text(encoding="utf-8", errors="replace")


def rel(path, root):
    return path.relative_to(root).as_posix()


def exists(path):
    try:
        return path.exists()
    except (OSError, ValueError):
        return False


def excluded(parts):
    if not parts:
        return False
    if parts[0] in EXCLUDED_TOP or tuple(parts[:2]) == EXCLUDED_PREFIX:
        return True
    return any(p in EXCLUDED_ANY for p in parts)


def walk_files(root, start=None):
    """Fichiers sous start (défaut : root), dossiers exclus élagués."""
    start = start or root
    for dirpath, dirnames, filenames in os.walk(start):
        parts = Path(dirpath).relative_to(root).parts
        # Jonctions (projet Godot -> content/) : alias déjà parcouru sous content/, jamais suivi.
        dirnames[:] = [d for d in dirnames if not excluded(parts + (d,))
                       and not os.path.isjunction(Path(dirpath) / d)
                       and not os.path.islink(Path(dirpath) / d)]
        for name in filenames:
            yield Path(dirpath) / name


def collect_markdown(root):
    return sorted((p for p in walk_files(root) if p.suffix == ".md"),
                  key=lambda p: rel(p, root))


def collect_code_words(root):
    words = set()
    for base in CODE_DIRS:
        for path in walk_files(root, root / base):
            if path.suffix in CODE_EXT and path.stat().st_size < CODE_MAX_BYTES:
                words.update(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", read(path)))
            words.add(path.stem)
    return words


def prose_lines(text):
    """(numéro, texte) des lignes hors blocs de code ```."""
    out, fenced = [], False
    for i, line in enumerate(text.splitlines(), start=1):
        if line.lstrip().startswith("```"):
            fenced = not fenced
            continue
        if not fenced:
            out.append((i, line))
    return out


def slug(title):
    text = title.replace("`", "").lower()
    kept = "".join(c for c in text if c.isalnum() or c in " -_")
    return kept.replace(" ", "-")


def anchors(md_text):
    seen, out = {}, set()
    for _, line in prose_lines(md_text):
        m = HEADING_RE.match(line)
        if not m:
            continue
        base = slug(m.group(2))
        n = seen.get(base, 0)
        out.add(base if n == 0 else f"{base}-{n}")
        seen[base] = n + 1
    return out


def load_exceptions(root):
    path = root / "tools" / "check_docs_exceptions.txt"
    items = []
    if not exists(path):
        return items
    for n, raw in enumerate(read(path).splitlines(), start=1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split(" ", 1)
        if len(parts) != 2 or parts[0] not in EXC_CODES or not parts[1].strip():
            raise ExceptionFileError(
                f"tools/check_docs_exceptions.txt:{n} : ligne mal formée « {raw} » "
                f"(attendu : <code> <motif>)")
        items.append((parts[0], parts[1].strip()))
    return items


class Context:
    def __init__(self, root):
        self.root = root
        self.names = {p.name for p in walk_files(root, root)}
        self.words = collect_code_words(root)
        self.exceptions = load_exceptions(root)
        self._anchors = {}

    def excepted(self, code, jeton):
        return any(c == code and m in jeton for c, m in self.exceptions)

    def anchors_of(self, md):
        if md not in self._anchors:
            self._anchors[md] = anchors(read(md)) if exists(md) else set()
        return self._anchors[md]


def check_file(path, ctx):
    """Liste de (niveau, ligne, code, détail) pour un fichier."""
    found = []
    text = read(path)
    prose = prose_lines(text)
    root = ctx.root

    def err(n, code, detail, jeton):
        if not ctx.excepted(code, jeton):
            found.append(("ERREUR", n, code, detail))

    def warn(n, code, detail, jeton):
        if not ctx.excepted(code, jeton):
            found.append(("AVERT", n, code, detail))

    def check_link(n, target):
        if not target or target.startswith(("http:", "https:", "mailto:")):
            return
        file_part, _, anchor = target.partition("#")
        if file_part:
            dest = path.parent / file_part
            if not exists(dest):
                err(n, "lien", f"cible introuvable : {target}", target)
                return
        else:
            dest = path
        if anchor and dest.suffix == ".md" and anchor not in ctx.anchors_of(dest):
            err(n, "ancre", f"ancre « #{anchor} » absente de {rel(dest, root)}", target)

    def check_span(n, token):
        if token.endswith(PATH_EXT) and not any(c in token for c in " *<"):
            name = re.split(r"[\\/]", token)[-1]
            found_path = (exists(path.parent / token) or exists(root / token)
                          or exists(root / "src" / token) or name in ctx.names)
            if not found_path:
                err(n, "chemin", f"fichier introuvable : {token}", token)
            return
        if SYMBOL_RE.fullmatch(token) and not token.endswith(CODE_EXT + PATH_EXT):
            missing = [p for p in token.split(".") if p not in ctx.words]
            if missing:
                err(n, "symbole", f"« {token} » absent du code de référence", token)

    for n, line in prose:
        for m in LINK_RE.finditer(line):
            parts = m.group(1).split()
            check_link(n, parts[0] if parts else "")
        if HEADING_RE.match(line) and HISTORY_TITLE_RE.search(line):
            err(n, "titre-historique", f"titre historique : {line.strip()}", line)
        for m in FILE_LINE_RE.finditer(line):
            err(n, "fichier-ligne", f"« {m.group(0)} » : citer le symbole, pas la ligne", m.group(0))
        for m in SPAN_RE.finditer(line):
            check_span(n, m.group(1))

    # Sections : mots entre deux titres.
    sections = [("(début)", 1, [])]
    for n, line in prose:
        m = HEADING_RE.match(line)
        if m:
            sections.append((m.group(2), n, []))
        else:
            sections[-1][2].append(line)
    for title, n, lines in sections:
        words = sum(len(l.split()) for l in lines)
        if words > SECTION_MAX_WORDS:
            warn(n, "section", f"« {title} » : {words} mots ({SECTION_MAX_WORDS} au plus)", title)

    # Lignes longues.
    for n, line in prose:
        words = len(line.split())
        if words > LINE_MAX_WORDS:
            warn(n, "ligne", f"{words} mots ({LINE_MAX_WORDS} au plus)", line)

    # Marqueurs d'historique (dates ignorées dans les titres).
    markers = []
    for n, line in prose:
        scan = DATE_RE.sub("", line) if HEADING_RE.match(line) else line
        markers.extend((n, m.group(0)) for m in MARKER_RE.finditer(scan))
    if len(markers) > HISTORY_MAX_MARKERS:
        listed = ", ".join(sorted({m for _, m in markers}))
        warn(markers[0][0], "historique",
             f"{len(markers)} marqueurs de changement ({HISTORY_MAX_MARKERS} au plus) : {listed}",
             " ".join(m for _, m in markers))
    return found


def main(argv):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    root = ROOT
    if argv:
        if len(argv) != 2 or argv[0] != "--root":
            print("Usage : python -I tools/check_docs.py [--root <dépôt>]")
            return 2
        root = Path(argv[1]).resolve()
    try:
        ctx = Context(root)
    except ExceptionFileError as e:
        print(f"ERREUR {e}")
        return 2

    findings = []
    for md in collect_markdown(root):
        for level, n, code, detail in check_file(md, ctx):
            findings.append((level, f"{rel(md, root)}:{n}", code, detail))
    for level, where, code, detail in findings:
        print(f"{level} {where} {code} {detail}")

    counts = {c: 0 for c in ERROR_CODES + WARN_CODES}
    for _, _, code, _ in findings:
        counts[code] += 1
    nerr = sum(1 for f in findings if f[0] == "ERREUR")
    nwarn = len(findings) - nerr
    print(f"Total : {nerr} erreur(s), {nwarn} avertissement(s).")
    print("Par code : " + ", ".join(f"{c} {counts[c]}" for c in ERROR_CODES + WARN_CODES))
    return 1 if nerr else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
