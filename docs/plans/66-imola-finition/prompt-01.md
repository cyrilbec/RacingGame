# Prompt 01 — Base, worktree, inventaire et liaison de la chaîne

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-flore.md](contrat-flore.md).

- Préalable : `git fetch racinggame-github`. Si ni `main` ni `racinggame-github/main` ne contiennent `docs/plans/archives/65-daytona-finition` **et** `docs/plans/archives/67-vegetation-lieux` : `Bloqué (information manquante : les plans 65 et 67 sont-ils essayés en jeu et fusionnés dans main ?)`. Ne pas fusionner leurs branches. Vérifier que `tools/content/check_flore.py` et `tools/content/assetto_corsa/remap_species.py` existent et en noter l'interface dans « Acquis ».
- Base : fusionner dans la branche la plus avancée des deux. Préparer le worktree : `./tools/content/sync-assets.ps1`. Pas d'import Godot ni de chaîne (prompt 12).
- Inventaire : `inventory_glb.py` sur `content/stages/imola_2024`, sortie hors git indiquée au contrat-outils.
- Repères de route : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames <id> artifacts/road-uv/<id>/road_frames.json` pour `imola_2024`, `daytona`, `sebring`, `long_beach` et `road_atlanta` (les prompts 05, 07, 11 et 13 rejouent les autres sans `dotnet`).
- Liaison chaîne ↔ lot : Imola n'a pas de recette. Lire comment `tools/content/build_trackside.py` et `build-trackside.ps1` trouvent le lot et la lister dans « Acquis ». Si une recette minimale `recipes/imola_2024.json` (clé `"trackside"` seule) suffit sans modifier le résultat des autres circuits, la créer avec un lot vide valide `lots/imola_2024.json` ; sinon `Bloqué (échec : liaison de la chaîne sans recette)`.
- Constat du modèle : classer chaque matériau de l'inventaire par rôle (route, vibreur, herbe, mur, pneus, glissière, béton des stands, peinture, autre) et noter si le modèle contient des tribunes, bâtiments, arbres, ponts ou véhicules (nombre de nœuds et triangles).
- Repères du circuit : remplir « Repères du circuit » du contrat-outils (sens du tour, stations des virages nommés, voie des stands, bâtiments), une ligne par repère, d'après `road_frames.json` et les nœuds.
- Flore : relever les essences que le modèle de flore d'Imola (contrat-flore) exige et qui manquent au registre, et celles que le modèle porte déjà (cartes d'arbres) ; liste dans « Acquis ».
- Vérifier par grep les noms du tableau du contrat-outils et le corriger ; y noter les défauts parqués des archives 61, 62 et 65 qui touchent un de ces outils. Créer `fragments/` s'il manque.
- Contrôles : `python -I tools/check_plans.py` ; `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"` (échecs existants relevés) ; en-tête de `inventaire.tsv` conforme.
- Critère de sortie : commit de base, inventaire, rôles des matériaux, liaison de la chaîne, repères et échecs préexistants dans « Acquis ».
