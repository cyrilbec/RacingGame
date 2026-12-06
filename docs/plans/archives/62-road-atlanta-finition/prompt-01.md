# Prompt 01 — Base, worktree et inventaire

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Préalable : `git fetch racinggame-github`. Si ni `main` ni `racinggame-github/main` ne contiennent `docs/plans/archives/61-long-beach-finition` : `Bloqué (information manquante : le plan 61 est-il essayé en jeu et fusionné dans main ?)`. Ne pas fusionner sa branche.
- Base : fusionner dans la branche celle des deux qui contient l'archive (la plus avancée). Préparer le worktree : `./tools/content/sync-assets.ps1`. Pas d'import Godot ni de chaîne (prompt 12).
- Inventaire : lancer `inventory_glb.py` sur `content/stages/road_atlanta`, sortie hors git indiquée au contrat-outils.
- Repères de route : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames <id> artifacts/road-uv/<id>/road_frames.json` pour `road_atlanta`, `sebring` et `long_beach` (les prompts 05, 07, 11 et 13 rejouent les deux derniers sans `dotnet`).
- Virages : pour chaque `Tn` des nœuds `VISKRB.Tn`, `Tn_Skid*`, `Tn_Twal*`, la station médiane (inventaire, ou boîtes des nœuds du GLB) ; remplir « Repères des virages » du contrat-outils, une ligne par virage.
- Vérifier par grep les noms du tableau du contrat-outils (scripts, clés, objets, essences) et le corriger ; y noter les défauts parqués de l'archive 61 qui touchent un de ces outils.
- Créer le dossier `fragments/` du plan.
- Contrôles : `python -I tools/check_plans.py` ; `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"` (échecs existants relevés) ; en-tête de `inventaire.tsv` conforme.
- Critère de sortie : commit de base, inventaire, repères et échecs préexistants dans « Acquis ».
