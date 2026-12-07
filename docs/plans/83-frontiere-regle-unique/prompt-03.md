# Prompt 03 — L'import Unreal lit la grille de la description

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-grille-murs.md](contrat-grille-murs.md).

- Objectif : `tools/unreal/rg_wall_ground.py` ne calcule plus rien : il décode `wallGround` du JSON de la spéciale et écrit la même texture qu'aujourd'hui.
- Fichiers de départ : `tools/unreal/rg_wall_ground.py` (`CELL`, `REACH`, `UNKNOWN_DROP` l.15-17, `road_cells` l.20, `spread` l.44, `write_tga` l.63, `build` l.76) ; appelant `tools/unreal/rg_look_import.py` l.128-139 et `wall_ground()` l.441-448 ; lecture de la description : `tools/unreal/rg_scene.py` `describe_stage` l.74.
- À faire : `build(description)` lit `wallGround` (absent → `None`, journal « altitude-chaussee » inchangé) ; décode le base64 en float32 petit-boutistes (`struct` ou `array`) ; garde l'encodage TGA actuel (`write_tga` : 16 bits, R fort, V faible, B 0 ; `low = min(altitudes connues) - 1000`, `span = max - low` ; cellule à `unknownMeters` → code 0) ; rectangle = celui du contrat (origine du JSON, plus d'arrondi à la cellule) ; renvoie `(texture, rect, (low, span, 0, 0))` comme avant. Supprimer `road_cells`, `spread`, `CELL`, `REACH`, la lecture du GLB et l'import de `rg_grass` s'il ne sert plus.
- Garde-fou : ajouter `road_cells` et `WallGroundCellMeters` à `ForbiddenTokens` de `src/RacingGame.Physics.Headless/FrontiereUnrealScenarios.cs` (l.17), avec la raison en commentaire.
- Itération : `python -I -m py_compile tools/unreal/rg_wall_ground.py tools/unreal/rg_look_import.py` ; `RG_ONLY=client Unreal sans règle|client de référence|vocabulaire`. Fin : headless complet. Réimport Unreal : au dernier prompt (`prepare.ps1`).
- Critère de sortie : script sans calcul de grille, contrôles verts.
