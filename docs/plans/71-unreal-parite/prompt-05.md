# Prompt 05 — Déformation des pneus et porte-clés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-portage.md](contrat-portage.md).

- Objectif : (1) matériau de pneu à déplacement de sommets, transcription de `TireDeformation.gdshader` dans le générateur de matériaux, paramètres posés chaque image depuis `view.tyres.shapes` ; interrupteur d'effet actif par défaut ; (2) porte-clés : pose et écrasement depuis l'état publié du pendule.
- Fichiers de départ : lignes « Déformation des pneus » et « Porte-clés » du contrat ; `tools/unreal/rg_car_materials.py` (maîtres par rôle), `RacingCarPawn.cpp` (pose des roues ~734-768), `RacingCarSoftParts.cpp` (modèle d'une pièce à déplacement : `M_RgCarTrimSoft`), `RacingRender` (`EffectActive`).
- Contrat de rendu des shaders : `docs/portage-moteur.md`, section « TireDeformation ».
- Validation : `./tools/unreal/build-materials.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : build, matériaux et tests verts ; effet coupé par son interrupteur. Essai en jeu à lister : flanc écrasé au freinage et en appui, porte-clés en virage.
