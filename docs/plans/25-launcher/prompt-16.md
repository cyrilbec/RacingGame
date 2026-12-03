# Prompt 16 — Client Unreal : `-session=` et qualité de rendu

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : section « Client Unreal » du contrat natif : `UserDataDir` vide par défaut, `-session=` lu dans `CreateHost`, qualité appliquée par `Scalability`, nouvel export chargé par `RacingHostApi` ; test d'automatisation `RacingGame.Host.SessionPath` (tableau du contrat), sur le modèle de `RacingGame.Host.Lifecycle`.
  - Résultat attendu : `UnrealEditor.exe "<racine>/src/RacingGame.Unreal/RacingGame.uproject" -game -session="<fichier>"` démarre la spéciale et le véhicule de la requête ; sans `-session=`, comportement actuel (`DefaultGame.ini`).
  - Comportements touchés : `URacingHostSubsystem::CreateHost` (~42-75), `Config/DefaultGame.ini` (clé `UserDataDir` retirée ou vide), `Tests/HostAlignmentTest.cpp` (taille de `rg_host_options` si elle y est contrôlée).
- Fichiers de départ : `src/RacingGame.Unreal/Source/RacingGame/RacingHostSettings.h` (`UserDataDir`), `RacingHostSubsystem.cpp` (~42-75), `RacingHostApi.h/.cpp`, `Tests/HostLifecycleTest.cpp`, `src/RacingGame.Unreal/Config/DefaultGame.ini`, `src/RacingGame.Host.Native/include/rg_host.h` (API 2, prompt 15).
- Validation : `./tools/native/publish-host.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1` (tous les `RacingGame.*` verts) ; Unreal introuvable (`find-unreal.ps1` code 1) → `Bloqué (Unreal absent)`, ne pas contourner. Aucun scénario headless.
- Critère de sortie : build et tests Unreal verts ; commande d'essai manuel dans le compte rendu.
