# Prompt 09 — Adversaires : surface et dégâts

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-publication.md](contrat-publication.md).

- Objectif : `ARacingOpponentPawn` applique `view.opponent_extras[i]` (surface, et dégâts si publiés au prompt 02) avec les mêmes composants que le joueur ; Godot fait de même dans `OpponentVehicleView`.
- Fichiers de départ : ligne « Adversaires » du contrat ; `RacingOpponentPawn.cpp`, `RacingCarSurface.cpp`, `RacingCarDamage.cpp` ; Godot `Vehicle/OpponentVehicleView.cs` (107-134) ; test `Tests/` « RacingGame.Host.Opponents ».
- Validation : `RG_ONLY=frontière : adversaires|champs consommés` ; build du client Godot ; `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1`.
- Critère de sortie : tous verts. Essai en jeu à lister : 3 adversaires sous la pluie (saleté, mouillé), et après contact si les dégâts sont publiés, sous Godot et Unreal.
