# Prompt 09 — Rejeu après réimport

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-glb.md](contrat-glb.md).

- Objectif : un réimport de Sebring refait le travail seul.
- `tools/content/assetto_corsa/recipes/sebring.json` : clé `"trackside": "../trackside/lots/sebring.json"` (chemin relatif au dossier `assetto_corsa`, comme `vegetation`).
- `import-ac-track.ps1` : lire la clé (près de `$data.vegetation`, ~90) ; étape `bord` avant l'étape `cuisson` (~212), qui exécute `build_kerbs.py` puis `build-trackside.ps1 -Stage <id> -SkipGodot` ; étape `cuisson` inchangée (elle recuit sans dommage). Ajouter `kerbs.json` et `trackside.json` aux fichiers mis de côté (`$keep`, ~153).
- `check_recipes.py` : accepter la clé.
- Documentation : `tools/content/trackside/README.md` (commandes, formats par lien vers les sources) ; une ligne dans la section Sebring de `content/stages/README.md` ; une ligne dans `tools/README.md`.
- Ne pas lancer l'import complet (mod absent ou trop long) : vérifier la syntaxe du script par `[ScriptBlock]::Create((Get-Content -Raw …))`, puis `python -I tools/content/assetto_corsa/check_recipes.py --help`, `python -I tools/check_docs.py` et `build-trackside.ps1 -Stage imola_2024` (sans lot : code 0, rien de modifié).
- Critère de sortie : contrôles verts ; réimport réel inscrit comme non vérifié dans le compte rendu.
