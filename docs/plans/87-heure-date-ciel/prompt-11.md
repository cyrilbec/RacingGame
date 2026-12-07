# Prompt 11 — Import de circuit : données de site

Modèle : Haiku, thinking low

Contrats à lire : [contrat-site.md](contrat-site.md).

- Objectif : le skill `import-circuit` produit `site.json` pour tout nouveau circuit.
- Fichiers : `.claude/skills/import-circuit/SKILL.md` (ajouter une étape après la génération de `route.json` : `python -I tools/content/site_orientation.py --stage <id> --write`, puis `python -I tools/content/check_site.py` dans les portes automatiques) ; `content/stages/README.md` ou le README du format des spéciales s'il existe (`git grep -ln "vegetation.json" -- content/*.md docs/*.md`, une recherche) : une ligne pour `site.json`.
- Rappeler dans le skill qu'un circuit sans `site.json` reste en rendu « Actuel ».
- Scénarios : aucun ; `python -I tools/content/check_site.py` rend 0.
- Critère de sortie : skill et README à jour.
