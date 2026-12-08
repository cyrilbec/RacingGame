# Prompt 15 — HUD de course et résultats (Unreal)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vue-course.md](contrat-vue-course.md).

- Objectif : même présentation que Godot (prompt 14) dans le client Unreal, depuis `rg_frame_view.h` et `rg_session_info` ; retirer les attentes `plan 96, prompt 15` de `ClientRegistry.NotRead`.
- Fichiers de départ : `RacingHud.cpp` (~773, lecture des vues), `RacingHostApi.h`, `Tests/HostAlignmentTest.cpp` (ajouter `RaceView`, `RgRaceInfo`). Chemins : `grep -rln "RacingHud" src/clients`. Compilation : `./tools/unreal/build.ps1` (garde-fou G6 en tête). Aucune règle dans le client.
- Scénarios : « frontière : champs consommés (Unreal) », « frontière : client Unreal sans règle », « frontière : couverture du contrat (Unreal) ».
- Scénarios d'itération : `RG_ONLY=frontière`.
- Critère de sortie : build Unreal et scénarios verts (Unreal absent : validation partielle `AVERT`, à signaler). Essai en jeu à lister après `./tools/unreal/prepare.ps1`.
