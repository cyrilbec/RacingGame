# Prompt 01 — Base, worktree et inventaire

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Préalable : `git fetch racinggame-github`. Si ni `main` ni `racinggame-github/main` ne contiennent `docs/plans/archives/61-long-beach-finition` **et** `docs/plans/archives/62-road-atlanta-finition` : `Bloqué (information manquante : les plans 61 et 62 sont-ils essayés en jeu et fusionnés dans main ?)`. Ne pas fusionner leurs branches.
- Base : fusionner dans la branche la plus avancée des deux. Préparer le worktree : `./tools/content/sync-assets.ps1`. Pas d'import Godot ni de chaîne (prompt 12).
- Inventaire : lancer `inventory_glb.py` sur `content/stages/daytona`, sortie hors git indiquée au contrat-outils.
- Repères de route : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames <id> artifacts/road-uv/<id>/road_frames.json` pour `daytona`, `sebring`, `long_beach` et `road_atlanta` (les prompts 05, 07, 11 et 13 rejouent les trois derniers sans `dotnet`).
- Repères du circuit : stations des virages et du banking (nœuds `obj_dayt_turn_arrow_001*`, `marshalls`, `RUNOFFEDGE`, `1KERB_beton`), de la voie des stands (`1PITLANE`), du tunnel (`obj_dayt_tunnel_001`) et des tribunes (`bldg_dayt_grandstand*`, `rising_grandstand*`) ; remplir « Repères du circuit » du contrat-outils, une ligne par repère.
- Vérifier par grep les noms du tableau du contrat-outils (scripts, clés, objets, essences) et le corriger ; y noter les défauts parqués des archives 61 et 62 qui touchent un de ces outils.
- Créer le dossier `fragments/` du plan s'il manque.
- Contrôles : `python -I tools/check_plans.py` ; `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"` (échecs existants relevés) ; en-tête de `inventaire.tsv` conforme.
- Critère de sortie : commit de base, inventaire, repères et échecs préexistants dans « Acquis ».
