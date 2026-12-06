# Prompt 07 — Bord de piste, débris, rubans, abri de pluie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-portage.md](contrat-portage.md).

- Objectif : l'import pose le bord de piste (`trackside`) et les rubans (`ribbons`) de la description ; le client instancie billes et débris depuis la texture de gomme et `ScatterHash` (mêmes positions que Godot) ; `ARacingRain` coupe la pluie selon `camera_sheltered01`. Interrupteurs d'effet pour bord de piste et débris, actifs par défaut.
- Fichiers de départ : lignes « Bord de piste », « Débris et billes », « Rubans », « Abri de pluie » du contrat ; `tools/unreal/rg_scene.py`, `tools/unreal/import_content.py`, `RacingRoadTextures.cpp`, `RacingRoadSurface.cpp`, `RacingRain.cpp`.
- Pas de règle de placement en Python ni en C++ : positions de la description, hachage appelé tel quel (porté au bit près dans le client si l'appel n'est pas possible à l'exécution, avec un test Unreal qui compare 6 valeurs à celles du scénario « équivalence scène de piste : placement »).
- Validation : `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, `./tools/unreal/import-content.ps1 -Stage sebring`, puis `-Stage long_beach`.
- Critère de sortie : build et tests verts, import sans erreur. Essai en jeu à lister : Sebring et Long Beach, bord de piste, regards et passages piétons, billes hors trajectoire, pluie sous un pont.
