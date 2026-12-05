# Prompt 10 — Règles et documentation

Modèle : Haiku, thinking medium (plusieurs fichiers, textes fournis)

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : `AGENTS.md`, `docs/regles-agents.md`, le README headless, `tools/README.md`, `rg-only-map.txt`, les skills et documents listés décrivent la nouvelle organisation, avec les textes de `contrat-regles.md`.
- Fichiers de départ : ceux de `contrat-regles.md` (sections et lignes données). Lire chaque section par plage avant de la modifier ; modifications ciblées, jamais de réécriture d'un fichier.
- Chiffres à reporter : durée murale de la suite et nombres de contrôles (suite, banc) des lignes « Acquis » de l'index (prompts 06 et 08).
- Ne pas toucher `CLAUDE.md` ni `.claude/settings.json`. `AGENTS.md` reste court : remplacer, ne pas empiler.
- Contrôles : `python -I tools/check_docs.py` ; `./tools/rg-only-from-diff.ps1 -Check` ; recherche de `RG_SHARD`, `hors lot parallel`, `contrôles isolés`, `RunIsolated` dans `AGENTS.md`, `docs/`, `tools/`, `src/`, `.claude/skills/` : plus aucune occurrence hors `docs/plans/`.
- Critère de sortie : contrôles verts, liste des fichiers modifiés dans le compte rendu.
