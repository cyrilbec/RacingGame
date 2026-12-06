# Prompt 01 — Base, worktree et inventaire

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Base : si `racinggame-github/main` (après `git fetch racinggame-github`) contient `docs/plans/archives/60-sebring-finition`, le fusionner dans la branche ; sinon fusionner la branche locale `feature/sebring-finition` (dernier commit, sans toucher à son worktree). Conflits : les résoudre.
- Préparer le worktree : `./tools/content/sync-assets.ps1`. Pas d'import Godot ni de chaîne (prompt 21).
- Inventaire unique pour la vague 1 : `tools/content/trackside/inventory_glb.py` lit `long_beach.glb` et écrit hors git `C:\Projets\RacingGame-ressources\references\long_beach\inventaire.tsv` : par matériau, nom, images (nom, taille, part de pixels blancs ≥ 250, alpha), maillages, triangles, composantes (nombre, dimensions médianes et étalement), boîte englobante, station et distance à l'axe (`route.json`). Le lancer, donner ses colonnes dans `contrat-outils.md`.
- Compléter `contrat-outils.md` avec les noms réels (lire les trois README qu'il cite) ; corriger ce qui diffère. Créer le dossier `fragments/` du plan.
- Contrôles : `python -I tools/check_plans.py` ; python -I -m unittest discover -s tools/content/trackside -p "test_*.py" ; `inventaire.tsv` relu : en-tête conforme à `contrat-outils.md`, aucune ligne vide.
- Critère de sortie : base fusionnée, inventaire écrit, contrat à jour ; commit de base dans « Acquis ».
