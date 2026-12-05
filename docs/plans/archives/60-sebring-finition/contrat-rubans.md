# Contrat — rubans d'habillage de la chaussée

Lu par les prompts 09, 11, 12.

## `content/stages/<id>/ribbons.json` (facultatif, suivi par git)

`{"schemaVersion":1,"ribbons":[{"kind":"joint","widthMeters":0.025,"opacity":1.0,"points":[[x,y,z],…]}]}`

Repère Godot (Y haut), comme `trackside.json`. `kind` : `joint`, `patch`, `stain` (taches d'huile), `skid` (un prompt peut en ajouter). Champ facultatif `road` : `[station, décalage]` par point (comme `TEXCOORD_1` de la route), écrit par `build_patches.py` ; il aligne l'eau et la gomme sur la route sous le ruban. `points` : axe, 2 au moins, espacés de 1 m au plus, `y` sur le sol visible. Écrit par des générateurs Python déterministes de `tools/content/trackside/` ; chacun remplace seulement les rubans de ses `kind`.

## Rendu (`src/clients/RacingGame.Client.Godot/Track/RoadRibbons.cs`)

Un maillage par (kind, cellule de 100 m) (`RoadRibbons.cs`, `RoadRibbons.gdshader`), 2 mm au-dessus du sol (les joints sont dessinés sur 12 cm de large : mastic de 2,5 cm et arêtes écaillées), sans ombre portée ; shader dérivé de `RoadDecal.gdshader` (eau et film comme les décalques de route) ; fondu entre 120 et 150 m (Ultra : 200 à 250 m). Textures procédurales ou CC0. Sans fichier : aucun nœud. Contrôle : `tools/godot/verify_ribbons.gd` (nombre de rubans = fichier, aucun point à plus de 3 cm du sol), ajouté à `tools/verify.ps1` comme `verify_trackside.gd` (~375).
