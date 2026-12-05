# Prompt 01 — Socle feuillu et contrôle végétation

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-procede.md](contrat-procede.md).

- Objectif : rendre `hd_tree.py` et `hd_textures.py` utilisables par un autre feuillu, sans changer `live_oak`. Pas de nouvelle essence.
- Avant de modifier : lancer deux fois `build-vegetation.ps1 -Species live_oak -NoPreview -NoImpostor`, relever les empreintes SHA-256 de `content/vegetation/live_oak/*.png` et `*.glb` et les lignes `triangles`. Les fichiers stables entre les deux passes sont l'oracle.
- Toute valeur propre au chêne devient une clé de `PARAMS`, la valeur actuelle servant de défaut : anneaux, contreforts et racines de `trunk` ; centre et rayons de `Crown` ; matériaux de `make_materials` ; dans `hd_textures` : taille, forme, palettes et part de revers des feuilles, cellules et teintes de l'écorce ; limites de hauteur de `moss_ribbons` ; teinte lichen de `build_variant`.
- Mousse facultative : `moss_tufts` à 0 n'écrit pas `moss.png` et ne crée ni matériau ni géométrie `Moss`. `trunk_radius` reste une donnée.
- Tronc : accepter aussi un tronc droit et dégagé (rayons et hauteur donnés, sans contrefort ni racine).
- Nouveau script `tools/godot/verify-vegetation.ps1` : pour `sebring`, `daytona`, `long_beach`, `road_atlanta`, lance dans un processus fils, avec `APPDATA=<TEMP>\rg-vegetation\vegetation\<circuit>` et `RACINGGAME_USERDATA=<APPDATA>\RacingGame`, la console Godot avec `--headless --path src/clients/RacingGame.Client.Godot --script <racine>\tools\godot\verify_vegetation.gd -- --vegetation <APPDATA>\RacingGame\godot --stage <circuit>`. N'affiche que les lignes `VEGETATION`, `PASS`, `FAIL`, `ERROR` ; code non nul au premier échec. L'environnement de l'appelant reste inchangé. Le documenter en une ligne dans le README du générateur.
- Fichiers de départ : `tools/content/blender/vegetation/hd_tree.py` (`trunk` ~414, `Crown` ~493, `moss_ribbons` ~621, `make_materials` ~776, `build_variant` ~817), `hd_textures.py` (`TOP` ~62, `_spray` ~148, `bark_textures` ~348, `generate` ~447), `species/live_oak.py`.
- Scénarios d'itération : aucun (`RG_ONLY` sans objet).
- Critère de sortie : oracle identique après modification ; `verify-vegetation.ps1` réussit sur les 4 circuits. `git status` ne montre aucun fichier de `content/vegetation/` modifié.
